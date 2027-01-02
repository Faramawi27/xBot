using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class CharacterSkillStateStoreTests
{
    [Fact]
    public void Publish_StoresAndNotifiesWithinTheSelectedSession()
    {
        var store = new CharacterSkillStateStore();
        var sessionId = Guid.NewGuid();
        CharacterSkillSnapshot? notified = null;
        Guid notifiedSession = Guid.Empty;
        store.SnapshotChanged += (id, snapshot) =>
        {
            notifiedSession = id;
            notified = snapshot;
        };
        var snapshot = new CharacterSkillSnapshot(
            "TestChar",
            [new CharacterSkill(7, 2, "Fire Bolt")],
            DateTimeOffset.UnixEpoch);

        store.Publish(sessionId, snapshot);

        Assert.Same(snapshot, store.GetCurrent(sessionId));
        Assert.Same(snapshot, notified);
        Assert.Equal(sessionId, notifiedSession);
    }

    [Fact]
    public void Sessions_KeepIndependentSnapshots()
    {
        var store = new CharacterSkillStateStore();
        var firstSession = Guid.NewGuid();
        var secondSession = Guid.NewGuid();
        var first = new CharacterSkillSnapshot(
            "FirstChar", [new CharacterSkill(1, 1)], DateTimeOffset.UnixEpoch);
        var second = new CharacterSkillSnapshot(
            "SecondChar", [new CharacterSkill(2, 2)], DateTimeOffset.UnixEpoch);

        store.Publish(firstSession, first);
        store.Publish(secondSession, second);

        Assert.Same(first, store.GetCurrent(firstSession));
        Assert.Same(second, store.GetCurrent(secondSession));
    }

    [Fact]
    public void Clear_RemovesOnlyTheSelectedSessionAndNotifies()
    {
        var store = new CharacterSkillStateStore();
        var firstSession = Guid.NewGuid();
        var secondSession = Guid.NewGuid();
        store.Publish(firstSession, new CharacterSkillSnapshot(
            "FirstChar", [new CharacterSkill(1, 1)], DateTimeOffset.UnixEpoch));
        store.Publish(secondSession, new CharacterSkillSnapshot(
            "SecondChar", [new CharacterSkill(2, 2)], DateTimeOffset.UnixEpoch));
        var notificationCount = 0;
        Guid notifiedSession = Guid.Empty;
        CharacterSkillSnapshot? notified = new CharacterSkillSnapshot(
            "OtherChar", [], DateTimeOffset.UnixEpoch);
        store.SnapshotChanged += (id, snapshot) =>
        {
            notificationCount++;
            notifiedSession = id;
            notified = snapshot;
        };

        store.Clear(firstSession);

        Assert.Null(store.GetCurrent(firstSession));
        Assert.NotNull(store.GetCurrent(secondSession));
        Assert.Null(notified);
        Assert.Equal(firstSession, notifiedSession);
        Assert.Equal(1, notificationCount);
    }

    [Fact]
    public void Clear_WhenSessionIsAlreadyEmpty_DoesNotSendDuplicateNotification()
    {
        var store = new CharacterSkillStateStore();
        var notificationCount = 0;
        store.SnapshotChanged += (_, _) => notificationCount++;

        store.Clear(Guid.NewGuid());

        Assert.Equal(0, notificationCount);
    }

    [Fact]
    public void Publish_RejectsNullSnapshot()
    {
        var store = new CharacterSkillStateStore();

        Assert.Throws<ArgumentNullException>(() =>
            store.Publish(Guid.NewGuid(), null!));
    }

    [Fact]
    public void Store_RejectsEmptySessionId()
    {
        var store = new CharacterSkillStateStore();
        var snapshot = new CharacterSkillSnapshot(
            "TestChar", [], DateTimeOffset.UnixEpoch);

        Assert.Throws<ArgumentException>(() => store.GetCurrent(Guid.Empty));
        Assert.Throws<ArgumentException>(() => store.Publish(Guid.Empty, snapshot));
        Assert.Throws<ArgumentException>(() => store.Clear(Guid.Empty));
    }
}
