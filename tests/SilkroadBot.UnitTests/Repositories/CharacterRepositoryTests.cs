
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SilkroadBot.Domain.Entities;
using SilkroadBot.Infrastructure.Data;
using SilkroadBot.Infrastructure.Repositories;

namespace SilkroadBot.UnitTests.Repositories;

public sealed class CharacterRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly SilkroadBotDbContext _context;
    private readonly CharacterRepository _repository;

    public CharacterRepositoryTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<SilkroadBotDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new SilkroadBotDbContext(options);
        _context.Database.EnsureCreated();

        _repository = new CharacterRepository(_context);
    }

    private async Task<GameServer> CreateServerAsync()
    {
        var server = new GameServer(
            "Test Server",
            "v1.0",
            "Global");

        await _context.GameServers.AddAsync(server);
        await _context.SaveChangesAsync();

        return server;
    }

    [Fact]
    public async Task AddAsync_ShouldSaveCharacterToDatabase()
    {
        var server = await CreateServerAsync();

        var character = new Character(server.Id, "TestCharacter", 50);

        await _repository.AddAsync(character);

        var savedCharacter = await _repository.GetByIdAsync(character.Id);

        Assert.NotNull(savedCharacter);
        Assert.Equal(character.Id, savedCharacter.Id);
        Assert.Equal(server.Id, savedCharacter.ServerId);
        Assert.Equal("TestCharacter", savedCharacter.Name);
        Assert.Equal(50, savedCharacter.Level);
    }

    [Fact]
    public async Task GetAllAsync_ShouldReturnCharactersOrderedByName()
    {
        var server = await CreateServerAsync();

        var characterB = new Character(server.Id, "Character B", 20);
        var characterA = new Character(server.Id, "Character A", 30);

        await _repository.AddAsync(characterB);
        await _repository.AddAsync(characterA);

        var characters = await _repository.GetAllAsync();

        Assert.Equal(2, characters.Count);
        Assert.Equal("Character A", characters[0].Name);
        Assert.Equal("Character B", characters[1].Name);
    }

    [Fact]
    public async Task UpdateAsync_ShouldUpdateCharacterData()
    {
        var server = await CreateServerAsync();

        var character = new Character(server.Id, "OldName", 10);

        await _repository.AddAsync(character);

        character.Rename("NewName");
        character.UpdateLevel(25);

        await _repository.UpdateAsync(character);

        var updatedCharacter = await _repository.GetByIdAsync(character.Id);

        Assert.NotNull(updatedCharacter);
        Assert.Equal("NewName", updatedCharacter.Name);
        Assert.Equal(25, updatedCharacter.Level);
    }

    [Fact]
    public async Task DeleteAsync_ShouldRemoveCharacter()
    {
        var server = await CreateServerAsync();

        var character = new Character(server.Id, "CharacterToDelete");

        await _repository.AddAsync(character);
        await _repository.DeleteAsync(character.Id);

        var deletedCharacter = await _repository.GetByIdAsync(character.Id);

        Assert.Null(deletedCharacter);
    }

    [Fact]
    public async Task DeleteAsync_ShouldNotThrowWhenCharacterDoesNotExist()
    {
        var unknownId = Guid.NewGuid();

        await _repository.DeleteAsync(unknownId);

        var character = await _repository.GetByIdAsync(unknownId);

        Assert.Null(character);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }
}
