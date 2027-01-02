using SilkroadBot.Application.Tasks;

namespace SilkroadBot.UnitTests;

public sealed class BotTaskCoordinatorTests
{
    [Fact]
    public async Task Start_RejectsSecondTaskForSameSessionButAllowsAnotherSession()
    {
        var coordinator = new BotTaskCoordinator();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstSession = Guid.NewGuid();
        var first = coordinator.Start(firstSession, new DelegateTask("first", async (_, _, token) =>
        {
            started.TrySetResult();
            await release.Task.WaitAsync(token);
        }));
        await started.Task;

        var duplicate = coordinator.Start(firstSession, new DelegateTask("duplicate", (_, _, _) => Task.CompletedTask));
        var other = coordinator.Start(Guid.NewGuid(), new DelegateTask("other", (_, _, _) => Task.CompletedTask));

        Assert.True(first.Started);
        Assert.False(duplicate.Started);
        Assert.Equal("TASK_ALREADY_RUNNING", duplicate.Code);
        Assert.True(other.Started);
        release.TrySetResult();
        await coordinator.StopAllAsync();
    }

    [Fact]
    public async Task StopAsync_CancelsActiveTaskAndPublishesCancelledState()
    {
        var coordinator = new BotTaskCoordinator();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var session = Guid.NewGuid();
        coordinator.Start(session, new DelegateTask("wait", async (_, _, token) =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        }));

        await started.Task;
        Assert.True(await coordinator.StopAsync(session));
        Assert.Equal(BotTaskState.Cancelled, coordinator.GetSnapshot(session)?.State);
    }

    [Fact]
    public async Task Execute_ReportsMonotonicProgressAndCompletion()
    {
        var coordinator = new BotTaskCoordinator();
        var session = Guid.NewGuid();
        var progressValues = new List<int>();
        coordinator.SnapshotChanged += snapshot =>
        {
            lock (progressValues)
                progressValues.Add(snapshot.ProgressPercentage);
        };

        coordinator.Start(session, new DelegateTask("progress", (_, progress, _) =>
        {
            progress.Report(new BotTaskProgress(70, "Combat", "Target selected."));
            progress.Report(new BotTaskProgress(20, "Combat", "Still running."));
            return Task.CompletedTask;
        }));

        await WaitForTerminalState(coordinator, session);
        var snapshot = coordinator.GetSnapshot(session);
        Assert.Equal(BotTaskState.Completed, snapshot?.State);
        Assert.Equal(100, snapshot?.ProgressPercentage);
        lock (progressValues)
            Assert.True(progressValues.Zip(progressValues.Skip(1), (a, b) => b >= a).All(x => x));
    }

    [Fact]
    public async Task Execute_UsesSafeErrorCodeWithoutExposingExceptionMessage()
    {
        var coordinator = new BotTaskCoordinator();
        var session = Guid.NewGuid();
        coordinator.Start(session, new DelegateTask("failure", (_, _, _) =>
            Task.FromException(new InvalidOperationException("private diagnostic detail"))));

        await WaitForTerminalState(coordinator, session);
        var snapshot = coordinator.GetSnapshot(session);
        Assert.Equal(BotTaskState.Failed, snapshot?.State);
        Assert.Equal("TASK_FAILED", snapshot?.ErrorCode);
        Assert.DoesNotContain("private diagnostic detail", snapshot?.Message ?? "");
    }

    [Fact]
    public async Task StopAllAsync_CancelsTasksAcrossSessions()
    {
        var coordinator = new BotTaskCoordinator();
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        coordinator.Start(Guid.NewGuid(), new DelegateTask("one", async (_, _, token) =>
        {
            firstStarted.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        }));
        coordinator.Start(Guid.NewGuid(), new DelegateTask("two", async (_, _, token) =>
        {
            secondStarted.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        }));

        await Task.WhenAll(firstStarted.Task, secondStarted.Task);
        await coordinator.StopAllAsync();
    }

    private static async Task WaitForTerminalState(BotTaskCoordinator coordinator, Guid session)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(5);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var state = coordinator.GetSnapshot(session)?.State;
            if (state is BotTaskState.Completed or BotTaskState.Cancelled or BotTaskState.Failed)
                return;
            await Task.Delay(10);
        }
        Assert.True(false, "Task did not reach a terminal state.");
    }

    private sealed class DelegateTask(
        string id,
        Func<BotTaskContext, IProgress<BotTaskProgress>, CancellationToken, Task> execute) : IBotTask
    {
        public string Id => id;
        public Task ExecuteAsync(BotTaskContext context, IProgress<BotTaskProgress> progress,
            CancellationToken cancellationToken) => execute(context, progress, cancellationToken);
    }
}
