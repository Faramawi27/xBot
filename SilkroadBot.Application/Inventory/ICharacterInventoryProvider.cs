namespace SilkroadBot.Application.Inventory;

/// <summary>Optional verified live inventory telemetry for one client process.</summary>
public interface ICharacterInventoryProvider
{
    event Action<InventorySnapshot>? SnapshotChanged;
    Task<InventorySnapshot?> GetCurrentSnapshotAsync(CancellationToken cancellationToken = default);
}
