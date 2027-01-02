namespace SilkroadBot.Domain.Navigation;

public enum NavigationRouteStatus
{
    Found,
    InvalidRequest,
    Unreachable
}

public sealed record NavigationRoute(
    NavigationRouteStatus Status,
    IReadOnlyList<string> NodeIds,
    double TotalCost,
    string Reason)
{
    public bool IsFound => Status == NavigationRouteStatus.Found && NodeIds.Count > 0;
}

/// <summary>Finds least-cost routes through a validated graph; it never moves a game character.</summary>
public static class NavigationRoutePlanner
{
    public static NavigationRoute FindRoute(
        NavigationGraph? graph,
        string? startNodeId,
        string? destinationNodeId)
    {
        if (graph is null || string.IsNullOrWhiteSpace(startNodeId) ||
            string.IsNullOrWhiteSpace(destinationNodeId) ||
            !graph.ContainsNode(startNodeId) || !graph.ContainsNode(destinationNodeId))
            return new NavigationRoute(NavigationRouteStatus.InvalidRequest,
                Array.Empty<string>(), 0, "Graph and known start/destination node IDs are required.");

        if (StringComparer.Ordinal.Equals(startNodeId, destinationNodeId))
            return new NavigationRoute(NavigationRouteStatus.Found,
                Array.AsReadOnly(new[] { startNodeId }), 0, "Start and destination are the same node.");

        var distances = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            [startNodeId] = 0
        };
        var previous = new Dictionary<string, string>(StringComparer.Ordinal);
        var queue = new PriorityQueue<string, double>();
        queue.Enqueue(startNodeId, 0);

        while (queue.TryDequeue(out var current, out var queuedCost))
        {
            if (!distances.TryGetValue(current, out var knownCost) || queuedCost > knownCost)
                continue;
            if (StringComparer.Ordinal.Equals(current, destinationNodeId))
                break;

            foreach (var edge in graph.GetOutgoingEdges(current))
            {
                var nextCost = knownCost + edge.Cost;
                if (!double.IsFinite(nextCost))
                    continue;
                if (distances.TryGetValue(edge.ToNodeId, out var oldCost) && nextCost >= oldCost)
                    continue;

                distances[edge.ToNodeId] = nextCost;
                previous[edge.ToNodeId] = current;
                queue.Enqueue(edge.ToNodeId, nextCost);
            }
        }

        if (!distances.TryGetValue(destinationNodeId, out var totalCost))
            return new NavigationRoute(NavigationRouteStatus.Unreachable,
                Array.Empty<string>(), 0, "No connected route exists in the supplied navigation graph.");

        var path = new List<string> { destinationNodeId };
        var cursor = destinationNodeId;
        while (!StringComparer.Ordinal.Equals(cursor, startNodeId))
        {
            if (!previous.TryGetValue(cursor, out var parent))
                return new NavigationRoute(NavigationRouteStatus.Unreachable,
                    Array.Empty<string>(), 0, "The route could not be reconstructed safely.");
            path.Add(parent);
            cursor = parent;
        }
        path.Reverse();

        return new NavigationRoute(NavigationRouteStatus.Found,
            Array.AsReadOnly(path.ToArray()), totalCost,
            "Least-cost route calculated from the supplied graph. No movement command has been sent.");
    }
}
