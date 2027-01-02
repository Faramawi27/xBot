namespace SilkroadBot.Application.Party;

/// <summary>An observed member of the current party.</summary>
public sealed record PartyMember
{
    public PartyMember(string name, int level, uint? playerId = null, bool isLeader = false, string? job = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A member name is required.", nameof(name));
        if (level < 0 || level > 200) throw new ArgumentOutOfRangeException(nameof(level));
        Name = name.Trim(); Level = level; PlayerId = playerId; IsLeader = isLeader;
        Job = string.IsNullOrWhiteSpace(job) ? null : job.Trim();
    }
    public string Name { get; }
    public int Level { get; }
    public uint? PlayerId { get; }
    public bool IsLeader { get; }
    public string? Job { get; }
}

public sealed class PartySnapshot
{
    public PartySnapshot(string characterName, IEnumerable<PartyMember> members, DateTimeOffset capturedAt)
    {
        if (string.IsNullOrWhiteSpace(characterName)) throw new ArgumentException("A character name is required.", nameof(characterName));
        ArgumentNullException.ThrowIfNull(members);
        var values = members.ToArray();
        if (values.Any(x => x is null)) throw new ArgumentException("Party members cannot contain null values.", nameof(members));
        if (values.Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != values.Length) throw new ArgumentException("Party member names must be unique.", nameof(members));
        CharacterName = characterName.Trim(); Members = Array.AsReadOnly(values); CapturedAt = capturedAt;
    }
    public string CharacterName { get; }
    public IReadOnlyList<PartyMember> Members { get; }
    public DateTimeOffset CapturedAt { get; }
    public PartyMember? Leader => Members.FirstOrDefault(x => x.IsLeader);
}

public sealed class PartyStateStore
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, PartySnapshot> _snapshots = [];
    public event Action<Guid, PartySnapshot?>? SnapshotChanged;
    public PartySnapshot? GetCurrent(Guid sessionId) { Validate(sessionId); lock (_gate) return _snapshots.GetValueOrDefault(sessionId); }
    public void Publish(Guid sessionId, PartySnapshot snapshot)
    {
        Validate(sessionId); ArgumentNullException.ThrowIfNull(snapshot);
        lock (_gate) { if (_snapshots.TryGetValue(sessionId, out var old) && old.CapturedAt > snapshot.CapturedAt) return; _snapshots[sessionId] = snapshot; }
        SnapshotChanged?.Invoke(sessionId, snapshot);
    }
    public void Clear(Guid sessionId) { Validate(sessionId); bool removed; lock (_gate) removed = _snapshots.Remove(sessionId); if (removed) SnapshotChanged?.Invoke(sessionId, null); }
    private static void Validate(Guid id) { if (id == Guid.Empty) throw new ArgumentException("A session ID is required.", nameof(id)); }
}
