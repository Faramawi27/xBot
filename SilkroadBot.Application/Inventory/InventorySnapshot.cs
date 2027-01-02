namespace SilkroadBot.Application.Inventory;

/// <summary>An observed item in one character's inventory or equipment slot.</summary>
public sealed record InventoryItem
{
    public InventoryItem(int slot, int itemId, string name, string? serverName = null, int quantity = 1, int? plusLevel = null, bool equipped = false)
    {
        if (slot < 0) throw new ArgumentOutOfRangeException(nameof(slot));
        if (itemId <= 0) throw new ArgumentOutOfRangeException(nameof(itemId));
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("An item name is required.", nameof(name));
        if (quantity < 1) throw new ArgumentOutOfRangeException(nameof(quantity));
        if (plusLevel is < 0) throw new ArgumentOutOfRangeException(nameof(plusLevel));
        Slot = slot; ItemId = itemId; Name = name.Trim();
        ServerName = string.IsNullOrWhiteSpace(serverName) ? null : serverName.Trim();
        Quantity = quantity; PlusLevel = plusLevel; Equipped = equipped;
    }
    public int Slot { get; }
    public int ItemId { get; }
    public string Name { get; }
    public string? ServerName { get; }
    public int Quantity { get; }
    public int? PlusLevel { get; }
    public bool Equipped { get; }
}

/// <summary>Immutable inventory observation. Empty slots are derived from capacity and occupied slots.</summary>
public sealed class InventorySnapshot
{
    public InventorySnapshot(string characterName, int capacity, IEnumerable<InventoryItem> items, DateTimeOffset capturedAt)
    {
        if (string.IsNullOrWhiteSpace(characterName)) throw new ArgumentException("A character name is required.", nameof(characterName));
        if (capacity < 0 || capacity > 256) throw new ArgumentOutOfRangeException(nameof(capacity));
        ArgumentNullException.ThrowIfNull(items);
        var values = items.ToArray();
        if (values.Any(x => x is null || x.Slot >= capacity)) throw new ArgumentException("Inventory item slots must be within capacity.", nameof(items));
        if (values.Select(x => x.Slot).Distinct().Count() != values.Length) throw new ArgumentException("Inventory slots must be unique.", nameof(items));
        CharacterName = characterName.Trim(); Capacity = capacity;
        Items = Array.AsReadOnly(values.OrderBy(x => x.Slot).ToArray()); CapturedAt = capturedAt;
    }
    public string CharacterName { get; }
    public int Capacity { get; }
    public IReadOnlyList<InventoryItem> Items { get; }
    public DateTimeOffset CapturedAt { get; }
    public int EmptySlots => Capacity - Items.Count;
}

public sealed class InventoryStateStore
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, InventorySnapshot> _snapshots = [];
    public event Action<Guid, InventorySnapshot?>? SnapshotChanged;
    public InventorySnapshot? GetCurrent(Guid sessionId) { Validate(sessionId); lock (_gate) return _snapshots.GetValueOrDefault(sessionId); }
    public void Publish(Guid sessionId, InventorySnapshot snapshot)
    {
        Validate(sessionId); ArgumentNullException.ThrowIfNull(snapshot);
        lock (_gate) { if (_snapshots.TryGetValue(sessionId, out var old) && old.CapturedAt > snapshot.CapturedAt) return; _snapshots[sessionId] = snapshot; }
        SnapshotChanged?.Invoke(sessionId, snapshot);
    }
    public void Clear(Guid sessionId) { Validate(sessionId); bool removed; lock (_gate) removed = _snapshots.Remove(sessionId); if (removed) SnapshotChanged?.Invoke(sessionId, null); }
    private static void Validate(Guid id) { if (id == Guid.Empty) throw new ArgumentException("A session ID is required.", nameof(id)); }
}
