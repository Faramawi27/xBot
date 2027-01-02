using SilkroadBot.Application.Training;

namespace SilkroadBot.Application.Training;

/// <summary>Verified level and world position observed for one client process session.</summary>
public sealed record CharacterTrainingTelemetrySnapshot(
    CharacterTelemetry Telemetry,
    DateTimeOffset CapturedAtUtc)
{
    public CharacterTrainingTelemetrySnapshot
    {
        ArgumentNullException.ThrowIfNull(Telemetry);
    }
}

/// <summary>Optional client-adapter capability for live character level and coordinates.</summary>
public interface ICharacterTrainingTelemetryProvider
{
    event Action<CharacterTrainingTelemetrySnapshot?>? SnapshotChanged;
    Task<CharacterTrainingTelemetrySnapshot?> GetCurrentSnapshotAsync(
        CancellationToken cancellationToken = default);
}
