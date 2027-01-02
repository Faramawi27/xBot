# Inventory, Party, and Pets overview sample

The `game-overview.plugin` sample demonstrates the first-party `xbot` Python APIs and a declarative xBot panel.

## Install and run

1. Copy the complete `game-overview.plugin` folder into `%LOCALAPPDATA%\SilkroadBot\Plugins`.
2. Open the xBot Plugins page and refresh the plugin list.
3. Select **xBot Game Overview** and explicitly grant `ui.panel`, `inventory.read`, `party.read`, and `pets.read`.
4. Start the plugin and use **Refresh** in its panel to request the latest snapshots.

The plugin is read-only. It does not use items, issue party commands, summon pets, or control a mount.

## Data availability

The panel reports unavailable data when the host returns `NOT_AVAILABLE`. This is expected with the current 1.611 adapter because it does not yet publish live Inventory, Party, or Pet snapshots. The sample demonstrates the plugin contract and UI only; it does not simulate game data.

The host must associate an event with a verified client session and include its `sessionId` for session-scoped reads. Until a compatible adapter publishes snapshots, the panel will continue to show the unavailable state.
