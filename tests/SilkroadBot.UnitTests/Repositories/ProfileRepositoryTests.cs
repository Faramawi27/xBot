
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SilkroadBot.Domain.Entities;
using SilkroadBot.Infrastructure.Data;
using SilkroadBot.Infrastructure.Repositories;

namespace SilkroadBot.UnitTests.Repositories;

public sealed class ProfileRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly SilkroadBotDbContext _context;
    private readonly ProfileRepository _repository;

    public ProfileRepositoryTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<SilkroadBotDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new SilkroadBotDbContext(options);
        _context.Database.EnsureCreated();

        _repository = new ProfileRepository(_context);
    }

    private async Task<Character> CreateCharacterAsync()
    {
        var server = new GameServer(
            "Test Server",
            "v1.0",
            "Global");

        await _context.GameServers.AddAsync(server);
        await _context.SaveChangesAsync();

        var character = new Character(
            server.Id,
            "TestCharacter");

        await _context.Characters.AddAsync(character);
        await _context.SaveChangesAsync();

        return character;
    }

    [Fact]
    public async Task AddAsync_ShouldSaveProfileToDatabase()
    {
        // Arrange
        var character = await CreateCharacterAsync();

        var profile = new BotProfile(
            character.Id,
            "Default Settings");

        // Act
        await _repository.AddAsync(profile);

        // Assert
        var savedProfile =
            await _repository.GetByIdAsync(profile.Id);

        Assert.NotNull(savedProfile);
        Assert.Equal(profile.Id, savedProfile.Id);
        Assert.Equal(character.Id, savedProfile.CharacterId);
        Assert.Equal("Default Settings", savedProfile.Name);
        Assert.False(savedProfile.IsDefault);
    }

    [Fact]
    public async Task GetByCharacterIdAsync_ShouldReturnProfilesOrderedByDefaultAndName()
    {
        // Arrange
        var character = await CreateCharacterAsync();

        var profileB = new BotProfile(character.Id, "Profile B");
        var profileA = new BotProfile(character.Id, "Profile A");
        var defaultProfile = new BotProfile(character.Id, "Default Profile");

        await _repository.AddAsync(profileB);
        await _repository.AddAsync(profileA);
        await _repository.AddAsync(defaultProfile);

        await _repository.SetDefaultAsync(
            character.Id,
            defaultProfile.Id);

        // Act
        var profiles = await _repository.GetByCharacterIdAsync(
            character.Id);

        // Assert
        Assert.Equal(3, profiles.Count);
        Assert.Equal("Default Profile", profiles[0].Name);
        Assert.True(profiles[0].IsDefault);

        Assert.Equal("Profile A", profiles[1].Name);
        Assert.Equal("Profile B", profiles[2].Name);
    }

    [Fact]
    public async Task UpdateAsync_ShouldUpdateProfileName()
    {
        // Arrange
        var character = await CreateCharacterAsync();

        var profile = new BotProfile(
            character.Id,
            "Old Name");

        await _repository.AddAsync(profile);

        // Act
        profile.Rename("New Name");

        await _repository.UpdateAsync(profile);

        // Assert
        var updatedProfile =
            await _repository.GetByIdAsync(profile.Id);

        Assert.NotNull(updatedProfile);
        Assert.Equal("New Name", updatedProfile.Name);
    }

    [Fact]
    public async Task SetDefaultAsync_ShouldSetSelectedProfileAsDefault()
    {
        // Arrange
        var character = await CreateCharacterAsync();

        var profile = new BotProfile(character.Id, "My Profile");

        await _repository.AddAsync(profile);

        // Act
        await _repository.SetDefaultAsync(
            character.Id,
            profile.Id);

        // Assert
        var updatedProfile =
            await _repository.GetByIdAsync(profile.Id);

        Assert.NotNull(updatedProfile);
        Assert.True(updatedProfile.IsDefault);
    }

    [Fact]
    public async Task SetDefaultAsync_ShouldSwitchDefaultProfile()
    {
        // Arrange
        var character = await CreateCharacterAsync();

        var firstProfile = new BotProfile(
            character.Id,
            "First Profile");

        var secondProfile = new BotProfile(
            character.Id,
            "Second Profile");

        await _repository.AddAsync(firstProfile);
        await _repository.AddAsync(secondProfile);

        await _repository.SetDefaultAsync(
            character.Id,
            firstProfile.Id);

        // Act
        await _repository.SetDefaultAsync(
            character.Id,
            secondProfile.Id);

        // Assert
        var profiles = await _repository.GetByCharacterIdAsync(
            character.Id);

        Assert.Equal(2, profiles.Count);

        Assert.False(
            profiles.Single(p => p.Id == firstProfile.Id).IsDefault);

        Assert.True(
            profiles.Single(p => p.Id == secondProfile.Id).IsDefault);

        Assert.Single(profiles.Where(p => p.IsDefault));
    }

    [Fact]
    public async Task SetDefaultAsync_ShouldRejectProfileFromAnotherCharacter()
    {
        // Arrange
        var firstCharacter = await CreateCharacterAsync();
        var secondCharacter = await CreateCharacterAsync();

        var profile = new BotProfile(
            secondCharacter.Id,
            "Other Character Profile");

        await _repository.AddAsync(profile);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _repository.SetDefaultAsync(
                firstCharacter.Id,
                profile.Id));
    }

    [Fact]
    public async Task DeleteAsync_ShouldRemoveProfile()
    {
        // Arrange
        var character = await CreateCharacterAsync();

        var profile = new BotProfile(
            character.Id,
            "Profile To Delete");

        await _repository.AddAsync(profile);

        // Act
        await _repository.DeleteAsync(profile.Id);

        // Assert
        var deletedProfile =
            await _repository.GetByIdAsync(profile.Id);

        Assert.Null(deletedProfile);
    }

    [Fact]
    public async Task DeleteAsync_ShouldNotThrowWhenProfileDoesNotExist()
    {
        // Arrange
        var unknownId = Guid.NewGuid();

        // Act
        await _repository.DeleteAsync(unknownId);

        // Assert
        var profile =
            await _repository.GetByIdAsync(unknownId);

        Assert.Null(profile);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }
}
