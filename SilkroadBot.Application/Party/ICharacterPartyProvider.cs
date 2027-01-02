namespace SilkroadBot.Application.Party;

/// <summary>Optional verified live party telemetry for one client process.</summary>
public interface ICharacterPartyProvider
{
    event Action<PartySnapshot>? SnapshotChanged;
    Task<PartySnapshot?> GetCurrentSnapshotAsync(CancellationToken cancellationToken = default);
}
