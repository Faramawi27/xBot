namespace SilkroadBot.Application.Pets;

public enum PetKind { Unknown, Pickup, Transport, Mount, Fellow }

/// <summary>An observed summoned pet. Inventory items that could summon pets belong to Inventory.</summary>
public sealed record PetState
{
    public PetState(uint uniqueId, string name, PetKind kind, bool isSummoned, bool isMounted = false, int? health = null)
    {
        if (uniqueId == 0) throw new ArgumentOutOfRangeException(nameof(uniqueId));
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A pet name is required.", nameof(name));
        if (health is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(health));
        UniqueId = uniqueId; Name = name.Trim(); Kind = kind; IsSummoned = isSummoned; IsMounted = isMounted; Health = health;
    }
    public uint UniqueId { get; }
    public string Name { get; }
    public PetKind Kind { get; }
    public bool IsSummoned { get; }
    public bool IsMounted { get; }
    public int? Health { get; }
}

public sealed class PetSnapshot
{
    public PetSnapshot(string characterName, IEnumerable<PetState> pets, DateTimeOffset capturedAt)
    {
        if (string.IsNullOrWhiteSpace(characterName)) throw new ArgumentException("A character name is required.", nameof(characterName));
        ArgumentNullException.ThrowIfNull(pets);
        var values = pets.ToArray();
        if (values.Any(x => x is null)) throw new ArgumentException("Pet entries cannot contain null values.", nameof(pets));
        if (values.Select(x => x.UniqueId).Distinct().Count() != values.Length) throw new ArgumentException("Pet IDs must be unique.", nameof(pets));
        CharacterName = characterName.Trim(); Pets = Array.AsReadOnly(values); CapturedAt = capturedAt;
    }
    public string CharacterName { get; }
    public IReadOnlyList<PetState> Pets { get; }
    public DateTimeOffset CapturedAt { get; }
}

public sealed class PetStateStore
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, PetSnapshot> _snapshots = [];
    public event Action<Guid, PetSnapshot?>? SnapshotChanged;
    public PetSnapshot? GetCurrent(Guid sessionId) { Validate(sessionId); lock (_gate) return _snapshots.GetValueOrDefault(sessionId); }
    public void Publish(Guid sessionId, PetSnapshot snapshot)
    {
        Validate(sessionId); ArgumentNullException.ThrowIfNull(snapshot);
        lock (_gate) { if (_snapshots.TryGetValue(sessionId, out var old) && old.CapturedAt > snapshot.CapturedAt) return; _snapshots[sessionId] = snapshot; }
        SnapshotChanged?.Invoke(sessionId, snapshot);
    }
    public void Clear(Guid sessionId) { Validate(sessionId); bool removed; lock (_gate) removed = _snapshots.Remove(sessionId); if (removed) SnapshotChanged?.Invoke(sessionId, null); }
    private static void Validate(Guid id) { if (id == Guid.Empty) throw new ArgumentException("A session ID is required.", nameof(id)); }
}
