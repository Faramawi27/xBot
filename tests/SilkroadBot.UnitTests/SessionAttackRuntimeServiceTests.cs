using SilkroadBot.Application.Combat;
using SilkroadBot.Application.Services;
using SilkroadBot.Application.Training;

namespace SilkroadBot.UnitTests;

public sealed class SessionAttackRuntimeServiceTests
{
    [Fact]
    public void Evaluate_UsesCharacterAndMonstersFromSameSession()
    {
        var characters = new CharacterTrainingTelemetryStateStore();
        var monsters = new MonsterTelemetryStateStore();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        characters.Publish(first, Character(20, 100, 100));
        characters.Publish(second, Character(20, 100, 100));
        monsters.Publish(first, new MonsterTelemetrySnapshot(
            [Monster(1, 104, 100)], DateTimeOffset.UtcNow));
        monsters.Publish(second, new MonsterTelemetrySnapshot(
            [Monster(2, 900, 900)], DateTimeOffset.UtcNow));

        var runtime = new SessionAttackRuntimeService(characters, monsters);
        var decision = runtime.Evaluate(first, new AttackSettings(30));

        Assert.Equal(AttackDecisionStatus.TargetSelected, decision.Status);
        Assert.Equal(1, decision.Target?.EntityId);
    }

    [Fact]
    public void Evaluate_WaitsWhenCharacterOrMonsterTelemetryIsMissing()
    {
        var characters = new CharacterTrainingTelemetryStateStore();
        var monsters = new MonsterTelemetryStateStore();
        var runtime = new SessionAttackRuntimeService(characters, monsters);
        var id = Guid.NewGuid();

        Assert.Equal(AttackDecisionStatus.WaitingForTelemetry,
            runtime.Evaluate(id, new AttackSettings(30)).Status);

        characters.Publish(id, Character(20, 100, 100));
        Assert.Equal(AttackDecisionStatus.WaitingForTelemetry,
            runtime.Evaluate(id, new AttackSettings(30)).Status);
    }

    private static CharacterTrainingTelemetrySnapshot Character(int level, int x, int y) =>
        new(new CharacterTelemetry(true, level, x, y), DateTimeOffset.UtcNow);

    private static MonsterTelemetry Monster(int id, int x, int y) =>
        new(id, "Observed Monster", 20, x, y, 100, 100, true, true);
}
