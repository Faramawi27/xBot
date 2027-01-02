using SilkroadBot.Application.Tasks;

namespace SilkroadBot.UnitTests;

public sealed class SequentialBotTaskTests
{
    [Fact]
    public async Task Execute_RunsStepsInOrderAndMapsProgress()
    {
        var order = new List<string>();
        var reports = new List<BotTaskProgress>();
        var sequence = new SequentialBotTask("daily-plan",
        [
            new DelegateTask("prepare", (_, progress, _) =>
            {
                order.Add("prepare");
                progress.Report(new BotTaskProgress(50, "Loading", "Halfway."));
                return Task.CompletedTask;
            }),
            new DelegateTask("train", (_, progress, _) =>
            {
                order.Add("train");
                progress.Report(new BotTaskProgress(100, "Training", "Done."));
                return Task.CompletedTask;
            })
        ]);

        await sequence.ExecuteAsync(new BotTaskContext(Guid.NewGuid()),
            new InlineProgress(reports.Add), CancellationToken.None);

        Assert.Equal(new[] { "prepare", "train" }, order);
        Assert.Equal(100, reports[^1].Percentage);
        Assert.Contains(reports, report => report.Stage == "prepare: Loading");
    }

    [Fact]
    public async Task Execute_StopsWhenStepFails()
    {
        var laterStepRan = false;
        var sequence = new SequentialBotTask("fail-fast",
        [
            new DelegateTask("broken", (_, _, _) =>
                Task.FromException(new InvalidOperationException("step failed"))),
            new DelegateTask("later", (_, _, _) =>
            {
                laterStepRan = true;
                return Task.CompletedTask;
            })
        ]);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sequence.ExecuteAsync(new BotTaskContext(Guid.NewGuid()),
                new InlineProgress(_ => { }), CancellationToken.None));

        Assert.False(laterStepRan);
    }

    [Fact]
    public async Task Execute_PropagatesCancellationBetweenSteps()
    {
        var laterStepRan = false;
        using var cancellation = new CancellationTokenSource();
        var sequence = new SequentialBotTask("cancel",
        [
            new DelegateTask("cancel-now", (_, _, _) =>
            {
                cancellation.Cancel();
                return Task.CompletedTask;
            }),
            new DelegateTask("later", (_, _, _) =>
            {
                laterStepRan = true;
                return Task.CompletedTask;
            })
        ]);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            sequence.ExecuteAsync(new BotTaskContext(Guid.NewGuid()),
                new InlineProgress(_ => { }), cancellation.Token));

        Assert.False(laterStepRan);
    }

    private sealed class DelegateTask(
        string id,
        Func<BotTaskContext, IProgress<BotTaskProgress>, CancellationToken, Task> execute) : IBotTask
    {
        public string Id => id;
        public Task ExecuteAsync(BotTaskContext context, IProgress<BotTaskProgress> progress,
            CancellationToken cancellationToken) => execute(context, progress, cancellationToken);
    }

    private sealed class InlineProgress(Action<BotTaskProgress> report) : IProgress<BotTaskProgress>
    {
        public void Report(BotTaskProgress value) => report(value);
    }
}
