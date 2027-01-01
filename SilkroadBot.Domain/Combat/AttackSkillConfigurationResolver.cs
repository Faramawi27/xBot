namespace SilkroadBot.Application.Combat;

public enum AttackMonsterType
{
    General = 0,
    Normal = 1,
    Champion = 2,
    Giant = 3,
    Party = 4
}

public sealed record AttackSkillConfiguration(
    int SkillId,
    string SkillName,
    AttackMonsterType MonsterType,
    int Order,
    bool Enabled = true);

public enum SkillFallbackMode
{
    GeneralOnly,
    ProgressiveLowerTypes
}

public enum SkillResolutionStatus
{
    SkillsFound,
    NoConfiguredSkills,
    InvalidConfiguration
}

public sealed record SkillResolution(
    SkillResolutionStatus Status,
    AttackMonsterType? MatchedType,
    IReadOnlyList<AttackSkillConfiguration> Skills,
    string Reason)
{
    public bool HasSkills => Status == SkillResolutionStatus.SkillsFound && Skills.Count > 0;
}

/// <summary>
/// Resolves configured attack skills for a monster type. It produces configuration
/// only; it does not cast skills or communicate with a game client.
/// </summary>
public static class AttackSkillConfigurationResolver
{
    public static SkillResolution Resolve(
        AttackMonsterType monsterType,
        IEnumerable<AttackSkillConfiguration>? configurations,
        SkillFallbackMode fallbackMode)
    {
        if (!Enum.IsDefined(monsterType) || !Enum.IsDefined(fallbackMode) || configurations is null)
        {
            return Invalid("Monster type, fallback mode, or skill configuration is invalid.");
        }

        var all = configurations.ToList();
        if (all.Any(skill => skill.SkillId <= 0 ||
                             string.IsNullOrWhiteSpace(skill.SkillName) ||
                             !Enum.IsDefined(skill.MonsterType) || skill.Order < 0) ||
            all.GroupBy(skill => skill.SkillId).Any(group => group.Count() > 1))
        {
            return Invalid("Skills must have unique positive IDs, names, valid monster types, and non-negative order values.");
        }

        var enabled = all.Where(skill => skill.Enabled).ToList();
        foreach (var candidateType in GetFallbackOrder(monsterType, fallbackMode))
        {
            var matching = enabled
                .Where(skill => skill.MonsterType == candidateType)
                .OrderBy(skill => skill.Order)
                .ThenBy(skill => skill.SkillId)
                .ToArray();

            if (matching.Length > 0)
            {
                return new SkillResolution(
                    SkillResolutionStatus.SkillsFound,
                    candidateType,
                    matching,
                    candidateType == monsterType
                        ? "Skills matched the monster type."
                        : $"No skills matched {monsterType}; using {candidateType} fallback skills.");
            }
        }

        return new SkillResolution(
            SkillResolutionStatus.NoConfiguredSkills,
            null,
            Array.Empty<AttackSkillConfiguration>(),
            "No enabled skills matched the monster type or its configured fallback types.");
    }

    private static IEnumerable<AttackMonsterType> GetFallbackOrder(
        AttackMonsterType monsterType,
        SkillFallbackMode fallbackMode)
    {
        yield return monsterType;

        if (monsterType == AttackMonsterType.General)
            yield break;

        if (fallbackMode == SkillFallbackMode.GeneralOnly)
        {
            yield return AttackMonsterType.General;
            yield break;
        }

        if (monsterType == AttackMonsterType.Party)
        {
            yield return AttackMonsterType.General;
            yield break;
        }

        if (monsterType == AttackMonsterType.Giant)
            yield return AttackMonsterType.Champion;
        if (monsterType is AttackMonsterType.Giant or AttackMonsterType.Champion)
            yield return AttackMonsterType.Normal;

        yield return AttackMonsterType.General;
    }

    private static SkillResolution Invalid(string reason) => new(
        SkillResolutionStatus.InvalidConfiguration,
        null,
        Array.Empty<AttackSkillConfiguration>(),
        reason);
}
