
using SilkroadBot.Application.Abstractions.Repositories;
using SilkroadBot.Domain.Entities;

namespace SilkroadBot.UnitTests.Fakes;

public sealed class InMemoryCharacterRepository : ICharacterRepository
{
    private readonly Dictionary<Guid, Character> _characters = new();

    public Task<Character?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        _characters.TryGetValue(id, out var character);
        return Task.FromResult(character);
    }

    public Task<IReadOnlyList<Character>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Character> result = _characters.Values.ToList();
        return Task.FromResult(result);
    }

    public Task AddAsync(
        Character character,
        CancellationToken cancellationToken = default)
    {
        _characters[character.Id] = character;
        return Task.CompletedTask;
    }

    public Task UpdateAsync(
        Character character,
        CancellationToken cancellationToken = default)
    {
        _characters[character.Id] = character;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        _characters.Remove(id);
        return Task.CompletedTask;
    }
}
