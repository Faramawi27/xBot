
using SilkroadBot.Application.Abstractions.Repositories;
using SilkroadBot.Domain.Entities;

namespace SilkroadBot.UnitTests.Fakes;

public sealed class InMemoryProfileRepository : IProfileRepository
{
    private readonly Dictionary<Guid, BotProfile> _profiles = new();

    public Task<BotProfile?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        _profiles.TryGetValue(id, out var profile);
        return Task.FromResult(profile);
    }

    public Task<IReadOnlyList<BotProfile>> GetByCharacterIdAsync(
        Guid characterId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<BotProfile> result = _profiles.Values
            .Where(profile => profile.CharacterId == characterId)
            .ToList();

        return Task.FromResult(result);
    }

    public Task AddAsync(
        BotProfile profile,
        CancellationToken cancellationToken = default)
    {
        _profiles[profile.Id] = profile;
        return Task.CompletedTask;
    }

    public Task UpdateAsync(
        BotProfile profile,
        CancellationToken cancellationToken = default)
    {
        _profiles[profile.Id] = profile;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        _profiles.Remove(id);
        return Task.CompletedTask;
    }

    public Task SetDefaultAsync(
        Guid characterId,
        Guid profileId,
        CancellationToken cancellationToken = default)
    {
        if (!_profiles.TryGetValue(profileId, out var selectedProfile) ||
            selectedProfile.CharacterId != characterId)
        {
            throw new InvalidOperationException(
                "Profile does not belong to this character.");
        }

        foreach (var profile in _profiles.Values
                     .Where(p => p.CharacterId == characterId))
        {
            profile.SetAsDefault(profile.Id == profileId);
        }

        return Task.CompletedTask;
    }
}
