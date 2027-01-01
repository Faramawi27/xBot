
using SilkroadBot.Domain.Entities;

namespace SilkroadBot.Application.Abstractions.Repositories;

public interface ICharacterRepository
{
    Task<Character?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Character>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task AddAsync(
        Character character,
        CancellationToken cancellationToken = default);

    Task UpdateAsync(
        Character character,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
