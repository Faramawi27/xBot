using SilkroadBot.Application.Connections;
using SilkroadBot.Application.Plugins.Events;
using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class PluginEventContractTests
{
    [Fact]
    public void CharacterSessionEvent_UsesStableNameAndCurrentContractVersion()
    {
        var sessionId = Guid.NewGuid();
        var snapshot = new CharacterSessionSnapshot(
            ClientLoginState.LoggedIn, "TestChar", "TestServer", DateTimeOffset.UtcNow);

        var pluginEvent = new CharacterSessionChangedEvent(sessionId, snapshot);

        Assert.Equal(PluginEventContract.CharacterSessionChanged, pluginEvent.EventName);
        Assert.Equal(PluginEventContract.CurrentVersion, pluginEvent.ContractVersion);
        Assert.Equal(sessionId, pluginEvent.SessionId);
        Assert.Equal(snapshot, pluginEvent.Snapshot);
        Assert.Equal(snapshot.CapturedAt, pluginEvent.OccurredAt);
        Assert.NotEqual(Guid.Empty, pluginEvent.EventId);
    }

    [Fact]
    public void CharacterSkillsEvent_UsesStableNameAndCarriesObservedSnapshot()
    {
        var sessionId = Guid.NewGuid();
        var snapshot = new CharacterSkillSnapshot(
            "TestChar",
            [new CharacterSkill(101, 3), new CharacterSkill(102, 1)],
            DateTimeOffset.UtcNow);

        var pluginEvent = new CharacterSkillsChangedEvent(sessionId, snapshot);

        Assert.Equal(PluginEventContract.CharacterSkillsChanged, pluginEvent.EventName);
        Assert.Equal(PluginEventContract.CurrentVersion, pluginEvent.ContractVersion);
        Assert.Equal(sessionId, pluginEvent.SessionId);
        Assert.Equal(snapshot, pluginEvent.Snapshot);
        Assert.Equal(2, pluginEvent.Snapshot.Skills.Count);
    }

    [Fact]
    public void EventContracts_RejectEmptySessionIds()
    {
        var snapshot = new CharacterSessionSnapshot(
            ClientLoginState.NotLoggedIn, null, null, DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentException>(() =>
            new CharacterSessionChangedEvent(Guid.Empty, snapshot));
    }

    [Fact]
    public void EventContracts_RejectNullSnapshots()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new CharacterSessionChangedEvent(Guid.NewGuid(), null!));
        Assert.Throws<ArgumentNullException>(() =>
            new CharacterSkillsChangedEvent(Guid.NewGuid(), null!));
    }

    [Fact]
    public void ContractVersionCheck_OnlyAcceptsCurrentVersion()
    {
        Assert.True(PluginEventContract.IsSupportedVersion(1));
        Assert.False(PluginEventContract.IsSupportedVersion(0));
        Assert.False(PluginEventContract.IsSupportedVersion(2));
    }
}
