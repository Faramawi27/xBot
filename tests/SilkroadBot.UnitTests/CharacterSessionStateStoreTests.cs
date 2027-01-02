using SilkroadBot.Application.Connections;

namespace SilkroadBot.UnitTests;

public sealed class CharacterSessionStateStoreTests
{
    [Fact]
    public void GetCurrent_WhenNoProviderHasPublished_ReturnsUnknown()
    {
        var store = new CharacterSessionStateStore();

        var snapshot = store.GetCurrent(Guid.NewGuid());

        Assert.Equal(ClientLoginState.Unknown, snapshot.LoginState);
        Assert.Null(snapshot.CharacterName);
        Assert.Equal(DateTimeOffset.MinValue, snapshot.CapturedAt);
    }

    [Fact]
    public void Publish_StoresAndNotifiesPerProcessSession()
    {
        var store = new CharacterSessionStateStore();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var first = new CharacterSessionSnapshot(
            ClientLoginState.LoggedIn, "CharacterA", "DuckRoad", DateTimeOffset.UnixEpoch);
        var second = new CharacterSessionSnapshot(
            ClientLoginState.NotLoggedIn, null, "DuckRoad", DateTimeOffset.UnixEpoch);
        var notifications = new List<Guid>();
        store.SnapshotChanged += (id, _) => notifications.Add(id);

        Assert.True(store.Publish(firstId, first));
        Assert.True(store.Publish(secondId, second));

        Assert.Same(first, store.GetCurrent(firstId));
        Assert.Same(second, store.GetCurrent(secondId));
        Assert.Equal([firstId, secondId], notifications);
    }

    [Fact]
    public void Publish_RejectsOlderSnapshot()
    {
        var store = new CharacterSessionStateStore();
        var sessionId = Guid.NewGuid();
        var newer = new CharacterSessionSnapshot(
            ClientLoginState.LoggedIn, "Newest", "DuckRoad", DateTimeOffset.UnixEpoch.AddSeconds(2));
        var older = new CharacterSessionSnapshot(
            ClientLoginState.LoggedIn, "Older", "DuckRoad", DateTimeOffset.UnixEpoch);
        store.Publish(sessionId, newer);

        Assert.False(store.Publish(sessionId, older));
        Assert.Same(newer, store.GetCurrent(sessionId));
    }

    [Fact]
    public void Clear_RemovesOnlyRequestedSession()
    {
        var store = new CharacterSessionStateStore();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        store.Publish(firstId, new CharacterSessionSnapshot(
            ClientLoginState.LoggedIn, "A", null, DateTimeOffset.UnixEpoch));
        store.Publish(secondId, new CharacterSessionSnapshot(
            ClientLoginState.LoggedIn, "B", null, DateTimeOffset.UnixEpoch));
        CharacterSessionSnapshot? changed = new CharacterSessionSnapshot(
            ClientLoginState.Unknown, null, null, DateTimeOffset.MinValue);
        store.SnapshotChanged += (id, snapshot) =>
        {
            if (id == firstId)
                changed = snapshot;
        };

        store.Clear(firstId);

        Assert.Null(changed);
        Assert.False(store.TryGetCurrent(firstId, out _));
        Assert.Equal("B", store.GetCurrent(secondId).CharacterName);
    }

    [Fact]
    public void Snapshot_RequiresCharacterNameOnlyWhenLoggedIn()
    {
        Assert.Throws<ArgumentException>(() => new CharacterSessionSnapshot(
            ClientLoginState.LoggedIn, null, null, DateTimeOffset.UtcNow));
        Assert.Throws<ArgumentException>(() => new CharacterSessionSnapshot(
            ClientLoginState.NotLoggedIn, "Unexpected", null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Store_RejectsEmptySessionId()
    {
        var store = new CharacterSessionStateStore();

        Assert.Throws<ArgumentException>(() => store.GetCurrent(Guid.Empty));
        Assert.Throws<ArgumentException>(() => store.TryGetCurrent(Guid.Empty, out _));
        Assert.Throws<ArgumentException>(() => store.Clear(Guid.Empty));
    }
}
