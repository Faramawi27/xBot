using SilkroadBot.Application.Abstractions.Repositories;
using SilkroadBot.Domain.Entities;

namespace SilkroadBot.Application.Services;

public sealed class ProfileService
{
    private readonly IProfileRepository _profileRepository;
    private readonly ICharacterRepository _characterRepository;

    public ProfileService(
        IProfileRepository profileRepository,
        ICharacterRepository characterRepository)
    {
        _profileRepository = profileRepository;
        _characterRepository = characterRepository;
    }

    public async Task<IReadOnlyList<BotProfile>> GetProfilesAsync(
        Guid characterId,
        CancellationToken cancellationToken = default)
    {
        var character = await _characterRepository.GetByIdAsync(
            characterId, cancellationToken);

        if (character is null)
            throw new InvalidOperationException("Character was not found.");

        return await _profileRepository.GetByCharacterIdAsync(
            characterId, cancellationToken);
    }

    public async Task<BotProfile> CreateProfileAsync(
        Guid characterId,
        string name,
        CancellationToken cancellationToken = default)
    {
        var character = await _characterRepository.GetByIdAsync(
            characterId, cancellationToken);

        if (character is null)
            throw new InvalidOperationException("Character was not found.");

        var profile = new BotProfile(characterId, name);

        await _profileRepository.AddAsync(profile, cancellationToken);

        return profile;
    }

    public async Task SetDefaultProfileAsync(
        Guid characterId,
        Guid profileId,
        CancellationToken cancellationToken = default)
    {
        var character = await _characterRepository.GetByIdAsync(
            characterId, cancellationToken);

        if (character is null)
            throw new InvalidOperationException("Character was not found.");

        var profile = await _profileRepository.GetByIdAsync(
            profileId, cancellationToken);

        if (profile is null || profile.CharacterId != characterId)
            throw new InvalidOperationException(
                "Profile does not belong to this character.");

        await _profileRepository.SetDefaultAsync(
            characterId, profileId, cancellationToken);
    }
}