using SilkroadBot.Application.Inventory;

namespace SilkroadBot.Application.Plugins.Events;

/// <summary>Published when an adapter reports a new inventory snapshot.</summary>
public sealed record InventoryChangedEvent : PluginEvent
{
    public InventoryChangedEvent(Guid sessionId, InventorySnapshot snapshot)
        : base(PluginEventContract.InventoryChanged, sessionId,
            (snapshot ?? throw new ArgumentNullException(nameof(snapshot))).CapturedAt)
    {
        Snapshot = snapshot;
    }

    public InventorySnapshot Snapshot { get; }
}
