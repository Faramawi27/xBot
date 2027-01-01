
using Microsoft.EntityFrameworkCore;
using SilkroadBot.Domain.Entities;
using SilkroadBot.Application.Abstractions.Repositories;
using SilkroadBot.Infrastructure.Data;

namespace SilkroadBot.Infrastructure.Repositories;

public sealed class GameServerRepository : IGameServerRepository
{
    private readonly SilkroadBotDbContext _context;

    public GameServerRepository(SilkroadBotDbContext context)
    {
        _context = context;
    }

    public async Task<GameServer?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await _context.GameServers
            .FirstOrDefaultAsync(
                server => server.Id == id,
                cancellationToken);
    }

    public async Task<IReadOnlyList<GameServer>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.GameServers
            .OrderBy(server => server.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(
        GameServer server,
        CancellationToken cancellationToken = default)
    {
        await _context.GameServers.AddAsync(server, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(
        GameServer server,
        CancellationToken cancellationToken = default)
    {
        _context.GameServers.Update(server);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var server = await GetByIdAsync(id, cancellationToken);

        if (server is null)
            return;

        _context.GameServers.Remove(server);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
