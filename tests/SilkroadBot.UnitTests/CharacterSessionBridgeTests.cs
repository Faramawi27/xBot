using SilkroadBot.Application.Clients;
using SilkroadBot.Application.Connections;

namespace SilkroadBot.UnitTests;

public sealed class CharacterSessionBridgeTests
{
    [Fact]
    public async Task StartAsync_PublishesInitialAndChangedSnapshots()
    {
        var provider = new FakeProvider();
        var store = new CharacterSessionStateStore();
        var sessionId = Guid.NewGuid();
        using var bridge = new CharacterSessionBridge(sessionId, provider, store);
        var initial = LoggedIn("First");
        provider.Current = initial;

        await bridge.StartAsync();

        Assert.Same(initial, store.GetCurrent(sessionId));
        var updated = LoggedIn("Second", DateTimeOffset.UnixEpoch.AddSeconds(1));
        provider.Raise(updated);
        Assert.Same(updated, store.GetCurrent(sessionId));
    }

    [Fact]
    public async Task StartAsync_DelayedInitialSnapshotCannotReplaceNewerEvent()
    {
        var provider = new FakeProvider();
        var store = new CharacterSessionStateStore();
        var sessionId = Guid.NewGuid();
        using var bridge = new CharacterSessionBridge(sessionId, provider, store);
        provider.Current = LoggedIn("Old");
        provider.BeforeReturn = () => provider.Raise(LoggedIn(
            "New", DateTimeOffset.UnixEpoch.AddSeconds(1)));

        await bridge.StartAsync();

        Assert.Equal("New", store.GetCurrent(sessionId).CharacterName);
    }

    [Fact]
    public async Task Dispose_UnsubscribesAndClearsItsSession()
    {
        var provider = new FakeProvider();
        var store = new CharacterSessionStateStore();
        var sessionId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        store.Publish(otherId, LoggedIn("Other"));
        var bridge = new CharacterSessionBridge(sessionId, provider, store);

        await bridge.StartAsync();
        provider.Raise(LoggedIn("Active"));
        bridge.Dispose();
        provider.Raise(LoggedIn("Ignored", DateTimeOffset.UnixEpoch.AddSeconds(5)));

        Assert.False(store.TryGetCurrent(sessionId, out _));
        Assert.Equal("Other", store.GetCurrent(otherId).CharacterName);
    }

    [Fact]
    public async Task StartAsync_CannotStartTwice()
    {
        using var bridge = new CharacterSessionBridge(
            Guid.NewGuid(), new FakeProvider(), new CharacterSessionStateStore());

        await bridge.StartAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => bridge.StartAsync());
    }

    private static CharacterSessionSnapshot LoggedIn(
        string name, DateTimeOffset? capturedAt = null) =>
        new(ClientLoginState.LoggedIn, name, "DuckRoad", capturedAt ?? DateTimeOffset.UnixEpoch);

    private sealed class FakeProvider : ICharacterSessionProvider
    {
        public event Action<CharacterSessionSnapshot>? SnapshotChanged;
        public CharacterSessionSnapshot? Current { get; set; }
        public Action? BeforeReturn { get; set; }

        public Task<CharacterSessionSnapshot?> GetCurrentSnapshotAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            BeforeReturn?.Invoke();
            return Task.FromResult(Current);
        }

        public void Raise(CharacterSessionSnapshot snapshot) => SnapshotChanged?.Invoke(snapshot);
    }
}
