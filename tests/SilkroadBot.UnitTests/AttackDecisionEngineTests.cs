using SilkroadBot.Application.Combat;

namespace SilkroadBot.UnitTests;

public sealed class AttackDecisionEngineTests
{
    [Fact]
    public void Evaluate_SelectsNearestEligibleMonster()
    {
        var monsters = new[]
        {
            Monster(20, "Far", 20, 108, 100),
            Monster(10, "Near", 22, 103, 104),
            Monster(30, "TooFar", 20, 500, 500)
        };

        var decision = AttackDecisionEngine.Evaluate(
            20, 100, 100, monsters, new AttackSettings(50));

        Assert.Equal(AttackDecisionStatus.TargetSelected, decision.Status);
        Assert.Equal(10, decision.Target?.EntityId);
        Assert.True(decision.CanAttack);
        Assert.Equal(5, decision.Distance, 5);
    }

    [Fact]
    public void Evaluate_ExcludesDeadUnattackableAndInvalidHealthMonsters()
    {
        var monsters = new[]
        {
            Monster(1, "Dead", 20, 101, 100) with { IsAlive = false },
            Monster(2, "Protected", 20, 102, 100) with { IsAttackable = false },
            Monster(3, "Invalid HP", 20, 103, 100) with { CurrentHp = 0 },
            Monster(4, "Valid", 20, 104, 100)
        };

        var decision = AttackDecisionEngine.Evaluate(
            20, 100, 100, monsters, new AttackSettings(30));

        Assert.Equal(4, decision.Target?.EntityId);
    }

    [Fact]
    public void Evaluate_ExcludesMonstersOutsideLevelAndDistanceLimits()
    {
        var monsters = new[]
        {
            Monster(1, "High level", 30, 101, 100),
            Monster(2, "Too far", 20, 200, 100)
        };

        var decision = AttackDecisionEngine.Evaluate(
            20, 100, 100, monsters, new AttackSettings(30, 3));

        Assert.Equal(AttackDecisionStatus.NoEligibleTarget, decision.Status);
        Assert.False(decision.CanAttack);
    }

    [Fact]
    public void Evaluate_ReturnsWaitingWhenMonsterTelemetryIsUnavailable()
    {
        var decision = AttackDecisionEngine.Evaluate(
            20, 100, 100, null, new AttackSettings(30));

        Assert.Equal(AttackDecisionStatus.WaitingForTelemetry, decision.Status);
    }

    [Theory]
    [InlineData(0, 30, 5)]
    [InlineData(20, -1, 5)]
    [InlineData(20, 30, -1)]
    public void Evaluate_RejectsInvalidCharacterLevelOrSettings(
        int characterLevel, int maximumDistance, int allowedLevelDifference)
    {
        var decision = AttackDecisionEngine.Evaluate(
            characterLevel, 0, 0, Array.Empty<MonsterTelemetry>(),
            new AttackSettings(maximumDistance, allowedLevelDifference));

        Assert.Equal(AttackDecisionStatus.InvalidTelemetry, decision.Status);
    }

    private static MonsterTelemetry Monster(
        int id, string name, int level, int x, int y) =>
        new(id, name, level, x, y, 100, 100, true, true);
}
