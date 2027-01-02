using SilkroadBot.Application.Training;

namespace SilkroadBot.Application.Services;

/// <summary>
/// Evaluates training decisions from the verified telemetry snapshot belonging to
/// one client process session. It never issues movement or combat commands.
/// </summary>
public sealed class SessionTrainingRuntimeService
{
    private readonly CharacterTrainingTelemetryStateStore telemetryStore;
    private readonly TrainingAreaService trainingAreaService;

    public SessionTrainingRuntimeService(
        CharacterTrainingTelemetryStateStore telemetryStore,
        TrainingAreaService trainingAreaService)
    {
        this.telemetryStore = telemetryStore ?? throw new ArgumentNullException(nameof(telemetryStore));
        this.trainingAreaService = trainingAreaService ?? throw new ArgumentNullException(nameof(trainingAreaService));
    }

    public TrainingDecision Evaluate(Guid sessionId)
    {
        if (sessionId == Guid.Empty)
            return new TrainingDecision(TrainingDecisionStatus.WaitingForTelemetry, null,
                "A verified client session is required.");

        var snapshot = telemetryStore.GetCurrent(sessionId);
        return TrainingDecisionEngine.Evaluate(trainingAreaService.GetAreas(), snapshot?.Telemetry);
    }
}
