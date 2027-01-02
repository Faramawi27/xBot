using SilkroadBot.Application.Plugins.Events;

namespace SilkroadBot.Application.Party;

/// <summary>Bridges one process-scoped party provider into the shared state store.</summary>
public sealed class PartySessionBridge : IDisposable
{
    private readonly object gate = new();
    private readonly Guid sessionId;
    private readonly ICharacterPartyProvider provider;
    private readonly PartyStateStore store;
    private readonly PluginEventDispatcher? eventDispatcher;
    private bool started, disposed;

    public PartySessionBridge(Guid sessionId, ICharacterPartyProvider provider, PartyStateStore store, PluginEventDispatcher? eventDispatcher = null)
    {
        if (sessionId == Guid.Empty) throw new ArgumentException("A session ID is required.", nameof(sessionId));
        this.sessionId = sessionId;
        this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        this.store = store ?? throw new ArgumentNullException(nameof(store));
        this.eventDispatcher = eventDispatcher;
    }
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        lock (gate) { ObjectDisposedException.ThrowIf(disposed, this); if (started) throw new InvalidOperationException("Bridge already started."); started = true; provider.SnapshotChanged += OnChanged; }
        try { var snapshot = await provider.GetCurrentSnapshotAsync(cancellationToken).ConfigureAwait(false); if (snapshot is not null) Publish(snapshot); }
        catch { lock (gate) { if (started && !disposed) { provider.SnapshotChanged -= OnChanged; started = false; } } throw; }
    }
    private void OnChanged(PartySnapshot snapshot) { if (snapshot is not null) Publish(snapshot); }
    private void Publish(PartySnapshot snapshot)
    {
        lock (gate)
        {
            if (!started || disposed) return;
            store.Publish(sessionId, snapshot);
        }
        if (eventDispatcher is not null)
            _ = eventDispatcher.PublishAsync(new PartyChangedEvent(sessionId, snapshot));
    }
    public void Dispose() { lock (gate) { if (disposed) return; disposed = true; if (started) provider.SnapshotChanged -= OnChanged; started = false; store.Clear(sessionId); } }
}
