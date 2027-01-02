using SilkroadBot.Application.Inventory;
using SilkroadBot.Application.Party;
using SilkroadBot.Application.Pets;

namespace SilkroadBot.UnitTests;

public sealed class InventoryPartyPetSessionBridgeTests
{
    [Fact]
    public async Task InventoryBridge_PublishesAndClearsOnlyItsSession()
    {
        var provider = new InventoryProvider();
        var store = new InventoryStateStore();
        var id = Guid.NewGuid();
        var bridge = new InventorySessionBridge(id, provider, store);
        var snapshot = new InventorySnapshot("Hero", 20, [new InventoryItem(0, 100, "Sword")], DateTimeOffset.UtcNow);
        provider.Current = snapshot;
        await bridge.StartAsync();
        Assert.Same(snapshot, store.GetCurrent(id));
        bridge.Dispose();
        Assert.Null(store.GetCurrent(id));
    }

    [Fact]
    public async Task InventoryBridge_UnsubscribesWhenInitialReadFails()
    {
        var provider = new InventoryProvider { FailRead = true };
        var store = new InventoryStateStore();
        var id = Guid.NewGuid();
        using var bridge = new InventorySessionBridge(id, provider, store);

        await Assert.ThrowsAsync<InvalidOperationException>(() => bridge.StartAsync());
        provider.Raise(new InventorySnapshot("Hero", 10, [], DateTimeOffset.UtcNow));

        Assert.Null(store.GetCurrent(id));
        Assert.Equal(0, provider.SubscriberCount);
    }

    [Fact]
    public async Task PartyBridge_PublishesInitialAndChangedSnapshots()
    {
        var provider = new PartyProvider();
        var store = new PartyStateStore();
        var id = Guid.NewGuid();
        using var bridge = new PartySessionBridge(id, provider, store);
        var initial = new PartySnapshot("Hero", [new PartyMember("Hero", 90, isLeader: true)], DateTimeOffset.UnixEpoch);
        provider.Current = initial;
        await bridge.StartAsync();
        Assert.Same(initial, store.GetCurrent(id));
        var changed = new PartySnapshot("Hero", [new PartyMember("Hero", 90, isLeader: true), new PartyMember("Friend", 88)], DateTimeOffset.UnixEpoch.AddSeconds(1));
        provider.Raise(changed);
        Assert.Same(changed, store.GetCurrent(id));
    }

    [Fact]
    public async Task PetBridge_PublishesAndUnsubscribesOnDispose()
    {
        var provider = new PetProvider();
        var store = new PetStateStore();
        var id = Guid.NewGuid();
        var bridge = new PetSessionBridge(id, provider, store);
        var snapshot = new PetSnapshot("Hero", [new PetState(1, "Wolf", PetKind.Fellow, true)], DateTimeOffset.UtcNow);
        await bridge.StartAsync();
        provider.Raise(snapshot);
        Assert.Same(snapshot, store.GetCurrent(id));
        bridge.Dispose();
        provider.Raise(new PetSnapshot("Hero", [], DateTimeOffset.UtcNow.AddSeconds(1)));
        Assert.Null(store.GetCurrent(id));
    }

    private sealed class InventoryProvider : ICharacterInventoryProvider
    {
        private Action<InventorySnapshot>? _snapshotChanged;
        public event Action<InventorySnapshot>? SnapshotChanged { add => _snapshotChanged += value; remove => _snapshotChanged -= value; }
        public int SubscriberCount => _snapshotChanged?.GetInvocationList().Length ?? 0;
        public bool FailRead { get; set; }
        public InventorySnapshot? Current { get; set; }
        public Task<InventorySnapshot?> GetCurrentSnapshotAsync(CancellationToken cancellationToken = default) => FailRead ? Task.FromException<InventorySnapshot?>(new InvalidOperationException("read failed")) : Task.FromResult(Current);
        public void Raise(InventorySnapshot value) => _snapshotChanged?.Invoke(value);
    }
    private sealed class PartyProvider : ICharacterPartyProvider
    {
        public event Action<PartySnapshot>? SnapshotChanged;
        public PartySnapshot? Current { get; set; }
        public Task<PartySnapshot?> GetCurrentSnapshotAsync(CancellationToken cancellationToken = default) => Task.FromResult(Current);
        public void Raise(PartySnapshot value) => SnapshotChanged?.Invoke(value);
    }
    private sealed class PetProvider : ICharacterPetProvider
    {
        public event Action<PetSnapshot>? SnapshotChanged;
        public PetSnapshot? Current { get; set; }
        public Task<PetSnapshot?> GetCurrentSnapshotAsync(CancellationToken cancellationToken = default) => Task.FromResult(Current);
        public void Raise(PetSnapshot value) => SnapshotChanged?.Invoke(value);
    }
}
