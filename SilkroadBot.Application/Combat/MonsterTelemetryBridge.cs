namespace SilkroadBot.Application.Combat;

/// <summary>Bridges one adapter's monster observations into the session-scoped store.</summary>
public sealed class MonsterTelemetryBridge : IDisposable
{
    private readonly Guid sessionId;
    private readonly IMonsterTelemetryProvider provider;
    private readonly MonsterTelemetryStateStore store;
    private readonly SemaphoreSlim startGate = new(1, 1);
    private bool started;
    private bool disposed;

    public MonsterTelemetryBridge(Guid sessionId, IMonsterTelemetryProvider provider, MonsterTelemetryStateStore store)
    {
        if (sessionId == Guid.Empty) throw new ArgumentException("A session ID is required.", nameof(sessionId));
        this.sessionId = sessionId;
        this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        this.store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await startGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (started) return;
            provider.SnapshotChanged += OnSnapshotChanged;
            try
            {
                var initial = await provider.GetCurrentSnapshotAsync(cancellationToken).ConfigureAwait(false);
                if (initial is not null) store.Publish(sessionId, initial);
                started = true;
            }
            catch
            {
                provider.SnapshotChanged -= OnSnapshotChanged;
                throw;
            }
        }
        finally { startGate.Release(); }
    }

    private void OnSnapshotChanged(MonsterTelemetrySnapshot? snapshot)
    {
        if (disposed) return;
        if (snapshot is null) store.Clear(sessionId);
        else store.Publish(sessionId, snapshot);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        provider.SnapshotChanged -= OnSnapshotChanged;
        store.Clear(sessionId);
        startGate.Dispose();
    }
}
