using SilkroadBot.Application.Combat;
using SilkroadBot.Application.Services;
using SilkroadBot.Application.Skills;
using SilkroadBot.Application.Training;

namespace SilkroadBot.UnitTests;

public sealed class CombatCycleRuntimeServiceTests
{
    [Fact]
    public void Evaluate_SelectsFirstConfiguredSkillThatCharacterHasLearned()
    {
        var (runtime, characters, monsters, skills) = Create();
        var session = Guid.NewGuid();
        PublishTelemetry(session, characters, monsters, skills,
            [new CharacterSkill(20, 3, "Second learned"), new CharacterSkill(30, 1, "Third learned")]);

        var result = runtime.Evaluate(session, new AttackSettings(30), AttackMonsterType.Normal,
            [
                new AttackSkillConfiguration(10, "Not learned", AttackMonsterType.Normal, 0),
                new AttackSkillConfiguration(20, "Second", AttackMonsterType.Normal, 1),
                new AttackSkillConfiguration(30, "Third", AttackMonsterType.Normal, 2)
            ], SkillFallbackMode.GeneralOnly, TimeSpan.FromSeconds(2),
            DateTimeOffset.Parse("2027-01-02T12:00:00Z"));

        Assert.Equal(CombatCycleStatus.SkillReady, result.Status);
        Assert.Equal(20, result.SelectedSkill?.SkillId);
        Assert.Equal(AttackDecisionStatus.TargetSelected, result.TargetDecision.Status);
    }

    [Fact]
    public void Evaluate_ReportsWhenConfiguredSkillsAreNotLearned()
    {
        var (runtime, characters, monsters, skills) = Create();
        var session = Guid.NewGuid();
        PublishTelemetry(session, characters, monsters, skills, [new CharacterSkill(99, 1)]);

        var result = runtime.Evaluate(session, new AttackSettings(30), AttackMonsterType.Normal,
            [new AttackSkillConfiguration(10, "Configured", AttackMonsterType.Normal, 0)],
            SkillFallbackMode.GeneralOnly, TimeSpan.Zero);

        Assert.Equal(CombatCycleStatus.NoLearnedConfiguredSkill, result.Status);
        Assert.Null(result.SelectedSkill);
    }

    [Fact]
    public void Evaluate_AppliesLocalPacingOnlyAfterConfirmedAction()
    {
        var (runtime, characters, monsters, skills) = Create();
        var session = Guid.NewGuid();
        PublishTelemetry(session, characters, monsters, skills, [new CharacterSkill(10, 1)]);
        var now = DateTimeOffset.Parse("2027-01-02T12:00:00Z");
        var configuration = new[] { new AttackSkillConfiguration(10, "Skill", AttackMonsterType.Normal, 0) };

        Assert.Equal(CombatCycleStatus.SkillReady,
            runtime.Evaluate(session, new AttackSettings(30), AttackMonsterType.Normal,
                configuration, SkillFallbackMode.GeneralOnly, TimeSpan.FromSeconds(3), now).Status);

        runtime.MarkActionIssued(session, 10, now);
        var waiting = runtime.Evaluate(session, new AttackSettings(30), AttackMonsterType.Normal,
            configuration, SkillFallbackMode.GeneralOnly, TimeSpan.FromSeconds(3), now.AddSeconds(1));

        Assert.Equal(CombatCycleStatus.WaitingForPacing, waiting.Status);
        Assert.Equal(TimeSpan.FromSeconds(2), waiting.RemainingPacingDelay);
        Assert.Contains("not a game cooldown", waiting.Reason);

        var ready = runtime.Evaluate(session, new AttackSettings(30), AttackMonsterType.Normal,
            configuration, SkillFallbackMode.GeneralOnly, TimeSpan.FromSeconds(3), now.AddSeconds(3));
        Assert.Equal(CombatCycleStatus.SkillReady, ready.Status);
    }

    [Fact]
    public void Evaluate_DoesNotMixSnapshotsBetweenSessions()
    {
        var (runtime, characters, monsters, skills) = Create();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        PublishTelemetry(first, characters, monsters, skills, [new CharacterSkill(10, 1)]);
        characters.Publish(second, Character());
        monsters.Publish(second, new MonsterTelemetrySnapshot([Monster()], DateTimeOffset.UtcNow));

        var result = runtime.Evaluate(second, new AttackSettings(30), AttackMonsterType.Normal,
            [new AttackSkillConfiguration(10, "Skill", AttackMonsterType.Normal, 0)],
            SkillFallbackMode.GeneralOnly, TimeSpan.Zero);

        Assert.Equal(CombatCycleStatus.WaitingForTelemetry, result.Status);
    }

    [Fact]
    public void ClearSession_ResetsLocalPacingAfterSessionEnds()
    {
        var (runtime, characters, monsters, skills) = Create();
        var session = Guid.NewGuid();
        PublishTelemetry(session, characters, monsters, skills, [new CharacterSkill(10, 1)]);
        var now = DateTimeOffset.Parse("2027-01-02T12:00:00Z");
        var configuration = new[] { new AttackSkillConfiguration(10, "Skill", AttackMonsterType.Normal, 0) };
        runtime.MarkActionIssued(session, 10, now);

        runtime.ClearSession(session);

        var result = runtime.Evaluate(session, new AttackSettings(30), AttackMonsterType.Normal,
            configuration, SkillFallbackMode.GeneralOnly, TimeSpan.FromSeconds(5), now.AddSeconds(1));
        Assert.Equal(CombatCycleStatus.SkillReady, result.Status);
    }

    private static (CombatCycleRuntimeService Runtime, CharacterTrainingTelemetryStateStore Characters,
        MonsterTelemetryStateStore Monsters, CharacterSkillStateStore Skills) Create()
    {
        var characters = new CharacterTrainingTelemetryStateStore();
        var monsters = new MonsterTelemetryStateStore();
        var skills = new CharacterSkillStateStore();
        return (new CombatCycleRuntimeService(characters, monsters, skills), characters, monsters, skills);
    }

    private static void PublishTelemetry(Guid session, CharacterTrainingTelemetryStateStore characters,
        MonsterTelemetryStateStore monsters, CharacterSkillStateStore skills, CharacterSkill[] learned)
    {
        characters.Publish(session, Character());
        monsters.Publish(session, new MonsterTelemetrySnapshot([Monster()], DateTimeOffset.UtcNow));
        skills.Publish(session, new CharacterSkillSnapshot("TestCharacter", learned, DateTimeOffset.UtcNow));
    }

    private static CharacterTrainingTelemetrySnapshot Character() =>
        new(new CharacterTelemetry(true, 20, 100, 100), DateTimeOffset.UtcNow);

    private static MonsterTelemetry Monster() =>
        new(1, "Observed Monster", 20, 104, 100, 100, 100, true, true);
}
