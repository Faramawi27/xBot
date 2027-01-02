# xBot Python plugin SDK

The SDK module is copied into the application output and imported by plugin entry points as `xbot_plugin_sdk`.

## Worker lifecycle

Use `run(on_event=...)` once from the plugin entry point. The SDK sends the ready handshake and dispatches host events on callback threads. Standard output is reserved for framed IPC; send diagnostics through `log()` (stderr).

## Host capabilities

Use `request(capability, session_id, timeout=...)` for permission-checked session capabilities:

- `character.get_current` requires `character.read`.
- `skills.get_current` requires `skills.read`.
- `inventory.get_current` requires `inventory.read`.
- `party.get_current` requires `party.read`.
- `pets.get_current` requires `pets.read`.

Inventory, party, and pet requests return `NOT_AVAILABLE` until a client adapter publishes a verified session snapshot. These are read-only APIs; no item use/movement, party command, or pet command is exposed.

## Declarative plugin panels

A plugin can publish a declarative panel from an event callback:

```python
from xbot_plugin_sdk import publish_panel, run

def on_event(event):
    publish_panel(
        "My plugin",
        description="Current plugin status",
        items=[
            {"label": "Last event", "value": event.get("eventName", "unknown")},
            {"label": "State", "value": "Ready"},
        ],
        actions=[{"id": "refresh", "label": "Refresh"}],
        controls=[
            {"id": "nickname", "label": "Nickname", "type": "text", "value": "Player"},
            {"id": "enabled", "label": "Enabled", "type": "toggle", "value": "true"},
            {"id": "mode", "label": "Mode", "type": "select", "value": "Safe", "options": ["Safe", "Fast"]},
        ],
    )

run(on_event=on_event)
```

The manifest must request `ui.panel`, and the user must explicitly approve that permission in the xBot Plugins page. Panels contain a title, optional description, and up to 20 label/value items; the host limits serialized panel definitions to 16 KiB. Panels can include up to 10 action buttons and up to 20 controls. Controls support `text`, `toggle` (`true`/`false`), and `select` (value must be one of the declared options). Text changes are sent when the field loses focus; toggle and select changes are sent immediately. xBot validates every changed value against the published control definition and sends a `plugin.ui.control.changed` event containing `controlId` and `value` to the owning worker. Action buttons send `plugin.ui.action` with the action ID. Handle both event types in `on_event`. Arbitrary HTML, XAML, scripts, and unrestricted host commands are not accepted. xBot removes a plugin's panel when its worker stops or exits.

The `ui.publish` capability does not require a game session ID. Character and skill reads still require a valid session ID and their independent permissions.


## phBot-style migration compatibility

The application ships `phbot_compat.py` and the first-party `xbot` package beside the Python SDK. New plugins should prefer `xbot.inventory`, `xbot.party`, and `xbot.pets`; migrated plugins can use the conservative `phbot_compat` module.\n\nSet the active verified session in the event callback before using the convenience APIs: `xbot.set_session_id(event.get("sessionId"))`. You can also pass `session_id=` directly to each read function. The session context is thread-local.\n\nExamples:\n\n```python\nimport xbot\n\n# Inside a plugin event callback:\nxbot.set_session_id(event.get("sessionId"))\nitems = xbot.inventory.get_items()\nempty_slots = xbot.inventory.get_empty_slots()\nleader = xbot.party.get_leader()\nmount = xbot.pets.get_mount()\n```\n\nInventory, party, and pet functions are read-only and require `inventory.read`, `party.read`, and `pets.read` respectively. They return `None` when no verified snapshot is available. Current 1.611 adapter does not yet publish these snapshots. See [phBot compatibility API](phbot-compatibility.md) for migration details.
