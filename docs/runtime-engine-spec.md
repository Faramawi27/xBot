# xBot Runtime and Bot Engine Specification

Status: proposed design. This document describes intended behavior; it does not claim that a game automation engine is implemented.

## Responsibility boundaries

- **Client Manager** discovers and tracks game processes and selected client instances.
- **Server/Client Adapter** describes supported client and server-specific capabilities and reliable observations.
- **Bot Engine** owns the lifecycle of one runtime session and coordinates approved modules.
- **Feature Modules** implement independent functions such as combat assistance, inventory observation, or navigation where supported.
- **Event Bus** distributes immutable state and lifecycle events.
- **Profile Service** resolves user-selected configuration without owning runtime state.
- **UI** sends commands and renders reported state; it does not directly manipulate engine internals.

## Core runtime states

A runtime session has exactly one of these states:

- `Stopped`: no active engine session.
- `Starting`: dependencies and selected client are being validated.
- `Ready`: engine initialized and waiting for an explicit start command.
- `Running`: enabled modules are active.
- `Stopping`: cancellation and orderly shutdown are in progress.
- `Faulted`: an unrecoverable session error occurred; diagnostics are available.

Client process state is separate: `NotFound`, `Detected`, or `Exited`. Connection state is also separate and may be `Unknown`, `Disconnected`, `Connecting`, or `Connected` only when a supported adapter can verify it. A live process must never be presented as proof of a connected character.

## Session identity

Each active session has:
- A unique session ID.
- A client instance ID and process ID, when known.
- Selected client profile and server profile IDs.
- Selected character/profile IDs, when available.
- Start timestamp and current state.
- Cancellation source and diagnostic correlation ID.

The session must not silently switch to another game process when the selected process exits. A user-approved selection change creates or rebinds a session through an explicit transition.

## Command contract

Commands are requests, not direct state mutation:
- `PrepareAsync(sessionOptions)`
- `StartAsync(sessionId)`
- `StopAsync(sessionId)`
- `GetSnapshot(sessionId)`

Each command returns a structured result with success/failure, a stable error code, a human-readable message, and correlation ID. Repeated Stop requests are safe. Start is rejected unless the session is Ready. Concurrent Start/Stop races are serialized by the engine coordinator.

## Startup sequence

1. Validate profile and selected client instance.
2. Confirm that required adapter capabilities are available.
3. Resolve configuration and validate required values.
4. Create the session and publish Starting.
5. Initialize enabled modules in dependency order.
6. If all required modules initialize, publish Ready.
7. Start only after an explicit user or approved scheduler command.
8. Publish Running after required modules report successful start.

If a required module fails, stop already initialized modules in reverse order and mark the session Faulted. Optional module failure may disable only that module if the profile permits it.

## Shutdown sequence

1. Publish Stopping.
2. Cancel pending operations.
3. Stop modules in reverse dependency order.
4. Dispose session-scoped resources.
5. Publish Stopped, or Faulted if cleanup cannot complete.
6. Preserve diagnostics; do not delete user profiles or database records.

## Module contract

Modules declare:
- Stable ID and semantic version.
- Required engine API version.
- Dependencies and optional capabilities.
- Whether they are required or optional for a profile.
- Supported adapter capability requirements.

Modules must:
- Avoid blocking calls on UI or engine coordination threads.
- Honor cancellation tokens.
- Keep state session-scoped unless explicitly documented otherwise.
- Avoid hidden background loops and unbounded retries.
- Report errors through structured results and logs.

## Multi-client behavior

- One runtime session maps to one selected client instance.
- Multiple sessions may run concurrently only when each has independent state and the host's resource limits permit it.
- A module must not accidentally share mutable character/client state between sessions.
- Start All and Stop All are manager-level orchestration commands with per-instance results; one failure must not hide the results for other instances.
- Session limits are configurable and default conservatively.

## Persistence rules

Persist durable user choices and diagnostic history, not transient runtime objects:
- Client paths and profile selections may be persisted.
- Runtime state is reconstructed on startup; never persist Running as if it were still active.
- Process IDs are observations and must be revalidated after restart.
- Preserve the existing SQLite database and EF Core migrations. Schema changes require new migrations; never replace or delete the database as a shortcut.

## Observability

Every state transition and command should record:
- Timestamp.
- Session ID and client instance ID.
- Previous and next state.
- Operation and result code.
- Duration where relevant.
- Exception details in diagnostic logs, with secrets redacted.

The UI should distinguish engine state, process state, and connection state visually and textually.

## Safety and scope

The engine must use documented, authorized integration points. This specification does not authorize anti-cheat bypass, stealth/evasion, credential extraction, exploit use, or unauthorized packet injection. Any future client integration must be reviewed separately for legality, safety, and compatibility.

## Acceptance tests

- Valid session follows Stopped → Starting → Ready → Running → Stopping → Stopped.
- Invalid profile or missing client produces a stable diagnostic and no partial Running state.
- Required module failure rolls back initialized modules.
- Optional module failure is isolated according to profile policy.
- Repeated Stop and concurrent Start/Stop requests are deterministic.
- Client process exit is reported independently from connection state.
- Two sessions cannot share mutable session-scoped state.
- Start All reports each instance result independently.
- Host restart reconstructs stopped sessions and revalidates process observations.
- Existing database data remains intact across migrations and runtime upgrades.
