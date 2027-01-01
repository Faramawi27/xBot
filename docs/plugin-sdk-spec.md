# xBot Plugin SDK Specification

Status: proposed contract for the first plugin SDK. This document is not a claim that the runtime or SDK has already been implemented.

## Goals

- Let plugins add UI, observe documented lifecycle events, read supported game/client state, and request approved xBot operations.
- Keep plugins isolated from the WPF shell and from internal infrastructure details.
- Make plugin loading, permissions, errors, and compatibility explicit.
- Preserve responsiveness: plugin work must not block the UI or the bot engine loop.

## Non-goals

The initial SDK will not expose anti-cheat bypass, stealth/evasion, credential access, arbitrary memory writes, exploit primitives, or unrestricted packet injection. It will not promise compatibility with phBot's Python API. Similar concepts may be provided through a separately designed xBot API.

## Proposed package boundaries

- `xBot.Plugin.Abstractions`: stable interfaces, metadata, events, capabilities, and DTOs.
- `xBot.Plugin.Hosting`: discovery, validation, lifecycle, dependency resolution, and shutdown.
- `xBot.Plugin.Sdk`: developer-facing helpers and documentation.
- `xBot.App`: host UI and user-controlled plugin settings.

The abstractions package must not reference WPF, EF Core, SQLite, or concrete game adapters.

## Plugin manifest

Each plugin ships with a UTF-8 `plugin.json` manifest:

```json
{
  "id": "org.example.sample",
  "name": "Sample Plugin",
  "version": "1.0.0",
  "description": "Example plugin",
  "author": "Example",
  "entryAssembly": "SamplePlugin.dll",
  "entryType": "SamplePlugin.EntryPoint",
  "xbotApi": "1.0",
  "capabilities": ["client.read", "events.subscribe"]
}
```

Validation rules:
- `id` is stable, reverse-domain style, and unique.
- Version fields use Semantic Versioning.
- Entry assembly and type must resolve inside the plugin package.
- Unknown required API versions or capabilities reject activation with a clear diagnostic.
- Manifest values are data, never executable instructions.

## Lifecycle contract

A plugin has a single host-managed lifecycle:

1. Discover package and parse manifest.
2. Validate identity, API compatibility, files, and requested capabilities.
3. Ask the user to approve newly requested capabilities.
4. Load into a controlled plugin context.
5. Call `InitializeAsync` with immutable host services.
6. Call `StartAsync` after initialization succeeds.
7. Deliver events through documented asynchronous subscriptions.
8. Call `StopAsync` with a cancellation token.
9. Unload the plugin context where runtime constraints permit.

Initialization failure must not prevent other plugins or the host from starting. Stop must be idempotent and bounded by a host timeout.

## Initial abstraction sketch

Illustrative C# only; final names may change during implementation.

```csharp
public interface IXBotPlugin
{
    Task InitializeAsync(
        IPluginContext context,
        CancellationToken cancellationToken);

    Task StartAsync(CancellationToken cancellationToken);

    Task StopAsync(CancellationToken cancellationToken);
}

public interface IPluginContext
{
    PluginMetadata Metadata { get; }
    ILogger Logger { get; }
    IEventBus Events { get; }
    IClientReadService Clients { get; }
    IPluginSettings Settings { get; }
}
```

Services exposed to plugins must be abstractions, not direct references to internal application services.

## Event model

Initial event families:
- Host: started, stopping.
- Plugin: enabled, disabled, faulted.
- Client: discovered, process-started, process-exited, selected-client-changed.
- Bot runtime: state-changed, operation-started, operation-completed, operation-failed.
- Character/session: connected, disconnected, character-changed, where the adapter can reliably establish these states.

Event payloads should be immutable, timestamped, versioned DTOs. Events must identify the client instance when applicable. The host must define ordering guarantees and must not imply game-session state from process existence alone.

## Capability and permission model

Capabilities are explicit and deny-by-default. Initial candidates:
- `client.read`: read supported client metadata and process state.
- `events.subscribe`: subscribe to approved event categories.
- `settings.read` / `settings.write`: access the plugin's own settings namespace only.
- `ui.panel`: contribute a host-rendered plugin panel.
- `notifications.publish`: publish user-visible notifications.

No plugin receives another plugin's settings or credentials. A plugin cannot silently grant itself new capabilities. Permission changes are auditable and require user action.

## Reliability and isolation

- Run plugin callbacks away from the UI thread.
- Use cancellation tokens for all long-running operations.
- Apply per-plugin exception boundaries; log plugin ID, version, operation, and correlation ID.
- Rate-limit noisy events and notifications.
- Prevent one plugin from blocking event delivery to others.
- Enforce package size and manifest limits.
- Treat third-party plugins as untrusted code: capability checks are not a full security sandbox. Do not load untrusted plugins unless the user explicitly enables them and understands the risk.
- Consider process isolation for plugins requiring stronger security boundaries; do not claim in-process .NET loading is a security sandbox.

## Settings and persistence

- Store settings under a stable plugin ID namespace.
- Keep plugin settings separate from core application settings.
- Use versioned settings schemas and explicit migration hooks.
- Never store passwords, session tokens, or private server credentials in plain text.
- Do not let plugins access the application's EF Core DbContext or database file directly.

## Compatibility policy

- The host publishes an SDK/API version.
- Plugins declare the API range they support.
- Breaking changes require a major API version and migration notes.
- Optional capabilities are feature-detected rather than assumed.
- The host should show incompatible plugins as disabled with a reason, not silently skip them.

## Acceptance tests

- Valid plugin discovers, validates, initializes, starts, and stops.
- Duplicate IDs and invalid manifests are rejected.
- Missing assemblies and entry types produce actionable diagnostics.
- An incompatible API version prevents activation.
- Denied capabilities cannot be used.
- A plugin exception does not crash the host or stop unrelated plugins.
- Slow callbacks do not freeze the UI or engine loop.
- Cancellation and shutdown complete within configured bounds.
- Plugin settings remain isolated and survive host restart.
- A plugin package cannot overwrite host files during installation/update.

## Implementation order

1. Create abstractions and metadata DTOs.
2. Add manifest parser and validation tests.
3. Implement discovery without activation.
4. Implement lifecycle hosting and diagnostics.
5. Add capability approval and settings isolation.
6. Add event subscriptions.
7. Add one sample plugin and SDK documentation.
8. Add signed/hashed package update flow only after package identity and trust policy are defined.
