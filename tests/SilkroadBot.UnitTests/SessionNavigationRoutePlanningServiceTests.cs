using SilkroadBot.Application.Navigation;
using SilkroadBot.Application.Training;
using SilkroadBot.Domain.Navigation;

namespace SilkroadBot.UnitTests;

public sealed class SessionNavigationRoutePlanningServiceTests
{
    private static NavigationGraph Graph() => new(
        [
            new NavigationNode("A", 0, 0),
            new NavigationNode("B", 10, 0),
            new NavigationNode("C", 20, 0)
        ],
        [
            new NavigationEdge("A", "B", 10),
            new NavigationEdge("B", "C", 10)
        ]);

    private static CharacterTrainingTelemetrySnapshot Position(int x, int y) =>
        new(new CharacterTelemetry(true, 20, x, y), DateTimeOffset.UtcNow);

    [Fact]
    public void Plan_UsesOnlyRequestedSessionAndPlansFromItsNearestNode()
    {
        var store = new CharacterTrainingTelemetryStateStore();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        store.Publish(first, Position(9, 1));
        store.Publish(second, Position(1000, 1000));
        var service = new SessionNavigationRoutePlanningService(store);

        var result = service.Plan(first, Graph(), "C", 3);

        Assert.Equal(SessionNavigationPlanStatus.Found, result.Status);
        Assert.Equal("B", result.StartNodeId);
        Assert.Equal(new[] { "B", "C" }, result.Route?.NodeIds);
    }

    [Fact]
    public void Plan_WaitsWhenNoVerifiedPositionIsAvailable()
    {
        var service = new SessionNavigationRoutePlanningService(new CharacterTrainingTelemetryStateStore());

        var result = service.Plan(Guid.NewGuid(), Graph(), "C", 5);

        Assert.Equal(SessionNavigationPlanStatus.WaitingForPosition, result.Status);
        Assert.Null(result.Route);
    }

    [Fact]
    public void Plan_RejectsPositionOutsideGraphSnapRange()
    {
        var store = new CharacterTrainingTelemetryStateStore();
        var session = Guid.NewGuid();
        store.Publish(session, Position(100, 100));
        var service = new SessionNavigationRoutePlanningService(store);

        var result = service.Plan(session, Graph(), "C", 5);

        Assert.Equal(SessionNavigationPlanStatus.PositionOutsideGraph, result.Status);
        Assert.Null(result.StartNodeId);
    }

    [Fact]
    public void Plan_RejectsUnknownDestination()
    {
        var store = new CharacterTrainingTelemetryStateStore();
        var session = Guid.NewGuid();
        store.Publish(session, Position(0, 0));
        var service = new SessionNavigationRoutePlanningService(store);

        var result = service.Plan(session, Graph(), "missing", 5);

        Assert.Equal(SessionNavigationPlanStatus.InvalidDestination, result.Status);
    }

    [Fact]
    public void Plan_ReportsUnreachableDestination()
    {
        var graph = new NavigationGraph(
            [new NavigationNode("A", 0, 0), new NavigationNode("B", 10, 0)],
            []);
        var store = new CharacterTrainingTelemetryStateStore();
        var session = Guid.NewGuid();
        store.Publish(session, Position(0, 0));
        var service = new SessionNavigationRoutePlanningService(store);

        var result = service.Plan(session, graph, "B", 5);

        Assert.Equal(SessionNavigationPlanStatus.Unreachable, result.Status);
    }

    [Fact]
    public void Plan_RejectsEmptySession()
    {
        var service = new SessionNavigationRoutePlanningService(new CharacterTrainingTelemetryStateStore());

        var result = service.Plan(Guid.Empty, Graph(), "C", 5);

        Assert.Equal(SessionNavigationPlanStatus.InvalidRequest, result.Status);
    }

    [Fact]
    public void Plan_RejectsInvalidSnapDistance()
    {
        var service = new SessionNavigationRoutePlanningService(new CharacterTrainingTelemetryStateStore());

        var result = service.Plan(Guid.NewGuid(), Graph(), "C", double.NaN);

        Assert.Equal(SessionNavigationPlanStatus.InvalidRequest, result.Status);
    }
}
