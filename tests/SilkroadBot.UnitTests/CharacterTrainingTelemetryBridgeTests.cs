using SilkroadBot.Application.Training;

namespace SilkroadBot.UnitTests;

public sealed class CharacterTrainingTelemetryBridgeTests
{
    [Fact]
    public async Task StartAsync_SubscribeBeforeInitialReadAndPublishChanges()
    {
        var id = Guid.NewGuid();
        var provider = new FakeProvider();
        var store = new CharacterTrainingTelemetryStateStore();
        var bridge = new CharacterTrainingTelemetryBridge(id, provider, store);
        var initial = Snapshot(1, 10, 20);
        provider.Initial = initial;

        await bridge.StartAsync();

        Assert.Same(initial, store.GetCurrent(id));
        var next = Snapshot(2, 11, 21);
        provider.Raise(next);
        Assert.Same(next, store.GetCurrent(id));
        bridge.Dispose();
        Assert.Null(store.GetCurrent(id));
    }

    [Fact]
    public async Task StartAsync_RejectsStaleInitialSnapshotWhenNewerEventArrives()
    {
        var id = Guid.NewGuid();
        var provider = new FakeProvider();
        var store = new CharacterTrainingTelemetryStateStore();
        var bridge = new CharacterTrainingTelemetryBridge(id, provider, store);
        var newer = Snapshot(20, 10, 10);
        provider.OnRead = () => provider.Raise(newer);
        provider.Initial = Snapshot(10, 1, 1);

        await bridge.StartAsync();

        Assert.Same(newer, store.GetCurrent(id));
        bridge.Dispose();
    }

    [Fact]
    public async Task StartAsync_UnsubscribesWhenInitialReadFails()
    {
        var provider = new FakeProvider { FailRead = true };
        var bridge = new CharacterTrainingTelemetryBridge(
            Guid.NewGuid(), provider, new CharacterTrainingTelemetryStateStore());

        await Assert.ThrowsAsync<InvalidOperationException>(() => bridge.StartAsync());
        Assert.Equal(0, provider.SubscriberCount);
        bridge.Dispose();
    }

    private static CharacterTrainingTelemetrySnapshot Snapshot(int second, int level, int x) =>
        new(new CharacterTelemetry(true, level, x, 20), DateTimeOffset.UnixEpoch.AddSeconds(second));

    private sealed class FakeProvider : ICharacterTrainingTelemetryProvider
    {
        public event Action<CharacterTrainingTelemetrySnapshot?>? SnapshotChanged;
        public CharacterTrainingTelemetrySnapshot? Initial { get; set; }
        public bool FailRead { get; set; }
        public Action? OnRead { get; set; }
        public int SubscriberCount => SnapshotChanged?.GetInvocationList().Length ?? 0;
        public Task<CharacterTrainingTelemetrySnapshot?> GetCurrentSnapshotAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OnRead?.Invoke();
            return FailRead ? Task.FromException<CharacterTrainingTelemetrySnapshot?>(new InvalidOperationException())
                : Task.FromResult(Initial);
        }
        public void Raise(CharacterTrainingTelemetrySnapshot snapshot) => SnapshotChanged?.Invoke(snapshot);
    }
}
