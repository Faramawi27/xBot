using SilkroadBot.Application.Combat;
using SilkroadBot.Application.Training;

namespace SilkroadBot.Application.Services;

/// <summary>
/// Selects a target using verified character and monster snapshots from the same process session.
/// This service never issues an attack command.
/// </summary>
public sealed class SessionAttackRuntimeService
{
    private readonly CharacterTrainingTelemetryStateStore characterStore;
    private readonly MonsterTelemetryStateStore monsterStore;

    public SessionAttackRuntimeService(
        CharacterTrainingTelemetryStateStore characterStore,
        MonsterTelemetryStateStore monsterStore)
    {
        this.characterStore = characterStore ?? throw new ArgumentNullException(nameof(characterStore));
        this.monsterStore = monsterStore ?? throw new ArgumentNullException(nameof(monsterStore));
    }

    public AttackDecision Evaluate(Guid sessionId, AttackSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (sessionId == Guid.Empty)
            return new AttackDecision(AttackDecisionStatus.WaitingForTelemetry, null, 0,
                "A verified client session is required.");

        var character = characterStore.GetCurrent(sessionId)?.Telemetry;
        if (character is null || !character.IsAvailable ||
            character.CharacterLevel is null || character.X is null || character.Y is null)
            return new AttackDecision(AttackDecisionStatus.WaitingForTelemetry, null, 0,
                "Waiting for verified character level and position data.");

        var monsters = monsterStore.GetCurrent(sessionId);
        return AttackDecisionEngine.Evaluate(
            character.CharacterLevel.Value, character.X.Value, character.Y.Value,
            monsters?.Monsters, settings);
    }
}
