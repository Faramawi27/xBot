using Microsoft.EntityFrameworkCore;
using SilkroadBot.Domain.Entities;
using SilkroadBot.Application.Abstractions.Repositories;
using SilkroadBot.Infrastructure.Data;

namespace SilkroadBot.Infrastructure.Repositories;

public sealed class ProfileRepository : IProfileRepository
{
    private readonly SilkroadBotDbContext _context;

    public ProfileRepository(SilkroadBotDbContext context)
    {
        _context = context;
    }

    public async Task<BotProfile?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await _context.BotProfiles
            .FirstOrDefaultAsync(
                profile => profile.Id == id,
                cancellationToken);
    }

    public async Task<IReadOnlyList<BotProfile>> GetByCharacterIdAsync(
        Guid characterId,
        CancellationToken cancellationToken = default)
    {
        return await _context.BotProfiles
            .Where(profile => profile.CharacterId == characterId)
            .OrderByDescending(profile => profile.IsDefault)
            .ThenBy(profile => profile.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(
        BotProfile profile,
        CancellationToken cancellationToken = default)
    {
        await _context.BotProfiles.AddAsync(profile, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(
        BotProfile profile,
        CancellationToken cancellationToken = default)
    {
        _context.BotProfiles.Update(profile);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task SetDefaultAsync(
        Guid characterId,
        Guid profileId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        var profiles = await _context.BotProfiles
            .Where(profile => profile.CharacterId == characterId)
            .ToListAsync(cancellationToken);

        var selectedProfile = profiles
            .FirstOrDefault(profile => profile.Id == profileId);

        if (selectedProfile is null)
        {
            throw new InvalidOperationException(
                "The selected profile does not belong to this character.");
        }

        // Clear the existing default first. This avoids a transient violation
        // of the filtered unique index when SQLite updates multiple rows.
        foreach (var profile in profiles)
        {
            profile.SetAsDefault(false);
        }

        await _context.SaveChangesAsync(cancellationToken);

        selectedProfile.SetAsDefault(true);
        await _context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var profile = await GetByIdAsync(id, cancellationToken);

        if (profile is null)
            return;

        _context.BotProfiles.Remove(profile);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
