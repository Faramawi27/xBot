using SilkroadBot.Application.Navigation;
using SilkroadBot.Application.Tasks;
using SilkroadBot.Application.Training;
using SilkroadBot.Domain.Navigation;

namespace SilkroadBot.UnitTests;

public sealed class PlanSessionNavigationRouteTaskTests
{
    [Fact]
    public async Task ExecuteAsync_PublishesRouteForItsOwnSession()
    {
        var telemetry = new CharacterTrainingTelemetryStateStore();
        var session = Guid.NewGuid();
        telemetry.Publish(session, new CharacterTrainingTelemetrySnapshot(
            new CharacterTelemetry(true, 20, 9, 0), DateTimeOffset.UtcNow));
        var planning = new SessionNavigationRoutePlanningService(telemetry);
        var store = new NavigationPlanStateStore();
        var graph = new NavigationGraph(
            [new NavigationNode("A", 0, 0), new NavigationNode("B", 10, 0)],
            [new NavigationEdge("A", "B", 10)]);
        var task = new PlanSessionNavigationRouteTask("live-route", planning, graph, "B", 2, store);
        var coordinator = new BotTaskCoordinator();

        var started = coordinator.Start(session, task);
        Assert.True(started.Started);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(5);
        while (DateTimeOffset.UtcNow < deadline &&
               coordinator.GetSnapshot(session)?.State is not (BotTaskState.Completed or BotTaskState.Failed))
            await Task.Delay(10);

        Assert.Equal(BotTaskState.Completed, coordinator.GetSnapshot(session)?.State);
        Assert.Equal(new[] { "B" }, store.Get(session)?.NodeIds);
        Assert.Null(store.Get(Guid.NewGuid()));
    }

    [Fact]
    public async Task ExecuteAsync_PublishesWaitingStateWhenPositionIsUnavailable()
    {
        var telemetry = new CharacterTrainingTelemetryStateStore();
        var session = Guid.NewGuid();
        var planning = new SessionNavigationRoutePlanningService(telemetry);
        var store = new NavigationPlanStateStore();
        var graph = new NavigationGraph([new NavigationNode("A", 0, 0)], []);
        var task = new PlanSessionNavigationRouteTask("wait-route", planning, graph, "A", 2, store);
        var coordinator = new BotTaskCoordinator();

        Assert.True(coordinator.Start(session, task).Started);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(5);
        while (DateTimeOffset.UtcNow < deadline &&
               coordinator.GetSnapshot(session)?.State is not (BotTaskState.Completed or BotTaskState.Failed))
            await Task.Delay(10);

        Assert.Equal(BotTaskState.Completed, coordinator.GetSnapshot(session)?.State);
        Assert.Equal(NavigationRouteStatus.InvalidRequest, store.Get(session)?.Status);
        Assert.Contains("Waiting", store.Get(session)?.Message);
    }

    [Fact]
    public void Constructor_RejectsInvalidSnapDistance()
    {
        var graph = new NavigationGraph([new NavigationNode("A", 0, 0)], []);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new PlanSessionNavigationRouteTask("route",
                new SessionNavigationRoutePlanningService(new CharacterTrainingTelemetryStateStore()),
                graph, "A", double.NaN, new NavigationPlanStateStore()));
    }
}
