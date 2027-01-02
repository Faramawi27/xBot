# Session-scoped training telemetry

xBot now has an optional client-adapter capability for publishing observed character level and world coordinates.

## Data path

1. A verified client process receives a stable session ID.
2. An adapter telemetry session may expose `ICharacterTrainingTelemetryProvider`.
3. `CharacterTrainingTelemetryBridge` subscribes before its initial read and publishes snapshots to `CharacterTrainingTelemetryStateStore`.
4. The store is keyed by process session ID and rejects older snapshots.
5. `SessionTrainingRuntimeService` evaluates the selected session snapshot against saved training areas using the existing deterministic `TrainingDecisionEngine`.

## Safety and current support

- Missing telemetry stays unavailable; no level or coordinates are fabricated.
- Process identity does not imply a logged-in character or a known position.
- Session data is cleared when the adapter session stops or the verified process exits.
- The service only selects/evaluates a training area. It does not move the character or send game commands.
- Silkroad client 1.611 does not yet implement this provider. The contract and bridge are ready for a verified adapter, but live training telemetry is not available yet.
