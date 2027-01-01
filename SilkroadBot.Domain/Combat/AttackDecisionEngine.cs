namespace SilkroadBot.Application.Combat;

/// <summary>
/// A monster observation reported by a supported client adapter.
/// Coordinates and health must come from observed client state, not estimates.
/// </summary>
public sealed record MonsterTelemetry(
    int EntityId,
    string Name,
    int Level,
    int X,
    int Y,
    int CurrentHp,
    int MaximumHp,
    bool IsAlive,
    bool IsAttackable);

public sealed record AttackSettings(
    int MaximumDistance,
    int AllowedLevelDifference = 5);

public enum AttackDecisionStatus
{
    WaitingForTelemetry,
    InvalidTelemetry,
    NoEligibleTarget,
    TargetSelected
}

public sealed record AttackDecision(
    AttackDecisionStatus Status,
    MonsterTelemetry? Target,
    double Distance,
    string Reason)
{
    public bool CanAttack => Status == AttackDecisionStatus.TargetSelected && Target is not null;
}

/// <summary>
/// Selects an eligible target only. It never sends commands to the game client.
/// </summary>
public static class AttackDecisionEngine
{
    public static AttackDecision Evaluate(
        int characterLevel,
        int characterX,
        int characterY,
        IEnumerable<MonsterTelemetry>? monsters,
        AttackSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (characterLevel is < 1 or > 140 ||
            settings.MaximumDistance < 0 ||
            settings.AllowedLevelDifference < 0)
        {
            return new AttackDecision(
                AttackDecisionStatus.InvalidTelemetry, null, 0,
                "Character level or attack settings are outside supported values.");
        }

        if (monsters is null)
        {
            return new AttackDecision(
                AttackDecisionStatus.WaitingForTelemetry, null, 0,
                "Waiting for monster observations from the game client.");
        }

        var candidates = monsters
            .Where(monster => monster is not null)
            .Where(monster => monster.EntityId > 0 &&
                              !string.IsNullOrWhiteSpace(monster.Name) &&
                              monster.Level is >= 1 and <= 140 &&
                              monster.IsAlive && monster.IsAttackable &&
                              monster.MaximumHp > 0 &&
                              monster.CurrentHp > 0 &&
                              monster.CurrentHp <= monster.MaximumHp)
            .Where(monster => Math.Abs((long)monster.Level - characterLevel) <= settings.AllowedLevelDifference)
            .Select(monster => new
            {
                Monster = monster,
                DistanceSquared = DistanceSquared(characterX, characterY, monster.X, monster.Y)
            })
            .Where(candidate => candidate.DistanceSquared <=
                                (double)settings.MaximumDistance * settings.MaximumDistance)
            .OrderBy(candidate => candidate.DistanceSquared)
            .ThenBy(candidate => Math.Abs(candidate.Monster.Level - characterLevel))
            .ThenBy(candidate => candidate.Monster.EntityId)
            .ToList();

        if (candidates.Count == 0)
        {
            return new AttackDecision(
                AttackDecisionStatus.NoEligibleTarget, null, 0,
                "No alive, attackable monster matches the level and distance settings.");
        }

        var selected = candidates[0];
        return new AttackDecision(
            AttackDecisionStatus.TargetSelected,
            selected.Monster,
            Math.Sqrt(selected.DistanceSquared),
            "Nearest eligible monster selected. No attack command has been sent.");
    }

    private static double DistanceSquared(int x1, int y1, int x2, int y2)
    {
        var dx = (double)x2 - x1;
        var dy = (double)y2 - y1;
        return dx * dx + dy * dy;
    }
}
