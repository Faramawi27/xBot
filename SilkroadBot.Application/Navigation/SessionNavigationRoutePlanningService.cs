using SilkroadBot.Application.Training;
using SilkroadBot.Domain.Navigation;

namespace SilkroadBot.Application.Navigation;

public enum SessionNavigationPlanStatus
{
    InvalidRequest,
    Found,
    WaitingForPosition,
    PositionOutsideGraph,
    InvalidDestination,
    Unreachable
}

public sealed record SessionNavigationPlanResult(
    SessionNavigationPlanStatus Status,
    string? StartNodeId,
    string? DestinationNodeId,
    NavigationPositionResolution? PositionResolution,
    NavigationRoute? Route,
    string Message)
{
    public bool IsFound => Status == SessionNavigationPlanStatus.Found && Route?.IsFound == true;
}

/// <summary>
/// Plans from the latest verified position snapshot belonging to the requested process session.
/// The graph and telemetry must use the same coordinate system.
/// </summary>
public sealed class SessionNavigationRoutePlanningService
{
    private readonly CharacterTrainingTelemetryStateStore telemetryStore;

    public SessionNavigationRoutePlanningService(CharacterTrainingTelemetryStateStore telemetryStore) =>
        this.telemetryStore = telemetryStore ?? throw new ArgumentNullException(nameof(telemetryStore));

    public SessionNavigationPlanResult Plan(
        Guid sessionId,
        NavigationGraph? graph,
        string? destinationNodeId,
        double maximumSnapDistance)
    {
        if (sessionId == Guid.Empty || !double.IsFinite(maximumSnapDistance) || maximumSnapDistance < 0)
            return new(SessionNavigationPlanStatus.InvalidRequest, null, destinationNodeId,
                null, null, "A verified session and finite non-negative snap distance are required.");

        if (graph is null || string.IsNullOrWhiteSpace(destinationNodeId) ||
            !graph.ContainsNode(destinationNodeId))
            return new(SessionNavigationPlanStatus.InvalidDestination, null, destinationNodeId,
                null, null, "The destination node is not present in the supplied navigation graph.");

        var snapshot = telemetryStore.GetCurrent(sessionId);
        var telemetry = snapshot?.Telemetry;
        if (telemetry is null || !telemetry.IsAvailable ||
            !telemetry.X.HasValue || !telemetry.Y.HasValue)
            return new(SessionNavigationPlanStatus.WaitingForPosition, null, destinationNodeId,
                null, null, "Waiting for verified character world coordinates from the client adapter.");

        var position = NavigationPositionResolver.ResolveNearestNode(
            graph, telemetry.X.Value, telemetry.Y.Value, maximumSnapDistance);
        if (!position.IsFound)
            return new(position.Status == NavigationPositionResolutionStatus.InvalidRequest
                    ? SessionNavigationPlanStatus.InvalidRequest
                    : SessionNavigationPlanStatus.PositionOutsideGraph,
                null, destinationNodeId, position, null, position.Message);

        var route = NavigationRoutePlanner.FindRoute(graph, position.NodeId, destinationNodeId);
        return route.Status switch
        {
            NavigationRouteStatus.Found => new(SessionNavigationPlanStatus.Found, position.NodeId,
                destinationNodeId, position, route,
                "Route planned from the latest session position. No movement command was sent."),
            NavigationRouteStatus.Unreachable => new(SessionNavigationPlanStatus.Unreachable, position.NodeId,
                destinationNodeId, position, route, route.Reason),
            _ => new(SessionNavigationPlanStatus.InvalidDestination, position.NodeId,
                destinationNodeId, position, route, route.Reason)
        };
    }
}
