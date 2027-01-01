using SilkroadBot.Application.Training;

namespace SilkroadBot.Application.Abstractions;

/// <summary>
/// Supplies verified character telemetry from a supported game-client adapter.
/// Implementations must not fabricate values when the client data is unavailable.
/// </summary>
public interface ICharacterTelemetryProvider
{
    Task<CharacterTelemetry?> GetLatestAsync(
        CancellationToken cancellationToken = default);
}
