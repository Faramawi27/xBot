
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SilkroadBot.Domain.Entities;
using SilkroadBot.Infrastructure.Data;
using SilkroadBot.Infrastructure.Repositories;

namespace SilkroadBot.UnitTests.Repositories;

public sealed class GameServerRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly SilkroadBotDbContext _context;
    private readonly GameServerRepository _repository;

    public GameServerRepositoryTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<SilkroadBotDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new SilkroadBotDbContext(options);
        _context.Database.EnsureCreated();

        _repository = new GameServerRepository(_context);
    }

    [Fact]
    public async Task AddAsync_ShouldSaveServerToDatabase()
    {
        var server = new GameServer("Test Server", "v1.0", "Global");

        await _repository.AddAsync(server);

        var savedServer = await _repository.GetByIdAsync(server.Id);

        Assert.NotNull(savedServer);
        Assert.Equal(server.Id, savedServer.Id);
        Assert.Equal("Test Server", savedServer.Name);
        Assert.Equal("v1.0", savedServer.Version);
        Assert.Equal("Global", savedServer.Locale);
        Assert.True(savedServer.IsEnabled);
    }

    [Fact]
    public async Task GetAllAsync_ShouldReturnServersOrderedByName()
    {
        var serverB = new GameServer("Server B", "v1", "Global");
        var serverA = new GameServer("Server A", "v1", "Global");

        await _repository.AddAsync(serverB);
        await _repository.AddAsync(serverA);

        var servers = await _repository.GetAllAsync();

        Assert.Equal(2, servers.Count);
        Assert.Equal("Server A", servers[0].Name);
        Assert.Equal("Server B", servers[1].Name);
    }

    [Fact]
    public async Task UpdateAsync_ShouldUpdateServerName()
    {
        var server = new GameServer("Old Name", "v1", "Global");

        await _repository.AddAsync(server);

        server.Rename("New Name");

        await _repository.UpdateAsync(server);

        var updatedServer = await _repository.GetByIdAsync(server.Id);

        Assert.NotNull(updatedServer);
        Assert.Equal("New Name", updatedServer.Name);
    }

    [Fact]
    public async Task DeleteAsync_ShouldRemoveServer()
    {
        var server = new GameServer(
            "Server To Delete",
            "v1",
            "Global");

        await _repository.AddAsync(server);
        await _repository.DeleteAsync(server.Id);

        var deletedServer = await _repository.GetByIdAsync(server.Id);

        Assert.Null(deletedServer);
    }

    [Fact]
    public async Task DeleteAsync_ShouldNotThrowWhenServerDoesNotExist()
    {
        var unknownId = Guid.NewGuid();

        await _repository.DeleteAsync(unknownId);

        var server = await _repository.GetByIdAsync(unknownId);

        Assert.Null(server);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }
}
