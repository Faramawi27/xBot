using SilkroadBot.Application.Combat;

namespace SilkroadBot.UnitTests;

public sealed class AttackSkillConfigurationResolverTests
{
    [Fact]
    public void Resolve_ReturnsExactMonsterTypeSkillsInConfiguredOrder()
    {
        var skills = new[]
        {
            Skill(3, "Third", AttackMonsterType.Giant, 3),
            Skill(1, "First", AttackMonsterType.Giant, 1),
            Skill(2, "Second", AttackMonsterType.Giant, 2),
            Skill(4, "General", AttackMonsterType.General, 0)
        };

        var result = AttackSkillConfigurationResolver.Resolve(
            AttackMonsterType.Giant, skills, SkillFallbackMode.ProgressiveLowerTypes);

        Assert.Equal(SkillResolutionStatus.SkillsFound, result.Status);
        Assert.Equal(AttackMonsterType.Giant, result.MatchedType);
        Assert.Equal(new[] { 1, 2, 3 }, result.Skills.Select(skill => skill.SkillId));
    }

    [Fact]
    public void Resolve_GiantUsesChampionBeforeGeneralWhenProgressiveFallbackIsEnabled()
    {
        var skills = new[]
        {
            Skill(1, "General", AttackMonsterType.General, 0),
            Skill(2, "Champion", AttackMonsterType.Champion, 0)
        };

        var result = AttackSkillConfigurationResolver.Resolve(
            AttackMonsterType.Giant, skills, SkillFallbackMode.ProgressiveLowerTypes);

        Assert.Equal(AttackMonsterType.Champion, result.MatchedType);
        Assert.Equal(2, Assert.Single(result.Skills).SkillId);
    }

    [Fact]
    public void Resolve_UsesGeneralDirectlyWhenGeneralOnlyFallbackIsEnabled()
    {
        var skills = new[]
        {
            Skill(1, "General", AttackMonsterType.General, 0),
            Skill(2, "Champion", AttackMonsterType.Champion, 0)
        };

        var result = AttackSkillConfigurationResolver.Resolve(
            AttackMonsterType.Giant, skills, SkillFallbackMode.GeneralOnly);

        Assert.Equal(AttackMonsterType.General, result.MatchedType);
        Assert.Equal(1, Assert.Single(result.Skills).SkillId);
    }

    [Fact]
    public void Resolve_SkipsDisabledSkills()
    {
        var result = AttackSkillConfigurationResolver.Resolve(
            AttackMonsterType.Normal,
            new[] { Skill(1, "Disabled", AttackMonsterType.Normal, 0) with { Enabled = false } },
            SkillFallbackMode.GeneralOnly);

        Assert.Equal(SkillResolutionStatus.NoConfiguredSkills, result.Status);
        Assert.Empty(result.Skills);
    }

    [Fact]
    public void Resolve_ReturnsNoConfiguredSkillsWhenNoFallbackExists()
    {
        var result = AttackSkillConfigurationResolver.Resolve(
            AttackMonsterType.Giant,
            new[] { Skill(1, "Other", AttackMonsterType.Party, 0) },
            SkillFallbackMode.ProgressiveLowerTypes);

        Assert.Equal(SkillResolutionStatus.NoConfiguredSkills, result.Status);
    }

    [Fact]
    public void Resolve_RejectsDuplicateSkillIds()
    {
        var result = AttackSkillConfigurationResolver.Resolve(
            AttackMonsterType.Normal,
            new[] { Skill(1, "One", AttackMonsterType.Normal, 0), Skill(1, "Duplicate", AttackMonsterType.General, 1) },
            SkillFallbackMode.GeneralOnly);

        Assert.Equal(SkillResolutionStatus.InvalidConfiguration, result.Status);
    }

    private static AttackSkillConfiguration Skill(
        int id, string name, AttackMonsterType type, int order) =>
        new(id, name, type, order);
}
