# xBot Development Roadmap

This roadmap is ordered by dependency. Items are planned until implemented and tested.

## Phase 0 — Repository and source audit
- [x] Create public repository.
- [x] Add project overview, contribution guidance, architecture outline, and roadmap.
- [ ] Inspect the complete local solution and project references.
- [ ] Inventory migrations and database usage without modifying or deleting databases.
- [ ] Review configuration and source for secrets, personal data, local paths, and unsafe dependencies.
- [ ] Establish a reproducible baseline build and test result.

## Phase 1 — Client Manager
- [ ] Browse and select a client executable while the game is closed.
- [ ] Validate and persist client paths.
- [ ] Detect running client processes and expose PID, path, and start time.
- [ ] Handle multiple processes safely.
- [ ] Separate process status from connection status.
- [ ] Add unit tests for path validation and process matching.

## Phase 2 — Application foundation
- [ ] Define engine lifecycle contracts.
- [ ] Add cancellation and fault reporting.
- [ ] Add structured logging and status events.
- [ ] Define profile models and persistence boundaries.

## Phase 3 — Event and plugin foundation
- [ ] Define versioned event contracts.
- [ ] Define plugin metadata and lifecycle.
- [ ] Establish plugin trust and permission boundaries.
- [ ] Add compatibility checks and failure isolation.

## Phase 4 — Navigation and task framework
- [ ] Document navigation data formats.
- [ ] Implement safe parsers and validation.
- [ ] Add task scheduling, cancellation, and progress reporting.
- [ ] Add deterministic tests for task orchestration.

## Phase 5 — Manager experience
- [ ] Multi-instance dashboard.
- [ ] Start/stop controls where supported.
- [ ] Hide/show only through documented operating-system window APIs.
- [ ] Per-instance client, server, character, and bot profiles.
- [ ] Optional restart policy with backoff and loop prevention.

## Phase 6 — Compatibility validation
- [ ] Validate each client family/version independently.
- [ ] Record evidence, test environment, and limitations.
- [ ] Never mark a target supported based only on a successful process detection or TCP test.

## Release criteria
A feature is complete only when it has implementation, tests, documentation, error handling, and a clear statement of supported environments. Roadmap checkboxes should be updated only after verification.
