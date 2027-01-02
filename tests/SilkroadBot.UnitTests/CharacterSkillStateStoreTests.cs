using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class CharacterSkillStateStoreTests
{
    [Fact]
    public void Publish_StoresAndNotifiesWithSameSnapshot()
    {
        var store = new CharacterSkillStateStore();
        CharacterSkillSnapshot? notified = null;
        store.SnapshotChanged += snapshot => notified = snapshot;
        var snapshot = new CharacterSkillSnapshot(
            "TestChar",
            [new CharacterSkill(7, 2, "Fire Bolt")],
            DateTimeOffset.UnixEpoch);

        store.Publish(snapshot);

        Assert.Same(snapshot, store.Current);
        Assert.Same(snapshot, notified);
    }

    [Fact]
    public void Clear_RemovesSnapshotAndNotifiesConsumers()
    {
        var store = new CharacterSkillStateStore();
        store.Publish(new CharacterSkillSnapshot(
            "TestChar", [new CharacterSkill(7, 2)], DateTimeOffset.UnixEpoch));
        var notificationCount = 0;
        CharacterSkillSnapshot? notified = new CharacterSkillSnapshot(
            "OtherChar", [], DateTimeOffset.UnixEpoch);
        store.SnapshotChanged += snapshot =>
        {
            notificationCount++;
            notified = snapshot;
        };

        store.Clear();

        Assert.Null(store.Current);
        Assert.Null(notified);
        Assert.Equal(1, notificationCount);
    }

    [Fact]
    public void Clear_WhenAlreadyEmpty_DoesNotSendDuplicateNotification()
    {
        var store = new CharacterSkillStateStore();
        var notificationCount = 0;
        store.SnapshotChanged += _ => notificationCount++;

        store.Clear();

        Assert.Equal(0, notificationCount);
    }

    [Fact]
    public void Publish_RejectsNullSnapshot()
    {
        var store = new CharacterSkillStateStore();

        Assert.Throws<ArgumentNullException>(() => store.Publish(null!));
    }
}
