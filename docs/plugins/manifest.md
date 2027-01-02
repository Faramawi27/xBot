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

These names describe requested capabilities, not granted access. A future permission screen and runtime broker must require explicit user approval before exposing any capability to a plugin. No network, filesystem-wide, process-memory, or game-command capability is defined by this initial contract.

## Permission grant foundation

The application now includes an in-memory, thread-safe `PluginPermissionGrantStore`:

- New plugin IDs start with no grants, regardless of manifest requests.
- The host can explicitly grant or revoke one known capability at a time.
- Grants can be queried per plugin and cleared when a plugin is removed.
- Grants are scoped to the current application session and are not persisted.
- The store is a foundation for a future approval UI and runtime capability broker; it does not itself launch plugins or enforce access inside a Python process.

## Discovery and safety

- Manifest JSON is limited to 64 KiB and parsed with strict options.
- Unknown JSON fields are rejected to avoid silently accepting misspelled or unsupported settings.
- The entry-point file must exist within the plugin folder.
- Plugin directories, manifests, and entry-point path components that are reparse points/symbolic links are rejected.
- One invalid plugin folder does not prevent discovery of other folders.
- Discovery does not import, start, or execute Python code.
- The manifest validator does not provide a security sandbox. Python execution must later be hosted in a separately designed process boundary with explicit IPC and permission enforcement.

The current implementation is the discovery and in-memory grant foundation only; the bounded IPC envelope codec is now defined, while Python worker launch, transport, event subscriptions over IPC, custom UI, and phBot compatibility remain future work.
