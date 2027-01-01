
using SilkroadBot.Domain.Entities;

namespace SilkroadBot.Application.Abstractions.Repositories;

public interface IProfileRepository
{
    Task<BotProfile?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BotProfile>> GetByCharacterIdAsync(
        Guid characterId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        BotProfile profile,
        CancellationToken cancellationToken = default);

    Task UpdateAsync(
        BotProfile profile,
        CancellationToken cancellationToken = default);

Task SetDefaultAsync(
    Guid characterId,
    Guid profileId,
    CancellationToken cancellationToken = default);
    
    Task DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
