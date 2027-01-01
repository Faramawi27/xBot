
using SilkroadBot.Domain.Entities;

namespace SilkroadBot.UnitTests;

public class CharacterTests
{
    [Fact]
    public void Constructor_ShouldCreateCharacter_WhenDataIsValid()
    {
        // Arrange
        var serverId = Guid.NewGuid();

        // Act
        var character = new Character(
            serverId,
            "Faramawi",
            50);

        // Assert
        Assert.NotEqual(Guid.Empty, character.Id);
        Assert.Equal(serverId, character.ServerId);
        Assert.Equal("Faramawi", character.Name);
        Assert.Equal(50, character.Level);
    }

    [Fact]
    public void Constructor_ShouldRejectEmptyName()
    {
        var serverId = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() =>
            new Character(serverId, ""));
    }

    [Fact]
    public void Constructor_ShouldRejectInvalidLevel()
    {
        var serverId = Guid.NewGuid();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Character(serverId, "Faramawi", 0));
    }

    [Fact]
    public void Rename_ShouldUpdateCharacterName()
    {
        var character = new Character(
            Guid.NewGuid(),
            "OldName");

        character.Rename("NewName");

        Assert.Equal("NewName", character.Name);
    }

    [Fact]
    public void UpdateLevel_ShouldUpdateCharacterLevel()
    {
        var character = new Character(
            Guid.NewGuid(),
            "Faramawi",
            10);

        character.UpdateLevel(20);

        Assert.Equal(20, character.Level);
    }
}
