using SilkroadBot.Application.Navigation;

namespace SilkroadBot.UnitTests;

public sealed class CharacterWorldPositionTelemetryTests
{
    [Fact]
    public async Task Bridge_PublishesInitialAndLivePositions_AndClearsOnDispose()
    {
        var session = Guid.NewGuid();
        var provider = new FakeProvider(new CharacterWorldPositionSnapshot(1.5, 2.5, 3, "A", DateTimeOffset.UtcNow));
        var store = new CharacterWorldPositionStateStore();
        var bridge = new CharacterWorldPositionBridge(session, provider, store);

        await bridge.StartAsync();
        Assert.Equal(1.5, store.GetCurrent(session)?.X);
        provider.Publish(new CharacterWorldPositionSnapshot(8.25, 9.5, null, "B", DateTimeOffset.UtcNow.AddSeconds(1)));
        Assert.Equal(8.25, store.GetCurrent(session)?.X);
        provider.Publish(new CharacterWorldPositionSnapshot(double.NaN, 5, null, null, DateTimeOffset.UtcNow.AddSeconds(2)));
        Assert.Equal(8.25, store.GetCurrent(session)?.X);

        bridge.Dispose();
        Assert.Null(store.GetCurrent(session));
        Assert.Equal(0, provider.SubscriberCount);
    }

    [Fact]
    public void Store_RejectsStaleAndInvalidCoordinates()
    {
        var store = new CharacterWorldPositionStateStore();
        var session = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        Assert.True(store.Publish(session, new CharacterWorldPositionSnapshot(1, 2, null, null, now)));
        Assert.False(store.Publish(session, new CharacterWorldPositionSnapshot(3, 4, null, null, now.AddSeconds(-1))));
        Assert.Throws<ArgumentException>(() => store.Publish(session,
            new CharacterWorldPositionSnapshot(double.NaN, 4, null, null, now.AddSeconds(1))));
        Assert.Equal(1, store.GetCurrent(session)?.X);
    }

    private sealed class FakeProvider(CharacterWorldPositionSnapshot? initial) : ICharacterWorldPositionProvider
    {
        public event Action<CharacterWorldPositionSnapshot?>? PositionChanged;
        public int SubscriberCount => PositionChanged?.GetInvocationList().Length ?? 0;
        public Task<CharacterWorldPositionSnapshot?> GetCurrentPositionAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(initial);
        public void Publish(CharacterWorldPositionSnapshot snapshot) => PositionChanged?.Invoke(snapshot);
    }
}
