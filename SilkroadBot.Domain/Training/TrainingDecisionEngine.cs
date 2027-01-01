namespace SilkroadBot.Application.Training;

public enum TrainingDecisionStatus
{
    WaitingForTelemetry,
    InvalidTelemetry,
    NoEligibleArea,
    InsideSelectedArea,
    OutsideSelectedArea
}

/// <summary>
/// Snapshot supplied by a future client adapter. Null fields mean the value was not observed.
/// </summary>
public sealed record CharacterTelemetry(
    bool IsAvailable,
    int? CharacterLevel,
    int? X,
    int? Y);

public sealed record TrainingDecision(
    TrainingDecisionStatus Status,
    TrainingArea? SelectedArea,
    string Reason)
{
    public bool CanStartTraining =>
        Status == TrainingDecisionStatus.InsideSelectedArea && SelectedArea is not null;
}

public static class TrainingDecisionEngine
{
    public static TrainingDecision Evaluate(
        IEnumerable<TrainingArea> areas,
        CharacterTelemetry? telemetry)
    {
        ArgumentNullException.ThrowIfNull(areas);

        if (telemetry is null || !telemetry.IsAvailable ||
            !telemetry.CharacterLevel.HasValue ||
            !telemetry.X.HasValue ||
            !telemetry.Y.HasValue)
        {
            return new TrainingDecision(
                TrainingDecisionStatus.WaitingForTelemetry,
                null,
                "Waiting for verified character level and position data from the game client.");
        }

        if (telemetry.CharacterLevel is < 1 or > 140)
        {
            return new TrainingDecision(
                TrainingDecisionStatus.InvalidTelemetry,
                null,
                "The reported character level is outside the supported range (1-140).");
        }

        var selected = TrainingAreaSelector.SelectBestArea(
            areas, telemetry.CharacterLevel.Value, telemetry.X.Value, telemetry.Y.Value);

        if (selected is null)
        {
            return new TrainingDecision(
                TrainingDecisionStatus.NoEligibleArea,
                null,
                "No enabled training area with coordinates matches the character level.");
        }

        var inside = TrainingAreaGeometry.ContainsPosition(
            selected, telemetry.X.Value, telemetry.Y.Value);

        return inside
            ? new TrainingDecision(
                TrainingDecisionStatus.InsideSelectedArea,
                selected,
                "Character is inside the selected training area.")
            : new TrainingDecision(
                TrainingDecisionStatus.OutsideSelectedArea,
                selected,
                "Character is outside the nearest eligible training area; movement is not started by this decision engine.");
    }
}
