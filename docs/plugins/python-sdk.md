# xBot Python plugin SDK

The SDK module is copied into the application output and imported by plugin entry points as `xbot_plugin_sdk`.

## Worker lifecycle

Use `run(on_event=...)` once from the plugin entry point. The SDK sends the ready handshake and dispatches host events on callback threads. Standard output is reserved for framed IPC; send diagnostics through `log()` (stderr).

## Host capabilities

Use `request(capability, session_id, timeout=...)` for permission-checked session capabilities:

- `character.get_current` requires `character.read`.
- `skills.get_current` requires `skills.read`.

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
    )

run(on_event=on_event)
```

The manifest must request `ui.panel`, and the user must explicitly approve that permission in the xBot Plugins page. Panels contain a title, optional description, and up to 20 label/value items; the host limits serialized panel definitions to 16 KiB. Panels can include up to 10 action buttons. When clicked, xBot sends a `plugin.ui.action` event containing the action ID to the owning worker; handle it in `on_event`. Arbitrary HTML, XAML, scripts, and unrestricted host commands are not accepted. xBot removes a plugin's panel when its worker stops or exits.

The `ui.publish` capability does not require a game session ID. Character and skill reads still require a valid session ID and their independent permissions.
