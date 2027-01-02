namespace SilkroadBot.Application.Pets;

/// <summary>Optional verified live pet telemetry for one client process.</summary>
public interface ICharacterPetProvider
{
    event Action<PetSnapshot>? SnapshotChanged;
    Task<PetSnapshot?> GetCurrentSnapshotAsync(CancellationToken cancellationToken = default);
}
