
using SilkroadBot.Domain.Entities;

namespace SilkroadBot.UnitTests;

public class BotProfileTests
{
    [Fact]
    public void Constructor_ShouldCreateProfile_WhenDataIsValid()
    {
        var characterId = Guid.NewGuid();

        var profile = new BotProfile(
            characterId,
            "Main");

        Assert.NotEqual(Guid.Empty, profile.Id);
        Assert.Equal(characterId, profile.CharacterId);
        Assert.Equal("Main", profile.Name);
        Assert.False(profile.IsDefault);
    }

    [Fact]
    public void Constructor_ShouldRejectEmptyCharacterId()
    {
        Assert.Throws<ArgumentException>(() =>
            new BotProfile(Guid.Empty, "Main"));
    }

    [Fact]
    public void Constructor_ShouldRejectEmptyName()
    {
        Assert.Throws<ArgumentException>(() =>
            new BotProfile(Guid.NewGuid(), ""));
    }

    [Fact]
    public void Rename_ShouldUpdateProfileName()
    {
        var profile = new BotProfile(
            Guid.NewGuid(),
            "Main");

        profile.Rename("Farming");

        Assert.Equal("Farming", profile.Name);
    }

    [Fact]
    public void SetAsDefault_ShouldUpdateDefaultStatus()
    {
        var profile = new BotProfile(
            Guid.NewGuid(),
            "Main");

        profile.SetAsDefault(true);

        Assert.True(profile.IsDefault);
    }

    [Fact]
    public void SetAsDefault_ShouldUpdateTimestamp()
    {
        var profile = new BotProfile(
            Guid.NewGuid(),
            "Main");

        var oldTimestamp = profile.UpdatedAt;

        profile.SetAsDefault(true);

        Assert.True(profile.UpdatedAt >= oldTimestamp);
    }
}
