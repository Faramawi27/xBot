namespace SilkroadBot.Application.Skills;

/// <summary>
/// Owns the lifecycle of live skill bridges, one per explicitly identified client session.
/// A session is registered only when an adapter supplies the skill-provider capability.
/// </summary>
public sealed class CharacterSkillSessionManager : IDisposable
{
    private readonly object gate = new();
    private readonly CharacterSkillStateStore stateStore;
    private readonly Dictionary<Guid, CharacterSkillSessionBridge> bridges = [];
    private bool disposed;

    public CharacterSkillSessionManager(CharacterSkillStateStore stateStore)
    {
        this.stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
    }

    public IReadOnlyCollection<Guid> ActiveSessionIds
    {
        get
        {
            lock (gate)
                return bridges.Keys.ToArray();
        }
    }

    public async Task StartAsync(
        Guid sessionId,
        ICharacterSkillProvider provider,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(provider);

        var bridge = new CharacterSkillSessionBridge(sessionId, provider, stateStore);
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (bridges.ContainsKey(sessionId))
                throw new InvalidOperationException("A skill provider is already registered for this session.");

            bridges.Add(sessionId, bridge);
        }

        try
        {
            await bridge.StartAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            lock (gate)
            {
                if (bridges.TryGetValue(sessionId, out var current) && ReferenceEquals(current, bridge))
                    bridges.Remove(sessionId);
            }

            bridge.Dispose();
            throw;
        }
    }

    public bool Stop(Guid sessionId)
    {
        CharacterSkillSessionBridge? bridge;
        lock (gate)
        {
            if (!bridges.Remove(sessionId, out bridge))
                return false;
        }

        bridge.Dispose();
        return true;
    }

    public void Dispose()
    {
        CharacterSkillSessionBridge[] active;
        lock (gate)
        {
            if (disposed)
                return;

            disposed = true;
            active = bridges.Values.ToArray();
            bridges.Clear();
        }

        foreach (var bridge in active)
            bridge.Dispose();
    }
}
