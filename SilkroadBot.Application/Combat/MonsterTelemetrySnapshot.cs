using SilkroadBot.Application.Combat;

namespace SilkroadBot.Application.Combat;

/// <summary>Observed nearby monster state for one client session.</summary>
public sealed record MonsterTelemetrySnapshot
{
    public MonsterTelemetrySnapshot(IEnumerable<MonsterTelemetry> monsters, DateTimeOffset capturedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(monsters);
        var items = monsters.ToArray();
        if (items.Length > 2000) throw new ArgumentOutOfRangeException(nameof(monsters), "A snapshot cannot contain more than 2000 entities.");
        if (items.Any(x => x is null)) throw new ArgumentException("Monster entries cannot be null.", nameof(monsters));
        if (items.Select(x => x.EntityId).Distinct().Count() != items.Length)
            throw new ArgumentException("Monster entity IDs must be unique within a snapshot.", nameof(monsters));
        Monsters = Array.AsReadOnly(items);
        CapturedAtUtc = capturedAtUtc;
    }

    public IReadOnlyList<MonsterTelemetry> Monsters { get; }
    public DateTimeOffset CapturedAtUtc { get; }
}

/// <summary>Optional adapter capability for observed nearby monster state.</summary>
public interface IMonsterTelemetryProvider
{
    event Action<MonsterTelemetrySnapshot?>? SnapshotChanged;
    Task<MonsterTelemetrySnapshot?> GetCurrentSnapshotAsync(CancellationToken cancellationToken = default);
}
