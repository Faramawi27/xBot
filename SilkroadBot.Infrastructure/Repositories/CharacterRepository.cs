
using Microsoft.EntityFrameworkCore;
using SilkroadBot.Domain.Entities;
using SilkroadBot.Application.Abstractions.Repositories;
using SilkroadBot.Infrastructure.Data;

namespace SilkroadBot.Infrastructure.Repositories;

public sealed class CharacterRepository : ICharacterRepository
{
    private readonly SilkroadBotDbContext _context;

    public CharacterRepository(SilkroadBotDbContext context)
    {
        _context = context;
    }

    public async Task<Character?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await _context.Characters
            .FirstOrDefaultAsync(
                character => character.Id == id,
                cancellationToken);
    }

    public async Task<IReadOnlyList<Character>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.Characters
            .OrderBy(character => character.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(
        Character character,
        CancellationToken cancellationToken = default)
    {
        await _context.Characters.AddAsync(character, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(
        Character character,
        CancellationToken cancellationToken = default)
    {
        _context.Characters.Update(character);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var character = await GetByIdAsync(id, cancellationToken);

        if (character is null)
            return;

        _context.Characters.Remove(character);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
