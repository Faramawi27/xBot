using SilkroadBot.Application.Combat;
using SilkroadBot.Application.Skills;
using SilkroadBot.Application.Training;

namespace SilkroadBot.Application.Services;

public enum CombatCycleStatus
{
    WaitingForTelemetry,
    InvalidConfiguration,
    NoEligibleTarget,
    NoConfiguredSkills,
    NoLearnedConfiguredSkill,
    WaitingForPacing,
    SkillReady
}

public sealed record CombatCycleDecision(
    CombatCycleStatus Status,
    AttackDecision TargetDecision,
    CharacterSkill? SelectedSkill,
    TimeSpan RemainingPacingDelay,
    string Reason)
{
    public bool IsSkillReady => Status == CombatCycleStatus.SkillReady && SelectedSkill is not null;
}

/// <summary>
/// Builds a safe combat intent from session-scoped observed state and configured skills.
/// It never sends commands or claims that game cooldowns have been observed.
/// </summary>
public sealed class CombatCycleRuntimeService
{
    private readonly CharacterTrainingTelemetryStateStore characterStore;
    private readonly MonsterTelemetryStateStore monsterStore;
    private readonly CharacterSkillStateStore skillStore;
    private readonly object gate = new();
    private readonly Dictionary<Guid, DateTimeOffset> lastIssuedAt = [];

    public CombatCycleRuntimeService(
        CharacterTrainingTelemetryStateStore characterStore,
        MonsterTelemetryStateStore monsterStore,
        CharacterSkillStateStore skillStore)
    {
        this.characterStore = characterStore ?? throw new ArgumentNullException(nameof(characterStore));
        this.monsterStore = monsterStore ?? throw new ArgumentNullException(nameof(monsterStore));
        this.skillStore = skillStore ?? throw new ArgumentNullException(nameof(skillStore));
    }

    public CombatCycleDecision Evaluate(
        Guid sessionId,
        AttackSettings targetSettings,
        AttackMonsterType monsterType,
        IEnumerable<AttackSkillConfiguration>? configurations,
        SkillFallbackMode fallbackMode,
        TimeSpan minimumActionInterval,
        DateTimeOffset? nowUtc = null)
    {
        ArgumentNullException.ThrowIfNull(targetSettings);
        var waiting = new AttackDecision(AttackDecisionStatus.WaitingForTelemetry, null, 0,
            "A verified client session and live telemetry are required.");

        if (sessionId == Guid.Empty)
            return Result(CombatCycleStatus.WaitingForTelemetry, waiting, null, TimeSpan.Zero,
                "A verified client session is required.");

        if (minimumActionInterval < TimeSpan.Zero || minimumActionInterval > TimeSpan.FromMinutes(5) ||
            !Enum.IsDefined(monsterType) || !Enum.IsDefined(fallbackMode))
            return Result(CombatCycleStatus.InvalidConfiguration,
                new AttackDecision(AttackDecisionStatus.InvalidTelemetry, null, 0,
                    "Combat pacing or skill fallback settings are invalid."),
                null, TimeSpan.Zero, "Combat pacing must be between zero and five minutes.");

        var character = characterStore.GetCurrent(sessionId)?.Telemetry;
        var monsterSnapshot = monsterStore.GetCurrent(sessionId);
        var learnedSkills = skillStore.GetCurrent(sessionId);
        if (character is null || !character.IsAvailable ||
            character.CharacterLevel is null || character.X is null || character.Y is null ||
            monsterSnapshot is null || learnedSkills is null)
            return Result(CombatCycleStatus.WaitingForTelemetry, waiting, null, TimeSpan.Zero,
                "Waiting for character, monster, and learned-skill snapshots from this session.");

        var target = AttackDecisionEngine.Evaluate(
            character.CharacterLevel.Value, character.X.Value, character.Y.Value,
            monsterSnapshot.Monsters, targetSettings);
        if (target.Status == AttackDecisionStatus.WaitingForTelemetry)
            return Result(CombatCycleStatus.WaitingForTelemetry, target, null, TimeSpan.Zero,
                target.Reason);
        if (target.Status == AttackDecisionStatus.InvalidTelemetry)
            return Result(CombatCycleStatus.InvalidConfiguration, target, null, TimeSpan.Zero,
                target.Reason);
        if (!target.CanAttack)
            return Result(CombatCycleStatus.NoEligibleTarget, target, null, TimeSpan.Zero,
                target.Reason);

        var resolution = AttackSkillConfigurationResolver.Resolve(
            monsterType, configurations, fallbackMode);
        if (resolution.Status == SkillResolutionStatus.InvalidConfiguration)
            return Result(CombatCycleStatus.InvalidConfiguration, target, null, TimeSpan.Zero,
                resolution.Reason);
        if (!resolution.HasSkills)
            return Result(CombatCycleStatus.NoConfiguredSkills, target, null, TimeSpan.Zero,
                resolution.Reason);

        var learnedById = learnedSkills.Skills.ToDictionary(skill => skill.SkillId);
        CharacterSkill? selected = null;
        foreach (var configured in resolution.Skills)
        {
            if (learnedById.TryGetValue(configured.SkillId, out var learned))
            {
                selected = learned;
                break;
            }
        }

        if (selected is null)
            return Result(CombatCycleStatus.NoLearnedConfiguredSkill, target, null, TimeSpan.Zero,
                "Configured skills are not present in this character's learned-skill snapshot.");

        var now = nowUtc ?? DateTimeOffset.UtcNow;
        TimeSpan remaining;
        lock (gate)
        {
            remaining = lastIssuedAt.TryGetValue(sessionId, out var last)
                ? minimumActionInterval - (now - last)
                : TimeSpan.Zero;
        }

        if (remaining > TimeSpan.Zero)
            return Result(CombatCycleStatus.WaitingForPacing, target, selected, remaining,
                "Waiting for the configured local action interval. This is not a game cooldown.");

        return Result(CombatCycleStatus.SkillReady, target, selected, TimeSpan.Zero,
            "A learned configured skill is ready for an adapter to evaluate. No game command has been sent.");
    }

    /// <summary>Call only after a trusted adapter confirms that an action was issued successfully.</summary>
    public void MarkActionIssued(Guid sessionId, int skillId, DateTimeOffset issuedAtUtc)
    {
        if (sessionId == Guid.Empty)
            throw new ArgumentException("A session ID is required.", nameof(sessionId));
        if (skillId <= 0)
            throw new ArgumentOutOfRangeException(nameof(skillId));

        lock (gate)
            lastIssuedAt[sessionId] = issuedAtUtc;
    }

    public void ClearSession(Guid sessionId)
    {
        if (sessionId == Guid.Empty)
            return;
        lock (gate)
            lastIssuedAt.Remove(sessionId);
    }

    private static CombatCycleDecision Result(
        CombatCycleStatus status,
        AttackDecision target,
        CharacterSkill? skill,
        TimeSpan remaining,
        string reason) => new(status, target, skill, remaining, reason);
}
