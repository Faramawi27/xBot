using SilkroadBot.Application.Abstractions;
using SilkroadBot.Application.Training;

namespace SilkroadBot.Application.Services;

/// <summary>
/// Evaluates the current training decision using telemetry from an injected client adapter.
/// This service does not issue movement or combat commands.
/// </summary>
public sealed class TrainingRuntimeService
{
    private readonly ICharacterTelemetryProvider _telemetryProvider;
    private readonly TrainingAreaService _trainingAreaService;

    public TrainingRuntimeService(
        ICharacterTelemetryProvider telemetryProvider,
        TrainingAreaService trainingAreaService)
    {
        _telemetryProvider = telemetryProvider ?? throw new ArgumentNullException(nameof(telemetryProvider));
        _trainingAreaService = trainingAreaService ?? throw new ArgumentNullException(nameof(trainingAreaService));
    }

    public async Task<TrainingDecision> EvaluateAsync(
        CancellationToken cancellationToken = default)
    {
        var telemetry = await _telemetryProvider.GetLatestAsync(cancellationToken)
            .ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();

        var areas = _trainingAreaService.GetAreas();
        return TrainingDecisionEngine.Evaluate(areas, telemetry);
    }
}
