namespace SilkroadBot.Application.Tasks;

public enum BotTaskState
{
    Starting,
    Running,
    Completed,
    Cancelled,
    Failed
}

public sealed record BotTaskProgress(int Percentage, string Stage, string Message)
{
    public BotTaskProgress Validate()
    {
        if (Percentage is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(Percentage));
        if (string.IsNullOrWhiteSpace(Stage))
            throw new ArgumentException("A task stage is required.", nameof(Stage));
        if (Message is null)
            throw new ArgumentNullException(nameof(Message));
        return this with { Stage = Stage.Trim(), Message = Message.Trim() };
    }
}

public sealed record BotTaskContext(Guid SessionId);

public sealed record BotTaskSnapshot(
    Guid SessionId,
    string TaskId,
    BotTaskState State,
    int ProgressPercentage,
    string Stage,
    string Message,
    DateTimeOffset UpdatedAtUtc,
    string? ErrorCode = null);

public sealed record BotTaskStartResult(bool Started, string Code, string Message, BotTaskSnapshot Snapshot);

public interface IBotTask
{
    string Id { get; }
    Task ExecuteAsync(
        BotTaskContext context,
        IProgress<BotTaskProgress> progress,
        CancellationToken cancellationToken);
}

/// <summary>
/// Runs one cancellable task per verified process session. It reports bounded progress
/// and safe error codes; it does not imply that a task has game-control capabilities.
/// </summary>
public sealed class BotTaskCoordinator
{
    private sealed class Runtime
    {
        public required IBotTask Task { get; init; }
        public required CancellationTokenSource Cancellation { get; init; }
        public required TaskCompletionSource Completion { get; init; }
        public required BotTaskSnapshot Snapshot { get; set; }
    }

    private readonly object gate = new();
    private readonly Dictionary<Guid, Runtime> active = [];
    private readonly Dictionary<Guid, BotTaskSnapshot> latest = [];

    public event Action<BotTaskSnapshot>? SnapshotChanged;

    public BotTaskSnapshot? GetSnapshot(Guid sessionId)
    {
        if (sessionId == Guid.Empty)
            throw new ArgumentException("A session ID is required.", nameof(sessionId));
        lock (gate)
            return latest.GetValueOrDefault(sessionId);
    }

    public BotTaskStartResult Start(Guid sessionId, IBotTask task)
    {
        if (sessionId == Guid.Empty)
            throw new ArgumentException("A verified session ID is required.", nameof(sessionId));
        ArgumentNullException.ThrowIfNull(task);
        if (string.IsNullOrWhiteSpace(task.Id) || task.Id.Length > 128)
            throw new ArgumentException("Task ID must contain 1 to 128 characters.", nameof(task));

        var snapshot = new BotTaskSnapshot(sessionId, task.Id.Trim(), BotTaskState.Starting,
            0, "Starting", "Task is being scheduled.", DateTimeOffset.UtcNow);
        Runtime runtime;
        lock (gate)
        {
            if (active.TryGetValue(sessionId, out var existing))
                return new BotTaskStartResult(false, "TASK_ALREADY_RUNNING",
                    "A task is already active for this client session.", existing.Snapshot);

            runtime = new Runtime
            {
                Task = task,
                Cancellation = new CancellationTokenSource(),
                Completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously),
                Snapshot = snapshot
            };
            active.Add(sessionId, runtime);
            latest[sessionId] = snapshot;
        }

        Publish(snapshot);
        _ = Task.Run(() => ExecuteAsync(runtime));
        return new BotTaskStartResult(true, "TASK_STARTED", "Task accepted.", snapshot);
    }

    public bool RequestCancellation(Guid sessionId)
    {
        if (sessionId == Guid.Empty)
            return false;

        Runtime? runtime;
        lock (gate)
            active.TryGetValue(sessionId, out runtime);
        if (runtime is null)
            return false;

        try
        {
            runtime.Cancellation.Cancel();
            return true;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
    }

    public async Task<bool> StopAsync(Guid sessionId)
    {
        Runtime? runtime;
        lock (gate)
            active.TryGetValue(sessionId, out runtime);
        if (runtime is null)
            return false;

        RequestCancellation(sessionId);
        await runtime.Completion.Task.ConfigureAwait(false);
        return true;
    }

    public async Task StopAllAsync()
    {
        Runtime[] runtimes;
        lock (gate)
            runtimes = active.Values.ToArray();

        foreach (var runtime in runtimes)
        {
            try { runtime.Cancellation.Cancel(); }
            catch (ObjectDisposedException) { }
        }

        await Task.WhenAll(runtimes.Select(runtime => runtime.Completion.Task)).ConfigureAwait(false);
    }

    private async Task ExecuteAsync(Runtime runtime)
    {
        var sessionId = runtime.Snapshot.SessionId;
        try
        {
            Update(runtime, new BotTaskProgress(0, "Running", "Task started."));
            var progress = new InlineProgress(value => Update(runtime, value));
            await runtime.Task.ExecuteAsync(
                new BotTaskContext(sessionId), progress, runtime.Cancellation.Token).ConfigureAwait(false);

            var finalState = runtime.Cancellation.IsCancellationRequested
                ? BotTaskState.Cancelled
                : BotTaskState.Completed;
            Update(runtime, new BotTaskProgress(
                finalState == BotTaskState.Completed ? 100 : runtime.Snapshot.ProgressPercentage,
                finalState.ToString(),
                finalState == BotTaskState.Completed ? "Task completed." : "Task cancelled."));
            SetState(runtime, finalState, null);
        }
        catch (OperationCanceledException) when (runtime.Cancellation.IsCancellationRequested)
        {
            SetState(runtime, BotTaskState.Cancelled, null);
        }
        catch
        {
            SetState(runtime, BotTaskState.Failed, "TASK_FAILED");
        }
        finally
        {
            lock (gate)
            {
                if (active.TryGetValue(sessionId, out var current) && ReferenceEquals(current, runtime))
                    active.Remove(sessionId);
            }
            runtime.Cancellation.Dispose();
            runtime.Completion.TrySetResult();
        }
    }

    private void Update(Runtime runtime, BotTaskProgress progress)
    {
        BotTaskProgress validated;
        try { validated = progress.Validate(); }
        catch { return; }

        BotTaskSnapshot snapshot;
        lock (gate)
        {
            if (!active.TryGetValue(runtime.Snapshot.SessionId, out var current) ||
                !ReferenceEquals(current, runtime) ||
                runtime.Snapshot.State is BotTaskState.Completed or BotTaskState.Cancelled or BotTaskState.Failed)
                return;

            var percentage = Math.Max(runtime.Snapshot.ProgressPercentage, validated.Percentage);
            snapshot = runtime.Snapshot with
            {
                State = BotTaskState.Running,
                ProgressPercentage = percentage,
                Stage = validated.Stage,
                Message = validated.Message,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            };
            runtime.Snapshot = snapshot;
            latest[snapshot.SessionId] = snapshot;
        }
        Publish(snapshot);
    }

    private void SetState(Runtime runtime, BotTaskState state, string? errorCode)
    {
        BotTaskSnapshot snapshot;
        lock (gate)
        {
            snapshot = runtime.Snapshot with
            {
                State = state,
                UpdatedAtUtc = DateTimeOffset.UtcNow,
                ErrorCode = errorCode,
                Message = state == BotTaskState.Failed
                    ? "Task failed. See safe diagnostics for details."
                    : runtime.Snapshot.Message
            };
            runtime.Snapshot = snapshot;
            latest[snapshot.SessionId] = snapshot;
        }
        Publish(snapshot);
    }

    private void Publish(BotTaskSnapshot snapshot)
    {
        var handlers = SnapshotChanged;
        if (handlers is null) return;
        foreach (Action<BotTaskSnapshot> handler in handlers.GetInvocationList())
        {
            try { handler(snapshot); }
            catch { /* Diagnostics subscribers cannot break task execution. */ }
        }
    }

    private sealed class InlineProgress(Action<BotTaskProgress> report) : IProgress<BotTaskProgress>
    {
        public void Report(BotTaskProgress value) => report(value);
    }
}
