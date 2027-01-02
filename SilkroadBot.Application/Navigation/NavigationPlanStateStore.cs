using SilkroadBot.Domain.Navigation;

namespace SilkroadBot.Application.Navigation;

public sealed record NavigationPlanSnapshot(
    Guid SessionId,
    string TaskId,
    NavigationRouteStatus Status,
    IReadOnlyList<string> NodeIds,
    double TotalCost,
    string Message,
    DateTimeOffset UpdatedAtUtc)
{
    public bool IsFound => Status == NavigationRouteStatus.Found && NodeIds.Count > 0;
}

/// <summary>Stores the latest route plan independently for each verified process session.</summary>
public sealed class NavigationPlanStateStore
{
    private readonly object gate = new();
    private readonly Dictionary<Guid, NavigationPlanSnapshot> snapshots = [];

    public event Action<NavigationPlanSnapshot>? SnapshotChanged;

    public NavigationPlanSnapshot? Get(Guid sessionId)
    {
        if (sessionId == Guid.Empty)
            throw new ArgumentException("A session ID is required.", nameof(sessionId));
        lock (gate)
            return snapshots.GetValueOrDefault(sessionId);
    }

    public void Publish(NavigationPlanSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.SessionId == Guid.Empty)
            throw new ArgumentException("A verified session ID is required.", nameof(snapshot));
        if (string.IsNullOrWhiteSpace(snapshot.TaskId))
            throw new ArgumentException("A task ID is required.", nameof(snapshot));
        if (!double.IsFinite(snapshot.TotalCost) || snapshot.TotalCost < 0)
            throw new ArgumentOutOfRangeException(nameof(snapshot));

        var safeSnapshot = snapshot with
        {
            NodeIds = Array.AsReadOnly(snapshot.NodeIds?.ToArray() ?? Array.Empty<string>())
        };
        lock (gate)
        {
            if (snapshots.TryGetValue(snapshot.SessionId, out var current) &&
                current.UpdatedAtUtc > snapshot.UpdatedAtUtc)
                return;
            snapshots[snapshot.SessionId] = safeSnapshot;
        }
        PublishChanged(safeSnapshot);
    }

    public void Clear(Guid sessionId)
    {
        if (sessionId == Guid.Empty)
            return;
        lock (gate)
            snapshots.Remove(sessionId);
    }

    private void PublishChanged(NavigationPlanSnapshot snapshot)
    {
        var handlers = SnapshotChanged;
        if (handlers is null) return;
        foreach (Action<NavigationPlanSnapshot> handler in handlers.GetInvocationList())
        {
            try { handler(snapshot); }
            catch { /* Observers cannot interrupt navigation planning. */ }
        }
    }
}
