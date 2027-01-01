
using SilkroadBot.Application.Services;
using SilkroadBot.Domain.Entities;
using SilkroadBot.UnitTests.Fakes;

namespace SilkroadBot.UnitTests;

public sealed class ProfileServiceTests
{
    [Fact]
    public async Task CreateProfileAsync_ShouldCreateProfile_WhenCharacterExists()
    {
        var characterRepository = new InMemoryCharacterRepository();
        var profileRepository = new InMemoryProfileRepository();

        var character = new Character(Guid.NewGuid(), "TestCharacter");
        await characterRepository.AddAsync(character);

        var service = new ProfileService(
            profileRepository,
            characterRepository);

        var profile = await service.CreateProfileAsync(
            character.Id,
            "Main Profile");

        Assert.Equal(character.Id, profile.CharacterId);
        Assert.Equal("Main Profile", profile.Name);
    }

    [Fact]
    public async Task CreateProfileAsync_ShouldThrow_WhenCharacterDoesNotExist()
    {
        var characterRepository = new InMemoryCharacterRepository();
        var profileRepository = new InMemoryProfileRepository();

        var service = new ProfileService(
            profileRepository,
            characterRepository);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CreateProfileAsync(
                Guid.NewGuid(),
                "Main Profile"));
    }

    [Fact]
    public async Task GetProfilesAsync_ShouldReturnCharacterProfiles()
    {
        var characterRepository = new InMemoryCharacterRepository();
        var profileRepository = new InMemoryProfileRepository();

        var character = new Character(Guid.NewGuid(), "TestCharacter");
        await characterRepository.AddAsync(character);

        var service = new ProfileService(
            profileRepository,
            characterRepository);

        await service.CreateProfileAsync(character.Id, "Profile 1");
        await service.CreateProfileAsync(character.Id, "Profile 2");

        var profiles = await service.GetProfilesAsync(character.Id);

        Assert.Equal(2, profiles.Count);
    }

    [Fact]
    public async Task SetDefaultProfileAsync_ShouldSetSelectedProfileAsDefault()
    {
        var characterRepository = new InMemoryCharacterRepository();
        var profileRepository = new InMemoryProfileRepository();

        var character = new Character(Guid.NewGuid(), "TestCharacter");
        await characterRepository.AddAsync(character);

        var service = new ProfileService(
            profileRepository,
            characterRepository);

        var first = await service.CreateProfileAsync(character.Id, "Profile 1");
        var second = await service.CreateProfileAsync(character.Id, "Profile 2");

        await service.SetDefaultProfileAsync(character.Id, second.Id);

        var profiles = await service.GetProfilesAsync(character.Id);

        Assert.False(profiles.Single(p => p.Id == first.Id).IsDefault);
        Assert.True(profiles.Single(p => p.Id == second.Id).IsDefault);
    }
}
