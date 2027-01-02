namespace SilkroadBot.Domain.Navigation;

public sealed record NavigationNode(string Id, int X, int Y, string? Region = null);

public sealed record NavigationEdge(string FromNodeId, string ToNodeId, double Cost, bool Bidirectional = true);

/// <summary>
/// Validated in-memory navigation graph. This model does not define or assume a
/// client file format; a verified parser must populate it later.
/// </summary>
public sealed class NavigationGraph
{
    private readonly IReadOnlyDictionary<string, NavigationNode> nodes;
    private readonly IReadOnlyCollection<NavigationNode> allNodes;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<NavigationEdge>> outgoing;

    public NavigationGraph(IEnumerable<NavigationNode> nodes, IEnumerable<NavigationEdge> edges)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(edges);

        var nodeList = nodes.ToArray();
        if (nodeList.Length is < 1 or > 100_000)
            throw new ArgumentOutOfRangeException(nameof(nodes), "A navigation graph must contain between 1 and 100000 nodes.");
        if (nodeList.Any(node => node is null || string.IsNullOrWhiteSpace(node.Id) || node.Id.Length > 128))
            throw new ArgumentException("Every navigation node must have a valid ID.", nameof(nodes));
        if (nodeList.Select(node => node.Id).Distinct(StringComparer.Ordinal).Count() != nodeList.Length)
            throw new ArgumentException("Navigation node IDs must be unique.", nameof(nodes));

        var nodeMap = nodeList.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var edgeList = edges.ToArray();
        if (edgeList.Length > 500_000)
            throw new ArgumentOutOfRangeException(nameof(edges), "A navigation graph cannot contain more than 500000 edges.");

        var adjacency = nodeList.ToDictionary(node => node.Id, _ => new List<NavigationEdge>(), StringComparer.Ordinal);
        foreach (var edge in edgeList)
        {
            if (edge is null ||
                string.IsNullOrWhiteSpace(edge.FromNodeId) ||
                string.IsNullOrWhiteSpace(edge.ToNodeId) ||
                !double.IsFinite(edge.Cost) || edge.Cost <= 0 ||
                !nodeMap.ContainsKey(edge.FromNodeId) || !nodeMap.ContainsKey(edge.ToNodeId))
                throw new ArgumentException("Navigation edges must reference known nodes and have finite positive costs.", nameof(edges));

            adjacency[edge.FromNodeId].Add(edge);
            if (edge.Bidirectional)
                adjacency[edge.ToNodeId].Add(new NavigationEdge(edge.ToNodeId, edge.FromNodeId, edge.Cost));
        }

        this.nodes = nodeMap;
        allNodes = Array.AsReadOnly(nodeList);
        outgoing = adjacency.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<NavigationEdge>)Array.AsReadOnly(pair.Value.ToArray()),
            StringComparer.Ordinal);
        Edges = Array.AsReadOnly(edgeList);
    }

    public IReadOnlyCollection<NavigationNode> Nodes => allNodes;
    public IReadOnlyList<NavigationEdge> Edges { get; }

    public bool ContainsNode(string nodeId) => nodes.ContainsKey(nodeId);
    public NavigationNode? GetNode(string nodeId) => nodes.GetValueOrDefault(nodeId);
    public IReadOnlyList<NavigationEdge> GetOutgoingEdges(string nodeId) =>
        outgoing.GetValueOrDefault(nodeId) ?? Array.Empty<NavigationEdge>();
}
