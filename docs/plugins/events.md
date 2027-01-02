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
| `character.skills.changed` | `CharacterSkillSnapshot` | Explicit `ICharacterSkillProvider` adapter capability |\n| `character.inventory.changed` | `InventorySnapshot` | Explicit `ICharacterInventoryProvider` adapter capability |\n| `character.party.changed` | `PartySnapshot` | Explicit `ICharacterPartyProvider` adapter capability |\n| `character.pets.changed` | `PetSnapshot` | Explicit `ICharacterPetProvider` adapter capability |

Snapshots remain immutable and session-scoped. Skill events carry only observed learned skills; catalog-only reference entries are never added to a character snapshot.

## Important boundaries

- The host-side dispatcher and Python worker IPC transport support all five version 1 event types. Subscriptions require the matching explicit permission, and grants are rechecked at dispatch time.
- No event is emitted merely because a client process exists or its executable fingerprint was verified.
- The current Silkroad 1.611 adapter does not provide live login or learned-skill telemetry, so these events are not currently populated from DuckRoad.
- The current Silkroad 1.611 adapter still does not publish these live snapshots. The new event paths remain idle until a supported adapter provides trustworthy observations.
- Plugins must receive data only through the future permission-enforcing broker; event definitions do not bypass capability grants.
- The event contract does not define anti-cheat bypass, stealth, packet injection, or arbitrary process-memory access.

## In-process dispatcher foundation

The application now includes a permission-aware asynchronous `PluginEventDispatcher`:

- Plugins subscribe to supported event names only when the corresponding capability has been explicitly granted.
- Character-session events require `character.read`; learned-skill events require `skills.read`.
- Permission is checked again at publish time, so revoking a grant stops subsequent delivery even if a subscription remains registered.
- Each handler is awaited independently. A handler exception is converted to a safe error code and does not prevent delivery to later subscribers.
- A subscription returns an `IDisposable`; disposing it stops future delivery.
- Caller cancellation is propagated rather than hidden as a plugin failure.

The dispatcher invokes in-process .NET handlers and the worker bridge forwards approved events over the framed Python IPC channel. This is not an operating-system sandbox: Python plugins still run with the Windows user's permissions. The capability broker independently enforces read permissions for requests.
