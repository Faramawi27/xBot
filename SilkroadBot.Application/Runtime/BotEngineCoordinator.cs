using System.Collections.Concurrent;

namespace SilkroadBot.Application.Runtime;

/// <summary>
/// Coordinates a deterministic, cancellable lifecycle for one bot-engine session per
/// verified client session. Modules are initialized and started in registration order,
/// and stopped in reverse order. It does not synthesize client telemetry or commands.
/// </summary>
public sealed class BotEngineCoordinator : IAsyncDisposable
{
    private readonly IReadOnlyList<IBotEngineModule> modules;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly ConcurrentDictionary<Guid, RuntimeSession> sessions = new();
    private bool disposed;

    public BotEngineCoordinator(IEnumerable<IBotEngineModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        var registered = modules.ToArray();
        if (registered.Any(x => x is null))
            throw new ArgumentException("Module registrations cannot contain null.", nameof(modules));
        if (registered.Any(x => string.IsNullOrWhiteSpace(x.Id)) ||
            registered.GroupBy(x => x.Id, StringComparer.OrdinalIgnoreCase).Any(x => x.Count() > 1))
            throw new ArgumentException("Module IDs must be non-empty and unique.", nameof(modules));
        this.modules = Array.AsReadOnly(registered);
    }

    public event Action<BotEngineSnapshot>? StateChanged;

    public async Task<BotEngineCommandResult> PrepareAsync(
        BotEngineSessionOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.SessionId == Guid.Empty || string.IsNullOrWhiteSpace(options.ClientAdapterId) ||
            string.IsNullOrWhiteSpace(options.ClientVersion) || string.IsNullOrWhiteSpace(options.ServerProfileId))
            return Failure("INVALID_SESSION", "A verified session, client adapter, version, and server profile are required.",
                new BotEngineSnapshot(options.SessionId, BotEngineState.Stopped, DateTimeOffset.UtcNow));

        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (sessions.TryGetValue(options.SessionId, out var existing) &&
                existing.Snapshot.State is not (BotEngineState.Stopped or BotEngineState.Faulted))
                return Failure("SESSION_EXISTS", "The engine session is already prepared or active.", existing.Snapshot);

            var runtime = new RuntimeSession(options);
            sessions[options.SessionId] = runtime;
            Publish(runtime, BotEngineState.Starting, "Preparing runtime modules.");
            try
            {
                foreach (var module in modules)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    runtime.Initialized.Add(module);
                    try
                    {
                        await module.InitializeAsync(options, cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception exception) when (!module.IsRequired && exception is not OperationCanceledException)
                    {
                        runtime.Initialized.Remove(module);
                        try { await module.StopAsync(options, CancellationToken.None).ConfigureAwait(false); }
                        catch { }
                        runtime.OptionalModuleFailures.Add(module.Id);
                    }
                }

                Publish(runtime, BotEngineState.Ready,
                    runtime.OptionalModuleFailures.Count == 0
                        ? "Engine is ready. Start must be requested explicitly."
                        : "Engine is ready; one or more optional modules failed to initialize.");
                return Success("READY", "Engine prepared and waiting for an explicit start command.", runtime.Snapshot);
            }
            catch (OperationCanceledException)
            {
                await RollbackAsync(runtime).ConfigureAwait(false);
                Publish(runtime, BotEngineState.Stopped, "Preparation was cancelled.");
                throw;
            }
            catch
            {
                await RollbackAsync(runtime).ConfigureAwait(false);
                Publish(runtime, BotEngineState.Faulted, "A required module failed to initialize.", "MODULE_INITIALIZATION_FAILED");
                return Failure("MODULE_INITIALIZATION_FAILED", "A required module failed to initialize.", runtime.Snapshot);
            }
        }
        finally { gate.Release(); }
    }

    public async Task<BotEngineCommandResult> StartAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!sessions.TryGetValue(sessionId, out var runtime))
                return Failure("SESSION_NOT_FOUND", "No prepared engine session exists.",
                    new BotEngineSnapshot(sessionId, BotEngineState.Stopped, DateTimeOffset.UtcNow));
            if (runtime.Snapshot.State != BotEngineState.Ready)
                return Failure("INVALID_STATE", "Only a Ready engine session can be started.", runtime.Snapshot);

            Publish(runtime, BotEngineState.Starting, "Starting runtime modules.");
            try
            {
                foreach (var module in runtime.Initialized)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await module.StartAsync(runtime.Options, cancellationToken).ConfigureAwait(false);
                    runtime.Started.Add(module);
                }
                Publish(runtime, BotEngineState.Running, "Engine modules are running.");
                return Success("RUNNING", "Engine started.", runtime.Snapshot);
            }
            catch (OperationCanceledException)
            {
                await RollbackAsync(runtime).ConfigureAwait(false);
                Publish(runtime, BotEngineState.Stopped, "Start was cancelled.");
                throw;
            }
            catch
            {
                await RollbackAsync(runtime).ConfigureAwait(false);
                Publish(runtime, BotEngineState.Faulted, "A runtime module failed to start.", "MODULE_START_FAILED");
                return Failure("MODULE_START_FAILED", "A runtime module failed to start.", runtime.Snapshot);
            }
        }
        finally { gate.Release(); }
    }

    public async Task<BotEngineCommandResult> StopAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!sessions.TryGetValue(sessionId, out var runtime))
                return Success("ALREADY_STOPPED", "No active engine session exists.",
                    new BotEngineSnapshot(sessionId, BotEngineState.Stopped, DateTimeOffset.UtcNow));
            if (runtime.Snapshot.State == BotEngineState.Stopped)
                return Success("ALREADY_STOPPED", "Engine is already stopped.", runtime.Snapshot);

            Publish(runtime, BotEngineState.Stopping, "Stopping runtime modules.");
            var failed = await StopStartedAsync(runtime).ConfigureAwait(false);
            failed |= await StopInitializedAsync(runtime).ConfigureAwait(false);
            if (failed)
            {
                Publish(runtime, BotEngineState.Faulted, "One or more modules failed to stop.", "MODULE_STOP_FAILED");
                return Failure("MODULE_STOP_FAILED", "One or more modules failed to stop.", runtime.Snapshot);
            }
            Publish(runtime, BotEngineState.Stopped, "Engine stopped.");
            return Success("STOPPED", "Engine stopped.", runtime.Snapshot);
        }
        finally { gate.Release(); }
    }

    public BotEngineSnapshot? GetSnapshot(Guid sessionId) =>
        sessions.TryGetValue(sessionId, out var runtime) ? Volatile.Read(ref runtime.Snapshot) : null;

    private async Task RollbackAsync(RuntimeSession runtime)
    {
        await StopStartedAsync(runtime).ConfigureAwait(false);
        foreach (var module in runtime.Initialized.AsEnumerable().Reverse().ToArray())
        {
            try { await module.StopAsync(runtime.Options, CancellationToken.None).ConfigureAwait(false); }
            catch { }
            runtime.Initialized.Remove(module);
        }
    }

    private static async Task<bool> StopStartedAsync(RuntimeSession runtime)
    {
        var failed = false;
        foreach (var module in runtime.Started.AsEnumerable().Reverse().ToArray())
        {
            try { await module.StopAsync(runtime.Options, CancellationToken.None).ConfigureAwait(false); }
            catch { failed = true; }
            runtime.Started.Remove(module);
            runtime.Initialized.Remove(module);
        }
        return failed;
    }

    private static async Task<bool> StopInitializedAsync(RuntimeSession runtime)
    {
        var failed = false;
        foreach (var module in runtime.Initialized.AsEnumerable().Reverse().ToArray())
        {
            try { await module.StopAsync(runtime.Options, CancellationToken.None).ConfigureAwait(false); }
            catch { failed = true; }
            runtime.Initialized.Remove(module);
        }
        return failed;
    }

    private void Publish(RuntimeSession runtime, BotEngineState state, string message, string? errorCode = null)
    {
        Volatile.Write(ref runtime.Snapshot,
            new BotEngineSnapshot(runtime.Options.SessionId, state, DateTimeOffset.UtcNow, errorCode, message));
        var handlers = StateChanged;
        if (handlers is null) return;
        foreach (Action<BotEngineSnapshot> handler in handlers.GetInvocationList())
        {
            try { handler(runtime.Snapshot); } catch { }
        }
    }

    private static BotEngineCommandResult Success(string code, string message, BotEngineSnapshot snapshot) =>
        new(true, code, message, snapshot);
    private static BotEngineCommandResult Failure(string code, string message, BotEngineSnapshot snapshot) =>
        new(false, code, message, snapshot);

    public async ValueTask DisposeAsync()
    {
        if (disposed) return;
        await gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (disposed) return;
            disposed = true;
            foreach (var runtime in sessions.Values)
            {
                await StopStartedAsync(runtime).ConfigureAwait(false);
                await StopInitializedAsync(runtime).ConfigureAwait(false);
                if (runtime.Snapshot.State != BotEngineState.Stopped)
                    Publish(runtime, BotEngineState.Stopped, "Engine disposed.");
            }
            sessions.Clear();
        }
        finally
        {
            gate.Release();
        }
    }

    private sealed class RuntimeSession(BotEngineSessionOptions options)
    {
        public BotEngineSessionOptions Options { get; } = options;
        public List<IBotEngineModule> Initialized { get; } = [];
        public List<IBotEngineModule> Started { get; } = [];
        public List<string> OptionalModuleFailures { get; } = [];
        public BotEngineSnapshot Snapshot { get; set; } =
            new(options.SessionId, BotEngineState.Stopped, DateTimeOffset.UtcNow);
    }
}
