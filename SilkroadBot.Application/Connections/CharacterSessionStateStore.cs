namespace SilkroadBot.Application.Connections;

/// <summary>
/// Stores login and selected-character observations independently for each verified
/// client process session. Unknown is the safe default until a provider reports state.
/// </summary>
public sealed class CharacterSessionStateStore
{
    public static CharacterSessionStateStore Shared { get; } = new();

    private readonly object gate = new();
    private readonly Dictionary<Guid, CharacterSessionSnapshot> snapshots = [];

    public event Action<Guid, CharacterSessionSnapshot?>? SnapshotChanged;

    public IReadOnlyList<Guid> GetSessionIds()
    {
        lock (gate)
            return snapshots.Keys.ToArray();
    }

    public CharacterSessionSnapshot GetCurrent(Guid sessionId)
    {
        ValidateSessionId(sessionId);
        lock (gate)
            return snapshots.GetValueOrDefault(sessionId) ??
                new CharacterSessionSnapshot(ClientLoginState.Unknown, null, null, DateTimeOffset.MinValue);
    }

    public bool TryGetCurrent(Guid sessionId, out CharacterSessionSnapshot? snapshot)
    {
        ValidateSessionId(sessionId);
        lock (gate)
            return snapshots.TryGetValue(sessionId, out snapshot);
    }

    public bool Publish(Guid sessionId, CharacterSessionSnapshot snapshot)
    {
        ValidateSessionId(sessionId);
        ArgumentNullException.ThrowIfNull(snapshot);

        lock (gate)
        {
            if (snapshots.TryGetValue(sessionId, out var current) &&
                current.CapturedAt > snapshot.CapturedAt)
                return false;

            snapshots[sessionId] = snapshot;
        }

        SnapshotChanged?.Invoke(sessionId, snapshot);
        return true;
    }

    public void Clear(Guid sessionId)
    {
        ValidateSessionId(sessionId);
        bool removed;
        lock (gate)
            removed = snapshots.Remove(sessionId);

        if (removed)
            SnapshotChanged?.Invoke(sessionId, null);
    }

    private static void ValidateSessionId(Guid sessionId)
    {
        if (sessionId == Guid.Empty)
            throw new ArgumentException("A session ID is required.", nameof(sessionId));
    }
}
