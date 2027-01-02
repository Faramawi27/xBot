using SilkroadBot.Application.Training;

namespace SilkroadBot.Application.Training;

/// <summary>Verified level and world position observed for one client process session.</summary>
public sealed record CharacterTrainingTelemetrySnapshot
{
    public CharacterTrainingTelemetrySnapshot(CharacterTelemetry telemetry, DateTimeOffset capturedAtUtc)
    {
        Telemetry = telemetry ?? throw new ArgumentNullException(nameof(telemetry));
        CapturedAtUtc = capturedAtUtc;
    }

    public CharacterTelemetry Telemetry { get; }
    public DateTimeOffset CapturedAtUtc { get; }
}

/// <summary>Optional client-adapter capability for live character level and coordinates.</summary>
public interface ICharacterTrainingTelemetryProvider
{
    event Action<CharacterTrainingTelemetrySnapshot?>? SnapshotChanged;
    Task<CharacterTrainingTelemetrySnapshot?> GetCurrentSnapshotAsync(
        CancellationToken cancellationToken = default);
}
