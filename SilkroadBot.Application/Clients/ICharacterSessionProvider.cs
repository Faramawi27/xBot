using SilkroadBot.Application.Connections;

namespace SilkroadBot.Application.Clients;

/// <summary>
/// Optional client-adapter capability for verified login and selected-character telemetry.
/// Implement only when the client-specific observation method is implemented and tested.
/// </summary>
public interface ICharacterSessionProvider
{
    event Action<CharacterSessionSnapshot>? SnapshotChanged;

    Task<CharacterSessionSnapshot?> GetCurrentSnapshotAsync(
        CancellationToken cancellationToken = default);
}
