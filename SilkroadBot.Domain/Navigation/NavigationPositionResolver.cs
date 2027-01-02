namespace SilkroadBot.Domain.Navigation;

public enum NavigationPositionResolutionStatus
{
    Found,
    InvalidRequest,
    NoNodeWithinRange
}

public sealed record NavigationPositionResolution(
    NavigationPositionResolutionStatus Status,
    string? NodeId,
    double Distance,
    string Message)
{
    public bool IsFound => Status == NavigationPositionResolutionStatus.Found && NodeId is not null;
}

/// <summary>
/// Resolves a supplied world coordinate to the nearest graph node. The caller
/// must explicitly provide a maximum snap distance in the same coordinate units.
/// </summary>
public static class NavigationPositionResolver
{
    public static NavigationPositionResolution ResolveNearestNode(
        NavigationGraph? graph,
        double x,
        double y,
        double maximumDistance,
        string? regionId = null)
    {
        if (graph is null || !double.IsFinite(x) || !double.IsFinite(y) ||
            !double.IsFinite(maximumDistance) || maximumDistance < 0)
            return new NavigationPositionResolution(
                NavigationPositionResolutionStatus.InvalidRequest, null, 0,
                "A graph, finite coordinates, and a non-negative finite maximum distance are required.");

        NavigationNode? nearest = null;
        var nearestSquared = double.PositiveInfinity;
        foreach (var node in graph.Nodes)
        {
            if (!string.IsNullOrWhiteSpace(regionId) &&
                !string.Equals(node.Region, regionId, StringComparison.OrdinalIgnoreCase))
                continue;
            var dx = (double)node.X - x;
            var dy = (double)node.Y - y;
            var squared = (dx * dx) + (dy * dy);
            if (squared < nearestSquared ||
                (squared == nearestSquared && nearest is not null &&
                 StringComparer.Ordinal.Compare(node.Id, nearest.Id) < 0))
            {
                nearest = node;
                nearestSquared = squared;
            }
        }

        var distance = Math.Sqrt(nearestSquared);
        if (nearest is null || distance > maximumDistance)
            return new NavigationPositionResolution(
                NavigationPositionResolutionStatus.NoNodeWithinRange, null,
                double.IsFinite(distance) ? distance : 0,
                "No navigation node is within the supplied maximum snap distance.");

        return new NavigationPositionResolution(
            NavigationPositionResolutionStatus.Found, nearest.Id, distance,
            "Nearest graph node resolved from the supplied coordinates.");
    }
}
