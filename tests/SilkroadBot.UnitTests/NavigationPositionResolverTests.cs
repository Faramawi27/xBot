using SilkroadBot.Domain.Navigation;

namespace SilkroadBot.UnitTests;

public sealed class NavigationPositionResolverTests
{
    [Fact]
    public void ResolveNearestNode_SelectsNearestWithinExplicitDistance()
    {
        var graph = new NavigationGraph(
            [new NavigationNode("A", 0, 0), new NavigationNode("B", 10, 0)],
            []);

        var result = NavigationPositionResolver.ResolveNearestNode(graph, 8, 1, 3);

        Assert.Equal(NavigationPositionResolutionStatus.Found, result.Status);
        Assert.Equal("B", result.NodeId);
        Assert.Equal(Math.Sqrt(5), result.Distance, 8);
    }

    [Fact]
    public void ResolveNearestNode_RejectsWhenEveryNodeIsOutsideMaximumDistance()
    {
        var graph = new NavigationGraph([new NavigationNode("A", 0, 0)], []);

        var result = NavigationPositionResolver.ResolveNearestNode(graph, 100, 100, 10);

        Assert.Equal(NavigationPositionResolutionStatus.NoNodeWithinRange, result.Status);
        Assert.Null(result.NodeId);
    }

    [Fact]
    public void ResolveNearestNode_UsesOrdinalIdToBreakEqualDistanceTies()
    {
        var graph = new NavigationGraph(
            [new NavigationNode("Z", -1, 0), new NavigationNode("A", 1, 0)],
            []);

        var result = NavigationPositionResolver.ResolveNearestNode(graph, 0, 0, 1);

        Assert.Equal("A", result.NodeId);
    }

    [Fact]
    public void ResolveNearestNode_RestrictsCandidatesToSuppliedRegion()
    {
        var graph = new NavigationGraph(
            [new NavigationNode("Wrong", 0, 0, "A"), new NavigationNode("Right", 5, 0, "B")],
            []);

        var result = NavigationPositionResolver.ResolveNearestNode(graph, 0, 0, 10, "B");

        Assert.Equal(NavigationPositionResolutionStatus.Found, result.Status);
        Assert.Equal("Right", result.NodeId);
    }

    [Fact]
    public void ResolveNearestNode_ReturnsOutOfRangeWhenRegionHasNoNodes()
    {
        var graph = new NavigationGraph([new NavigationNode("A", 0, 0, "A")], []);

        var result = NavigationPositionResolver.ResolveNearestNode(graph, 0, 0, 10, "Missing");

        Assert.Equal(NavigationPositionResolutionStatus.NoNodeWithinRange, result.Status);
        Assert.Null(result.NodeId);
    }

    [Theory]
    [InlineData(double.NaN, 0, 1)]
    [InlineData(0, double.PositiveInfinity, 1)]
    [InlineData(0, 0, -1)]
    [InlineData(0, 0, double.NaN)]
    public void ResolveNearestNode_RejectsInvalidCoordinatesOrDistance(double x, double y, double maximumDistance)
    {
        var graph = new NavigationGraph([new NavigationNode("A", 0, 0)], []);

        var result = NavigationPositionResolver.ResolveNearestNode(graph, x, y, maximumDistance);

        Assert.Equal(NavigationPositionResolutionStatus.InvalidRequest, result.Status);
    }
}
