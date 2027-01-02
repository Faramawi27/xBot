# xBot Python plugin manifest

This document describes the initial manifest contract. It is metadata for discovery only: xBot does not execute Python plugins or grant permissions as part of manifest validation.

Each plugin is placed in its own directory under the configured plugins root and contains a `plugin.json` file plus its Python entry point.

## Example

```json
{
  "id": "community.example-helper",
  "name": "Example Helper",
  "version": "1.0.0",
  "apiVersion": "1.0",
  "entryPoint": "main.py",
  "permissions": [
    "character.read",
    "skills.read",
    "ui.panel"
  ]
}
```

## Fields

| Field | Rule |
|---|---|
| `id` | 1–64 lowercase ASCII letters/digits with dot-separated segments; hyphens are allowed inside segments. |
| `name` | Required, maximum 100 characters. |
| `version` | Numeric `major.minor.patch` format. |
| `apiVersion` | Must match the host-supported plugin API version (`1.0` currently). |
| `entryPoint` | Relative `.py` path inside the plugin directory; absolute paths and traversal segments are rejected. |
| `permissions` | List of known capability names. Duplicate and unknown values are rejected. |

## Initial capability names

- `character.read`
- `skills.read`
- `inventory.read`
- `party.read`
- `ui.panel`
- `plugin.storage`

These names describe requested capabilities, not granted access. The WPF Plugins page requires explicit approval before exposing any capability to a plugin. The `ui.panel` capability supports bounded declarative panels with text items, up to 10 action buttons, and validated text/toggle/select controls. Button clicks and control changes are sent back to the owning worker as `plugin.ui.action` and `plugin.ui.control.changed` events. It does not expose arbitrary XAML, HTML, script execution, or unrestricted host controls. No network, filesystem-wide, process-memory, or game-command capability is defined by this initial contract.

## Permission grant foundation

The application includes a thread-safe `PluginPermissionGrantStore` backed by the existing SQLite database:

- New plugin IDs start with no grants, regardless of manifest requests.
- The host can explicitly grant or revoke one known capability at a time.
- Grants can be queried per plugin and cleared when a plugin is removed.
- Grants are loaded from SQLite on application startup and saved transactionally when granted, revoked, or cleared.
- The WPF Plugins page is the explicit approval surface. The runtime capability broker checks current grants at invocation time, including after a permission is revoked.

## Discovery and safety

- Manifest JSON is limited to 64 KiB and parsed with strict options.
- Unknown JSON fields are rejected to avoid silently accepting misspelled or unsupported settings.
- The entry-point file must exist within the plugin folder.
- Plugin directories, manifests, and entry-point path components that are reparse points/symbolic links are rejected.
- One invalid plugin folder does not prevent discovery of other folders.
- Discovery does not import, start, or execute Python code.
- The manifest validator does not provide a security sandbox. Python execution must later be hosted in a separately designed process boundary with explicit IPC and permission enforcement.

The current implementation includes discovery, persistent grants, a WPF approval manager, supervised Python workers, bounded IPC, read-only character/skill capabilities, and a permission-gated declarative panel bridge. A panel definition contains a title, optional description, up to 20 label/value items, up to 10 action buttons, and up to 20 validated text/toggle/select controls; its serialized payload is limited to 16 KiB. Action and control IDs are bounded and validated. Clicks and control changes are delivered to the owning worker as `plugin.ui.action` and `plugin.ui.control.changed` IPC events. Panels are removed when their worker stops or exits. A conservative phBot-style compatibility API is available for permission-checked character/skill reads and basic lifecycle hooks; full API coverage and OS-level sandboxing remain future work.
