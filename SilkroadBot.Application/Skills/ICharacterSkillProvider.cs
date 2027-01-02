namespace SilkroadBot.Application.Skills;

/// <summary>
/// Supplies live learned-skill state from a supported, connected game client.
/// Implementations belong to a verified client adapter; no wire format is assumed here.
/// </summary>
public interface ICharacterSkillProvider
{
    event EventHandler<CharacterSkillSnapshot>? SnapshotChanged;

    Task<CharacterSkillSnapshot?> GetCurrentSnapshotAsync(
        CancellationToken cancellationToken = default);
}
