using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class CharacterSkillSessionManagerTests
{
    [Fact]
    public async Task StartAsync_RegistersProviderAndPublishesSnapshots()
    {
        var store = new CharacterSkillStateStore();
        using var manager = new CharacterSkillSessionManager(store);
        var provider = new FakeProvider();
        var sessionId = Guid.NewGuid();
        provider.Current = Snapshot("Initial");

        await manager.StartAsync(sessionId, provider);

        Assert.Contains(sessionId, manager.ActiveSessionIds);
        Assert.Equal("Initial", store.GetCurrent(sessionId)?.CharacterName);

        provider.Raise(Snapshot("Updated"));
        Assert.Equal("Updated", store.GetCurrent(sessionId)?.CharacterName);
    }

    [Fact]
    public async Task StartAsync_RejectsDuplicateSession()
    {
        using var manager = new CharacterSkillSessionManager(new CharacterSkillStateStore());
        var sessionId = Guid.NewGuid();
        await manager.StartAsync(sessionId, new FakeProvider());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => manager.StartAsync(sessionId, new FakeProvider()));
    }

    [Fact]
    public async Task StartAsync_RemovesRegistrationWhenProviderFails()
    {
        using var manager = new CharacterSkillSessionManager(new CharacterSkillStateStore());
        var sessionId = Guid.NewGuid();
        var provider = new FakeProvider { Failure = new IOException("provider unavailable") };

        await Assert.ThrowsAsync<IOException>(() => manager.StartAsync(sessionId, provider));

        Assert.DoesNotContain(sessionId, manager.ActiveSessionIds);
        provider.Raise(Snapshot("Ignored"));
    }

    [Fact]
    public async Task Stop_UnsubscribesAndClearsOnlyRequestedSession()
    {
        var store = new CharacterSkillStateStore();
        using var manager = new CharacterSkillSessionManager(store);
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var first = new FakeProvider();
        var second = new FakeProvider();

        await manager.StartAsync(firstId, first);
        await manager.StartAsync(secondId, second);
        first.Raise(Snapshot("First"));
        second.Raise(Snapshot("Second"));

        Assert.True(manager.Stop(firstId));
        first.Raise(Snapshot("Late"));

        Assert.Null(store.GetCurrent(firstId));
        Assert.Equal("Second", store.GetCurrent(secondId)?.CharacterName);
        Assert.False(manager.Stop(firstId));
    }

    [Fact]
    public async Task Dispose_StopsAllSessionsAndRejectsNewOnes()
    {
        var store = new CharacterSkillStateStore();
        var manager = new CharacterSkillSessionManager(store);
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        await manager.StartAsync(firstId, new FakeProvider());
        await manager.StartAsync(secondId, new FakeProvider());

        manager.Dispose();
        manager.Dispose();

        Assert.Empty(manager.ActiveSessionIds);
        Assert.Null(store.GetCurrent(firstId));
        Assert.Null(store.GetCurrent(secondId));
        await Assert.ThrowsAsync<ObjectDisposedException>(
            () => manager.StartAsync(Guid.NewGuid(), new FakeProvider()));
    }

    private static CharacterSkillSnapshot Snapshot(string name) =>
        new(name, [new CharacterSkill(1, 1)], DateTimeOffset.UtcNow);

    private sealed class FakeProvider : ICharacterSkillProvider
    {
        public event Action<CharacterSkillSnapshot>? SnapshotChanged;
        public CharacterSkillSnapshot? Current { get; set; }
        public Exception? Failure { get; set; }

        public Task<CharacterSkillSnapshot?> GetCurrentSnapshotAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Failure is not null)
                throw Failure;
            return Task.FromResult(Current);
        }

        public void Raise(CharacterSkillSnapshot snapshot) =>
            SnapshotChanged?.Invoke(snapshot);
    }
}
