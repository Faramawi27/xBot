namespace SilkroadBot.Application.Training;

/// <summary>Stores verified training telemetry independently for each client process session.</summary>
public sealed class CharacterTrainingTelemetryStateStore
{
    private readonly object gate = new();
    private readonly Dictionary<Guid, CharacterTrainingTelemetrySnapshot> snapshots = [];

    public event Action<Guid, CharacterTrainingTelemetrySnapshot?>? SnapshotChanged;

    public CharacterTrainingTelemetrySnapshot? GetCurrent(Guid sessionId)
    {
        Validate(sessionId);
        lock (gate) return snapshots.GetValueOrDefault(sessionId);
    }

    public bool Publish(Guid sessionId, CharacterTrainingTelemetrySnapshot snapshot)
    {
        Validate(sessionId);
        ArgumentNullException.ThrowIfNull(snapshot);
        lock (gate)
        {
            if (snapshots.TryGetValue(sessionId, out var current) &&
                current.CapturedAtUtc > snapshot.CapturedAtUtc)
                return false;
            snapshots[sessionId] = snapshot;
        }
        SnapshotChanged?.Invoke(sessionId, snapshot);
        return true;
    }

    public void Clear(Guid sessionId)
    {
        Validate(sessionId);
        bool removed;
        lock (gate) removed = snapshots.Remove(sessionId);
        if (removed) SnapshotChanged?.Invoke(sessionId, null);
    }

    private static void Validate(Guid sessionId)
    {
        if (sessionId == Guid.Empty) throw new ArgumentException("A session ID is required.", nameof(sessionId));
    }
}
