namespace SilkroadBot.Application.Navigation;

/// <summary>Verified world coordinates observed for one client process session.</summary>
public sealed record CharacterWorldPositionSnapshot(
    double X,
    double Y,
    double? Z,
    string? RegionId,
    DateTimeOffset CapturedAtUtc)
{
    public bool IsValid => double.IsFinite(X) && double.IsFinite(Y) &&
        (!Z.HasValue || double.IsFinite(Z.Value));
}

/// <summary>Optional adapter capability for live world-position telemetry.</summary>
public interface ICharacterWorldPositionProvider
{
    event Action<CharacterWorldPositionSnapshot?>? PositionChanged;
    Task<CharacterWorldPositionSnapshot?> GetCurrentPositionAsync(
        CancellationToken cancellationToken = default);
}

/// <summary>Stores the latest verified world position independently per process session.</summary>
public sealed class CharacterWorldPositionStateStore
{
    private readonly object gate = new();
    private readonly Dictionary<Guid, CharacterWorldPositionSnapshot> positions = [];

    public event Action<Guid, CharacterWorldPositionSnapshot?>? PositionChanged;

    public CharacterWorldPositionSnapshot? GetCurrent(Guid sessionId)
    {
        Validate(sessionId);
        lock (gate) return positions.GetValueOrDefault(sessionId);
    }

    public bool Publish(Guid sessionId, CharacterWorldPositionSnapshot snapshot)
    {
        Validate(sessionId);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!snapshot.IsValid) throw new ArgumentException("World coordinates must be finite.", nameof(snapshot));
        lock (gate)
        {
            if (positions.TryGetValue(sessionId, out var current) &&
                current.CapturedAtUtc > snapshot.CapturedAtUtc) return false;
            positions[sessionId] = snapshot;
        }
        Notify(sessionId, snapshot);
        return true;
    }

    public void Clear(Guid sessionId)
    {
        Validate(sessionId);
        bool removed;
        lock (gate) removed = positions.Remove(sessionId);
        if (removed) Notify(sessionId, null);
    }

    private void Notify(Guid id, CharacterWorldPositionSnapshot? snapshot)
    {
        var handlers = PositionChanged;
        if (handlers is null) return;
        foreach (Action<Guid, CharacterWorldPositionSnapshot?> handler in handlers.GetInvocationList())
            try { handler(id, snapshot); } catch { /* Observers cannot interrupt telemetry. */ }
    }

    private static void Validate(Guid sessionId)
    {
        if (sessionId == Guid.Empty) throw new ArgumentException("A session ID is required.", nameof(sessionId));
    }
}

/// <summary>Bridges one adapter position provider into its process-session store.</summary>
public sealed class CharacterWorldPositionBridge : IDisposable
{
    private readonly Guid sessionId;
    private readonly ICharacterWorldPositionProvider provider;
    private readonly CharacterWorldPositionStateStore store;
    private bool started;
    private bool disposed;

    public CharacterWorldPositionBridge(Guid sessionId, ICharacterWorldPositionProvider provider,
        CharacterWorldPositionStateStore store)
    {
        if (sessionId == Guid.Empty) throw new ArgumentException("A session ID is required.", nameof(sessionId));
        this.sessionId = sessionId;
        this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        this.store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (started) return;
        provider.PositionChanged += OnPositionChanged;
        try
        {
            var initial = await provider.GetCurrentPositionAsync(cancellationToken).ConfigureAwait(false);
            if (initial is { IsValid: true }) store.Publish(sessionId, initial);
            started = true;
        }
        catch
        {
            provider.PositionChanged -= OnPositionChanged;
            throw;
        }
    }

    private void OnPositionChanged(CharacterWorldPositionSnapshot? snapshot)
    {
        if (disposed) return;
        if (snapshot is null) store.Clear(sessionId);
        else if (snapshot.IsValid) store.Publish(sessionId, snapshot);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        provider.PositionChanged -= OnPositionChanged;
        store.Clear(sessionId);
    }
}
