using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class CharacterSkillSessionBridgeTests
{
    [Fact]
    public async Task StartAsync_PublishesInitialAndSubsequentSnapshots()
    {
        var provider = new FakeProvider();
        var store = new CharacterSkillStateStore();
        var sessionId = Guid.NewGuid();
        using var bridge = new CharacterSkillSessionBridge(sessionId, provider, store);
        var initial = Snapshot("First", DateTimeOffset.UnixEpoch);
        provider.Current = initial;

        await bridge.StartAsync();

        Assert.Same(initial, store.GetCurrent(sessionId));

        var updated = Snapshot("Second", DateTimeOffset.UnixEpoch.AddSeconds(1));
        provider.Raise(updated);

        Assert.Same(updated, store.GetCurrent(sessionId));
    }

    [Fact]
    public async Task StartAsync_DelayedInitialReadCannotOverwriteNewerEvent()
    {
        var provider = new FakeProvider();
        var store = new CharacterSkillStateStore();
        var sessionId = Guid.NewGuid();
        using var bridge = new CharacterSkillSessionBridge(sessionId, provider, store);
        var initial = Snapshot("Initial", DateTimeOffset.UnixEpoch);
        provider.Current = initial;

        provider.BeforeReturn = () =>
            provider.Raise(Snapshot("Newer", DateTimeOffset.UnixEpoch.AddSeconds(1)));

        await bridge.StartAsync();

        Assert.Equal("Newer", store.GetCurrent(sessionId)?.CharacterName);
    }

    [Fact]
    public async Task Dispose_UnsubscribesAndClearsOnlyItsSession()
    {
        var provider = new FakeProvider();
        var store = new CharacterSkillStateStore();
        var sessionId = Guid.NewGuid();
        var otherSessionId = Guid.NewGuid();
        store.Publish(otherSessionId, Snapshot("Other", DateTimeOffset.UnixEpoch));
        var bridge = new CharacterSkillSessionBridge(sessionId, provider, store);

        await bridge.StartAsync();
        provider.Raise(Snapshot("Active", DateTimeOffset.UnixEpoch));
        bridge.Dispose();
        provider.Raise(Snapshot("Ignored", DateTimeOffset.UnixEpoch.AddSeconds(1)));

        Assert.Null(store.GetCurrent(sessionId));
        Assert.Equal("Other", store.GetCurrent(otherSessionId)?.CharacterName);
    }

    [Fact]
    public async Task StartAsync_CannotBeCalledTwice()
    {
        var bridge = new CharacterSkillSessionBridge(
            Guid.NewGuid(), new FakeProvider(), new CharacterSkillStateStore());

        await bridge.StartAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => bridge.StartAsync());
    }

    private static CharacterSkillSnapshot Snapshot(string name, DateTimeOffset capturedAt) =>
        new(name, [new CharacterSkill(1, 1)], capturedAt);

    private sealed class FakeProvider : ICharacterSkillProvider
    {
        public event Action<CharacterSkillSnapshot>? SnapshotChanged;
        public CharacterSkillSnapshot? Current { get; set; }
        public Action? BeforeReturn { get; set; }

        public Task<CharacterSkillSnapshot?> GetCurrentSnapshotAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            BeforeReturn?.Invoke();
            return Task.FromResult(Current);
        }

        public void Raise(CharacterSkillSnapshot snapshot) =>
            SnapshotChanged?.Invoke(snapshot);
    }
}
