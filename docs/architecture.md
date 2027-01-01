# xBot Architecture Blueprint

## Status

This document describes the intended architecture. It is not evidence that the modules are already implemented. Decisions should be updated as the existing codebase is audited and tested.

## Architectural principles

1. **Separate responsibilities:** UI, application workflows, domain rules, and infrastructure should not depend on one another in arbitrary directions.
2. **Explicit lifecycle:** long-running work must support start, stop, cancellation, status reporting, and safe cleanup.
3. **No UI blocking:** background operations must not block the WPF dispatcher.
4. **Observable state:** process state, connection state, and engine state are distinct concepts.
5. **Testability:** business rules and orchestration should be testable without launching the game.
6. **Compatibility by profile:** client family/version and server endpoint/configuration are separate concerns.
7. **Secure defaults:** secrets stay local; plugins have documented capabilities and clear trust boundaries.

## Logical modules

### Desktop application
WPF shell, navigation, view models, instance list, settings, logs, and user-facing status. The desktop layer calls application services rather than implementing game logic.

### Domain
Core models and rules, including:
- Client installation
- Client instance
- Client family and version
- Server profile
- Character/profile metadata
- Process and engine state
- Bot profile and task definitions

### Application
Use cases and orchestration:
- Client Manager
- Instance Manager
- Profile Manager
- Bot Engine lifecycle
- Event dispatch
- Plugin coordination
- Task scheduling
- Logging abstractions

### Infrastructure
Implementations for persistence, process inspection, filesystem access, diagnostics, and supported network connectivity checks. Infrastructure details should remain behind interfaces.

## Client Manager

Initial responsibilities:
- Browse for an installed client executable while the game is not running.
- Validate and persist the selected path.
- Detect running client processes and report PID, executable path, and start time.
- Support more than one instance without confusing process identity.
- Reconcile configured installations with running processes.

A process being alive does not prove that it is connected to a game server. Likewise, a successful TCP connection test does not prove successful game login or protocol compatibility.

## State model

Keep these states independent:

- **Installation:** configured path and detected client metadata.
- **Process:** stopped, starting, running, or exited.
- **Connection:** unknown, disconnected, connecting, or connected (only when reliably observable).
- **Engine:** idle, starting, running, stopping, stopped, or faulted.

Avoid presenting an unverified connection as connected.

## Compatibility model

A client-family profile describes locale/client family and version-specific characteristics. A server profile describes a server name and connection configuration. A server profile must not silently redefine the client executable or client family.

Compatibility targets are tracked in [compatibility.md](compatibility.md). They are targets for investigation, not verified support.

## Bot Engine and tasks

The planned engine owns task execution and lifecycle. Tasks should be cancellable, serialized where required, and report structured outcomes. The engine must not rely on arbitrary sleeps on UI or event threads.

## Events and plugins

The event system should define stable event names, payload schemas, ordering expectations, cancellation semantics, and error isolation. Plugin APIs should be versioned and documented. Plugins should not receive unrestricted access by default; permissions and capabilities must be explicit.

## Persistence

SQLite is intended for local application state. Database migrations must be additive and reviewed. Existing user databases and migration history must be preserved; never delete a database to resolve a migration problem.

## Security boundaries

No credential collection, anti-cheat bypass, stealth/evasion, unauthorized packet manipulation, server exploitation, or protection circumvention. Do not bundle unreviewed executable dependencies. Plugin loading and updates require integrity checks and a clear trust model.
