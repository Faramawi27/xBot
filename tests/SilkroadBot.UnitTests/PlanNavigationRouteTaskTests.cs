using SilkroadBot.Application.Navigation;
using SilkroadBot.Application.Tasks;
using SilkroadBot.Domain.Navigation;

namespace SilkroadBot.UnitTests;

public sealed class PlanNavigationRouteTaskTests
{
    [Fact]
    public async Task Execute_PublishesRouteForOnlyTheCurrentSession()
    {
        var store = new NavigationPlanStateStore();
        var graph = new NavigationGraph(
            [new NavigationNode("A", 0, 0), new NavigationNode("B", 5, 0), new NavigationNode("C", 10, 0)],
            [new NavigationEdge("A", "B", 2), new NavigationEdge("B", "C", 3)]);
        var task = new PlanNavigationRouteTask("route-to-town", graph, "A", "C", store);
        var session = Guid.NewGuid();

        await task.ExecuteAsync(new BotTaskContext(session), new InlineProgress(), CancellationToken.None);

        var plan = store.Get(session);
        Assert.NotNull(plan);
        Assert.True(plan.IsFound);
        Assert.Equal(new[] { "A", "B", "C" }, plan.NodeIds);
        Assert.Equal(5, plan.TotalCost);
        Assert.Null(store.Get(Guid.NewGuid()));
        Assert.Contains("No movement command was sent", plan.Message);
    }

    [Fact]
    public async Task Execute_PublishesUnreachableResultWithoutThrowing()
    {
        var store = new NavigationPlanStateStore();
        var graph = new NavigationGraph(
            [new NavigationNode("A", 0, 0), new NavigationNode("B", 1, 0)], []);
        var task = new PlanNavigationRouteTask("unreachable", graph, "A", "B", store);
        var session = Guid.NewGuid();

        await task.ExecuteAsync(new BotTaskContext(session), new InlineProgress(), CancellationToken.None);

        Assert.Equal(NavigationRouteStatus.Unreachable, store.Get(session)?.Status);
        Assert.Empty(store.Get(session)!.NodeIds);
    }

    [Fact]
    public async Task Execute_ObservesCancellationBeforePublishing()
    {
        var store = new NavigationPlanStateStore();
        var graph = new NavigationGraph([new NavigationNode("A", 0, 0)], []);
        var task = new PlanNavigationRouteTask("cancelled", graph, "A", "A", store);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            task.ExecuteAsync(new BotTaskContext(Guid.NewGuid()), new InlineProgress(), cancellation.Token));
    }

    [Fact]
    public async Task Store_ClearRemovesOnlyTheRequestedSession()
    {
        var store = new NavigationPlanStateStore();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var snapshot = new NavigationPlanSnapshot(first, "first", NavigationRouteStatus.Found,
            ["A", "B"], 1, "Planned", DateTimeOffset.UtcNow);
        store.Publish(snapshot);
        store.Publish(snapshot with { SessionId = second, TaskId = "second" });

        store.Clear(first);

        Assert.Null(store.Get(first));
        Assert.NotNull(store.Get(second));
    }

    private sealed class InlineProgress : IProgress<BotTaskProgress>
    {
        public void Report(BotTaskProgress value) { }
    }
}
