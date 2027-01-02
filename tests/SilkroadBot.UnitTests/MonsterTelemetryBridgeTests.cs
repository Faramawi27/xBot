using SilkroadBot.Application.Combat;

namespace SilkroadBot.UnitTests;

public sealed class MonsterTelemetryBridgeTests
{
    [Fact]
    public async Task StartAsync_PublishesInitialAndChangedSnapshots()
    {
        var id = Guid.NewGuid();
        var provider = new FakeProvider();
        var store = new MonsterTelemetryStateStore();
        var bridge = new MonsterTelemetryBridge(id, provider, store);
        provider.Initial = Snapshot(1, 10);

        await bridge.StartAsync();
        Assert.Same(provider.Initial, store.GetCurrent(id));

        var next = Snapshot(2, 20);
        provider.Raise(next);
        Assert.Same(next, store.GetCurrent(id));

        bridge.Dispose();
        Assert.Null(store.GetCurrent(id));
        Assert.Equal(0, provider.SubscriberCount);
    }

    [Fact]
    public async Task StartAsync_PreservesNewerEventWhenInitialReadIsStale()
    {
        var provider = new FakeProvider();
        var store = new MonsterTelemetryStateStore();
        var id = Guid.NewGuid();
        var bridge = new MonsterTelemetryBridge(id, provider, store);
        var newer = Snapshot(20, 20);
        provider.OnRead = () => provider.Raise(newer);
        provider.Initial = Snapshot(10, 10);

        await bridge.StartAsync();

        Assert.Same(newer, store.GetCurrent(id));
        bridge.Dispose();
    }

    [Fact]
    public void Snapshot_RejectsDuplicateEntityIds()
    {
        var monster = Monster(7);
        Assert.Throws<ArgumentException>(() => new MonsterTelemetrySnapshot(
            [monster, monster], DateTimeOffset.UtcNow));
    }

    private static MonsterTelemetrySnapshot Snapshot(int seconds, int x) =>
        new([Monster(1) with { X = x }], DateTimeOffset.UnixEpoch.AddSeconds(seconds));

    private static MonsterTelemetry Monster(int id) =>
        new(id, "Test Monster", 20, 100, 100, 100, 100, true, true);

    private sealed class FakeProvider : IMonsterTelemetryProvider
    {
        public event Action<MonsterTelemetrySnapshot?>? SnapshotChanged;
        public MonsterTelemetrySnapshot? Initial { get; set; }
        public Action? OnRead { get; set; }
        public int SubscriberCount => SnapshotChanged?.GetInvocationList().Length ?? 0;
        public Task<MonsterTelemetrySnapshot?> GetCurrentSnapshotAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OnRead?.Invoke();
            return Task.FromResult(Initial);
        }
        public void Raise(MonsterTelemetrySnapshot snapshot) => SnapshotChanged?.Invoke(snapshot);
    }
}
