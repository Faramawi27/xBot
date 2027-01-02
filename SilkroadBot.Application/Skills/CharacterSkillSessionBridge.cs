namespace SilkroadBot.Application.Skills;

/// <summary>
/// Connects one live client-skill provider to the shared session-scoped store.
/// The adapter remains responsible for observing the supported game client.
/// </summary>
public sealed class CharacterSkillSessionBridge : IDisposable
{
    private readonly object gate = new();
    private readonly Guid sessionId;
    private readonly ICharacterSkillProvider provider;
    private readonly CharacterSkillStateStore store;
    private bool started;
    private bool disposed;

    public CharacterSkillSessionBridge(
        Guid sessionId,
        ICharacterSkillProvider provider,
        CharacterSkillStateStore store)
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
                throw new InvalidOperationException("The skill session bridge has already started.");

            started = true;
            provider.SnapshotChanged += OnSnapshotChanged;
        }

        try
        {
            var snapshot = await provider.GetCurrentSnapshotAsync(cancellationToken)
                .ConfigureAwait(false);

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

    private void OnSnapshotChanged(CharacterSkillSnapshot snapshot)
    {
        if (snapshot is not null)
            PublishIfActive(snapshot);
    }

    private void PublishIfActive(CharacterSkillSnapshot snapshot)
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
