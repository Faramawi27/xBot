using SilkroadBot.Application.Clients;

namespace SilkroadBot.Application.Connections;

/// <summary>
/// Bridges one explicitly supported client login provider into the session state store.
/// It does not infer login from process presence, executable verification, or TCP state.
/// </summary>
public sealed class CharacterSessionBridge : IDisposable
{
    private readonly object gate = new();
    private readonly Guid sessionId;
    private readonly ICharacterSessionProvider provider;
    private readonly CharacterSessionStateStore store;
    private bool started;
    private bool disposed;

    public CharacterSessionBridge(
        Guid sessionId,
        ICharacterSessionProvider provider,
        CharacterSessionStateStore store)
    {
        if (sessionId == Guid.Empty)
            throw new ArgumentException("A session ID is required.", nameof(sessionId));

        this.sessionId = sessionId;
        this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        this.store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (started)
                throw new InvalidOperationException("The character session bridge has already started.");

            started = true;
            provider.SnapshotChanged += OnSnapshotChanged;
        }

        try
        {
            var snapshot = await provider.GetCurrentSnapshotAsync(cancellationToken).ConfigureAwait(false);
            if (snapshot is not null)
                PublishIfActive(snapshot);
        }
        catch
        {
            lock (gate)
            {
                if (started && !disposed)
                {
                    provider.SnapshotChanged -= OnSnapshotChanged;
                    started = false;
                }
            }

            throw;
        }
    }

    private void OnSnapshotChanged(CharacterSessionSnapshot snapshot)
    {
        if (snapshot is not null)
            PublishIfActive(snapshot);
    }

    private void PublishIfActive(CharacterSessionSnapshot snapshot)
    {
        lock (gate)
        {
            if (!started || disposed)
                return;

            store.Publish(sessionId, snapshot);
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
                return;

            disposed = true;
            if (started)
            {
                provider.SnapshotChanged -= OnSnapshotChanged;
                started = false;
            }

            store.Clear(sessionId);
        }
    }
}
