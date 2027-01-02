# xBot plugin event contract

## Purpose

The event contract is the versioned host-to-plugin vocabulary. It is independent of a specific Silkroad server profile or client version. Client adapters are responsible for producing verified observations; the event contract does not infer live game state from a running process.

## Envelope

Every event derives from `PluginEvent` and carries:

- `EventId`: unique event identifier.
- `EventName`: stable, lowercase, dotted event name.
- `ContractVersion`: event schema version (currently `1`).
- `SessionId`: verified client process session identity; empty IDs are rejected.
- `OccurredAt`: timestamp taken from the underlying observation.

The contract version is separate from the plugin manifest `apiVersion`. Future incompatible event payload changes must introduce an explicit versioning/migration policy rather than silently changing version 1.

## Version 1 events

| Event name | Payload | Source |
|---|---|---|
| `character.session.changed` | `CharacterSessionSnapshot` | Explicit `ICharacterSessionProvider` adapter capability |
| `character.skills.changed` | `CharacterSkillSnapshot` | Explicit `ICharacterSkillProvider` adapter capability |

Snapshots remain immutable and session-scoped. Skill events carry only observed learned skills; catalog-only reference entries are never added to a character snapshot.

## Important boundaries

- Events are contracts only. No event dispatcher, Python IPC transport, or plugin subscription runtime is implemented yet.
- No event is emitted merely because a client process exists or its executable fingerprint was verified.
- The current Silkroad 1.611 adapter does not provide live login or learned-skill telemetry, so these events are not currently populated from DuckRoad.
- Inventory, party, health/mana, monster, and gameplay-command events must be added only after a supported adapter can provide trustworthy observations.
- Plugins must receive data only through the future permission-enforcing broker; event definitions do not bypass capability grants.
- The event contract does not define anti-cheat bypass, stealth, packet injection, or arbitrary process-memory access.
