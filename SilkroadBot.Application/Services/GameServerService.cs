
using SilkroadBot.Application.Abstractions.Repositories;
using SilkroadBot.Domain.Entities;

namespace SilkroadBot.Application.Services;

public sealed class GameServerService
{
    private readonly IGameServerRepository _gameServerRepository;

    public GameServerService(
        IGameServerRepository gameServerRepository)
    {
        _gameServerRepository = gameServerRepository;
    }

    public async Task<IReadOnlyList<GameServer>> GetServersAsync(
        CancellationToken cancellationToken = default)
    {
        return await _gameServerRepository.GetAllAsync(
            cancellationToken);
    }

    public async Task<GameServer?> GetServerByIdAsync(
        Guid serverId,
        CancellationToken cancellationToken = default)
    {
        return await _gameServerRepository.GetByIdAsync(
            serverId,
            cancellationToken);
    }

    public async Task<GameServer> CreateServerAsync(
        string name,
        string version,
        string locale,
        CancellationToken cancellationToken = default)
    {
        var server = new GameServer(name, version, locale);

        await _gameServerRepository.AddAsync(
            server,
            cancellationToken);

        return server;
    }

    public async Task RenameServerAsync(
        Guid serverId,
        string newName,
        CancellationToken cancellationToken = default)
    {
        var server = await GetRequiredServerAsync(
            serverId, cancellationToken);

        server.Rename(newName);

        await _gameServerRepository.UpdateAsync(
            server, cancellationToken);
    }

    public async Task EnableServerAsync(
        Guid serverId,
        CancellationToken cancellationToken = default)
    {
        var server = await GetRequiredServerAsync(
            serverId, cancellationToken);

        server.Enable();

        await _gameServerRepository.UpdateAsync(
            server, cancellationToken);
    }

    public async Task DisableServerAsync(
        Guid serverId,
        CancellationToken cancellationToken = default)
    {
        var server = await GetRequiredServerAsync(
            serverId, cancellationToken);

        server.Disable();

        await _gameServerRepository.UpdateAsync(
            server, cancellationToken);
    }

    public async Task DeleteServerAsync(
        Guid serverId,
        CancellationToken cancellationToken = default)
    {
        var server = await GetRequiredServerAsync(
            serverId, cancellationToken);

        await _gameServerRepository.DeleteAsync(
            server.Id, cancellationToken);
    }

    private async Task<GameServer> GetRequiredServerAsync(
        Guid serverId,
        CancellationToken cancellationToken)
    {
        var server = await _gameServerRepository.GetByIdAsync(
            serverId, cancellationToken);

        if (server is null)
        {
            throw new InvalidOperationException(
                "Game server was not found.");
        }

        return server;
    }
}
