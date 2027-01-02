# Monster telemetry and attack target selection

xBot now defines an optional adapter capability for observed nearby monsters.

## Data flow

1. A verified client session may expose `IMonsterTelemetryProvider`.
2. `MonsterTelemetryBridge` subscribes before reading the initial snapshot.
3. `MonsterTelemetryStateStore` stores snapshots by process session ID and rejects stale updates.
4. `SessionAttackRuntimeService` combines character level/position and monster observations from the same session.
5. The existing `AttackDecisionEngine` selects the nearest valid, alive, attackable monster within configured distance and level limits.

## Boundaries

- Monster coordinates, health, level, and attackability must be observed from a supported client adapter.
- No target is selected when character or monster telemetry is missing.
- The service selects a target only; it does not send attacks, inject packets, or bypass client protections.
- Session data is cleared when its telemetry bridge is disposed or the process session ends.
- The current Silkroad 1.611 adapter does not implement monster telemetry. This is an implemented contract and runtime path, not verified live monster detection.
