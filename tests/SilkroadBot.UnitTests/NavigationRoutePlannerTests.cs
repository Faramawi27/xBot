using SilkroadBot.Domain.Navigation;

namespace SilkroadBot.UnitTests;

public sealed class NavigationRoutePlannerTests
{
    [Fact]
    public void FindRoute_SelectsLowestCostPathRatherThanFewestEdges()
    {
        var graph = new NavigationGraph(
            [
                new NavigationNode("A", 0, 0),
                new NavigationNode("B", 10, 0),
                new NavigationNode("C", 20, 0),
                new NavigationNode("D", 10, 10)
            ],
            [
                new NavigationEdge("A", "B", 2),
                new NavigationEdge("B", "C", 2),
                new NavigationEdge("A", "D", 1),
                new NavigationEdge("D", "C", 10)
            ]);

        var route = NavigationRoutePlanner.FindRoute(graph, "A", "C");

        Assert.Equal(NavigationRouteStatus.Found, route.Status);
        Assert.Equal(new[] { "A", "B", "C" }, route.NodeIds);
        Assert.Equal(4, route.TotalCost);
    }

    [Fact]
    public void FindRoute_RespectsDirectedEdges()
    {
        var graph = new NavigationGraph(
            [new NavigationNode("A", 0, 0), new NavigationNode("B", 1, 0)],
            [new NavigationEdge("A", "B", 1, Bidirectional: false)]);

        Assert.Equal(NavigationRouteStatus.Found,
            NavigationRoutePlanner.FindRoute(graph, "A", "B").Status);
        Assert.Equal(NavigationRouteStatus.Unreachable,
            NavigationRoutePlanner.FindRoute(graph, "B", "A").Status);
    }

    [Fact]
    public void FindRoute_ReturnsUnreachableForDisconnectedNodes()
    {
        var graph = new NavigationGraph(
            [new NavigationNode("A", 0, 0), new NavigationNode("B", 1, 0)],
            []);

        var route = NavigationRoutePlanner.FindRoute(graph, "A", "B");

        Assert.Equal(NavigationRouteStatus.Unreachable, route.Status);
        Assert.Empty(route.NodeIds);
    }

    [Fact]
    public void FindRoute_ValidatesUnknownNodesAndSupportsSameNode()
    {
        var graph = new NavigationGraph([new NavigationNode("A", 0, 0)], []);

        Assert.Equal(NavigationRouteStatus.InvalidRequest,
            NavigationRoutePlanner.FindRoute(graph, "A", "missing").Status);

        var same = NavigationRoutePlanner.FindRoute(graph, "A", "A");
        Assert.Equal(NavigationRouteStatus.Found, same.Status);
        Assert.Equal(new[] { "A" }, same.NodeIds);
        Assert.Equal(0, same.TotalCost);
    }

    [Fact]
    public void NavigationGraph_RejectsInvalidEdges()
    {
        Assert.Throws<ArgumentException>(() => new NavigationGraph(
            [new NavigationNode("A", 0, 0)],
            [new NavigationEdge("A", "missing", 1)]));
        Assert.Throws<ArgumentException>(() => new NavigationGraph(
            [new NavigationNode("A", 0, 0)],
            [new NavigationEdge("A", "A", double.NaN)]));
    }
}
