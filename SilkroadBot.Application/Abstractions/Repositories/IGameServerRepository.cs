using SilkroadBot.Domain.Entities;

namespace SilkroadBot.Application.Abstractions.Repositories;

public interface IGameServerRepository
{
    Task<GameServer?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GameServer>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task AddAsync(
        GameServer server,
        CancellationToken cancellationToken = default);

    Task UpdateAsync(
        GameServer server,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}