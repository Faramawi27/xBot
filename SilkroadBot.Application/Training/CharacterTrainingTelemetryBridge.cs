namespace SilkroadBot.Application.Training;

/// <summary>Bridges one adapter provider into a session-scoped training telemetry store.</summary>
public sealed class CharacterTrainingTelemetryBridge : IDisposable
{
    private readonly Guid sessionId;
    private readonly ICharacterTrainingTelemetryProvider provider;
    private readonly CharacterTrainingTelemetryStateStore store;
    private readonly SemaphoreSlim startGate = new(1, 1);
    private bool started;
    private bool disposed;

    public CharacterTrainingTelemetryBridge(Guid sessionId,
        ICharacterTrainingTelemetryProvider provider,
        CharacterTrainingTelemetryStateStore store)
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

    private void OnSnapshotChanged(CharacterTrainingTelemetrySnapshot? snapshot)
    {
        if (!disposed && snapshot is not null) store.Publish(sessionId, snapshot);
        else if (!disposed) store.Clear(sessionId);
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
