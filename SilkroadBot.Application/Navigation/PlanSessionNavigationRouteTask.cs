using SilkroadBot.Application.Tasks;
using SilkroadBot.Domain.Navigation;

namespace SilkroadBot.Application.Navigation;

/// <summary>
/// Plans a route from the latest verified position for the task's session and
/// publishes a session-scoped snapshot. It never issues movement commands.
/// </summary>
public sealed class PlanSessionNavigationRouteTask : IBotTask
{
    private readonly SessionNavigationRoutePlanningService planningService;
    private readonly NavigationGraph graph;
    private readonly string destinationNodeId;
    private readonly double maximumSnapDistance;
    private readonly NavigationPlanStateStore stateStore;

    public PlanSessionNavigationRouteTask(
        string id,
        SessionNavigationRoutePlanningService planningService,
        NavigationGraph graph,
        string destinationNodeId,
        double maximumSnapDistance,
        NavigationPlanStateStore stateStore)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > 128)
            throw new ArgumentException("Task ID must contain 1 to 128 characters.", nameof(id));
        this.planningService = planningService ?? throw new ArgumentNullException(nameof(planningService));
        this.graph = graph ?? throw new ArgumentNullException(nameof(graph));
        if (string.IsNullOrWhiteSpace(destinationNodeId))
            throw new ArgumentException("A destination node ID is required.", nameof(destinationNodeId));
        if (!double.IsFinite(maximumSnapDistance) || maximumSnapDistance < 0)
            throw new ArgumentOutOfRangeException(nameof(maximumSnapDistance));
        this.destinationNodeId = destinationNodeId;
        this.maximumSnapDistance = maximumSnapDistance;
        this.stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
        Id = id.Trim();
    }

    public string Id { get; }

    public Task ExecuteAsync(
        BotTaskContext context,
        IProgress<BotTaskProgress> progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(progress);
        if (context.SessionId == Guid.Empty)
            throw new ArgumentException("A verified process session is required.", nameof(context));

        cancellationToken.ThrowIfCancellationRequested();
        progress.Report(new BotTaskProgress(10, "RoutePlanning", "Resolving the current character position."));
        var result = planningService.Plan(context.SessionId, graph, destinationNodeId, maximumSnapDistance);
        cancellationToken.ThrowIfCancellationRequested();

        var routeStatus = result.Route?.Status ??
            (result.Status == SessionNavigationPlanStatus.Unreachable
                ? NavigationRouteStatus.Unreachable
                : NavigationRouteStatus.InvalidRequest);
        var route = result.Route;
        stateStore.Publish(new NavigationPlanSnapshot(
            context.SessionId,
            Id,
            routeStatus,
            route?.NodeIds ?? Array.Empty<string>(),
            route?.TotalCost ?? 0,
            result.Message,
            DateTimeOffset.UtcNow));

        progress.Report(new BotTaskProgress(100, "RoutePlanning", result.Message));
        return Task.CompletedTask;
    }
}
