# xBot Runtime and Bot Engine

Status: lifecycle coordinator implemented and unit-tested in CI; no live game-control modules are registered yet.

## Implemented lifecycle

- One engine session is keyed by the verified client process session ID.
- `PrepareAsync` validates client adapter/version/server profile identity, initializes modules in registration order, and enters `Ready`.
- `StartAsync` is a separate explicit command and is accepted only from `Ready`.
- `StopAsync` stops initialized modules in reverse order and is safe to repeat.
- Required module initialization/start failures roll back resources and enter `Faulted`.
- Optional module initialization failures are isolated; cancellation is never swallowed.
- State changes are published as immutable snapshots with timestamps and stable error codes.
- Async disposal stops active modules and clears runtime sessions.
- Lifecycle calls are serialized to avoid concurrent Start/Stop races.

## Module contract

Each `IBotEngineModule` declares a stable ID and whether it is required, and implements cancellable initialization/start plus stop. Modules must keep state scoped to the supplied session and must not block coordination threads.

## Important limitations

The coordinator is orchestration infrastructure only. It does not read process memory, decode network traffic, move a character, attack monsters, or use skills. No gameplay module is registered for Silkroad 1.611 until its telemetry and command interfaces are verified. The current 1.611 adapter remains identity-only.

## Next integration gate

Generate the client fingerprint JSON from the actual target installation using **Client Manager → INSPECT CLIENT**. Review the local path before sharing. That report is the starting evidence for selecting and verifying client asset formats; it is not itself proof of telemetry compatibility.
