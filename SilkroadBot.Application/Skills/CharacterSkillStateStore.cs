namespace SilkroadBot.Application.Skills;

/// <summary>
/// Holds immutable learned-skill snapshots independently for each runtime session.
/// Consumers such as Skills, Attack, and Buff read the same session-scoped state.
/// </summary>
public sealed class CharacterSkillStateStore
{
    public static CharacterSkillStateStore Shared { get; } = new();
    private readonly object gate = new();
    private readonly Dictionary<Guid, CharacterSkillSnapshot> snapshots = [];

    public event Action<Guid, CharacterSkillSnapshot?>? SnapshotChanged;

    public IReadOnlyList<Guid> GetSessionIds()
    {
        lock (gate)
            return snapshots.Keys.ToArray();
    }

    public CharacterSkillSnapshot? GetCurrent(Guid sessionId)
    {
        if (sessionId == Guid.Empty)
            throw new ArgumentException("A session ID is required.", nameof(sessionId));

        lock (gate)
            return snapshots.GetValueOrDefault(sessionId);
    }

    public void Publish(Guid sessionId, CharacterSkillSnapshot snapshot)
    {
        if (sessionId == Guid.Empty)
            throw new ArgumentException("A session ID is required.", nameof(sessionId));
        ArgumentNullException.ThrowIfNull(snapshot);

        lock (gate)
        {
            // Do not let a delayed initial read overwrite a newer adapter event.
            if (snapshots.TryGetValue(sessionId, out var current) &&
                current.CapturedAt > snapshot.CapturedAt)
                return;

            snapshots[sessionId] = snapshot;
        }

        SnapshotChanged?.Invoke(sessionId, snapshot);
    }

    public void Clear(Guid sessionId)
    {
        if (sessionId == Guid.Empty)
            throw new ArgumentException("A session ID is required.", nameof(sessionId));

        bool removed;
        lock (gate)
            removed = snapshots.Remove(sessionId);

        if (removed)
            SnapshotChanged?.Invoke(sessionId, null);
    }
}
