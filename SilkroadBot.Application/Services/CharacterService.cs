
using SilkroadBot.Application.Abstractions.Repositories;
using SilkroadBot.Domain.Entities;

namespace SilkroadBot.Application.Services;

public sealed class CharacterService
{
    private readonly ICharacterRepository _characterRepository;
    private readonly IGameServerRepository _gameServerRepository;

    public CharacterService(
        ICharacterRepository characterRepository,
        IGameServerRepository gameServerRepository)
    {
        _characterRepository = characterRepository;
        _gameServerRepository = gameServerRepository;
    }

    public async Task<IReadOnlyList<GameServer>> GetGameServersAsync(
        CancellationToken cancellationToken = default)
    {
        return await _gameServerRepository.GetAllAsync(
            cancellationToken);
    }

    public async Task<IReadOnlyList<Character>> GetCharactersAsync(
        CancellationToken cancellationToken = default)
    {
        return await _characterRepository.GetAllAsync(
            cancellationToken);
    }

    public async Task<Character> CreateCharacterAsync(
        Guid serverId,
        string name,
        int level,
        CancellationToken cancellationToken = default)
    {
        var server = await _gameServerRepository.GetByIdAsync(
            serverId,
            cancellationToken);

        if (server is null)
        {
            throw new InvalidOperationException(
                "Game server was not found.");
        }

        if (!server.IsEnabled)
        {
            throw new InvalidOperationException(
                "Cannot add a character to a disabled server.");
        }

        var character = new Character(serverId, name, level);

        await _characterRepository.AddAsync(
            character,
            cancellationToken);

        return character;
    }

    public async Task DeleteCharacterAsync(
        Guid characterId,
        CancellationToken cancellationToken = default)
    {
        var character = await _characterRepository.GetByIdAsync(
            characterId,
            cancellationToken);

        if (character is null)
        {
            throw new InvalidOperationException(
                "Character was not found.");
        }

        await _characterRepository.DeleteAsync(
            characterId,
            cancellationToken);
    }
}
