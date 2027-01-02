# xBot Development Roadmap

This roadmap reflects the repository as it exists today. A feature is complete only when implementation, tests, documentation, error handling, and supported-environment evidence are present.

## Phase 0 — Repository and source audit
- [x] Public repository, contribution guidance, security policy, and CI workflow.
- [x] .NET solution and project references are present in the repository.
- [ ] Complete local-source and database audit against the user's working Windows checkout.
- [ ] Review every migration and confirm existing local databases are preserved.
- [ ] Review all configuration and source for secrets, private credentials, and local-only paths.

## Phase 1 — Client Manager
- [x] Save and remove client instance profiles with atomic JSON persistence.
- [x] Detect running `sro_client` processes and report PID, path, start time, version metadata, and SHA-256 when accessible.
- [x] Keep process detection distinct from executable fingerprint, TCP, login, and engine state.
- [ ] Complete the WPF client profile editing and multi-instance validation workflow.
- [x] Display per-process telemetry lifecycle state in Client Manager, distinguishing unverified processes from unsupported adapters and active/failed telemetry.
- [ ] Validate process matching when multiple client instances are running.
- [ ] Validate the DuckRoad 1.611 executable fingerprint against the user's actual client.

## Phase 2 — Application foundation
- [x] SQLite persistence and EF Core migrations for core entities.
- [x] Application services for profiles, characters, and game server records.
- [x] Pure combat and training decision logic with unit tests.
- [ ] Define and implement a cancellable bot-engine lifecycle.
- [ ] Add structured logging, diagnostics, and state-change events.
- [x] Define a server-independent client adapter contract and version-based registry.
- [x] Register the initial Silkroad client 1.611 identity independently from the DuckRoad server profile.
- [x] Track stable runtime identities for all executable-fingerprint-verified client processes, preserving session IDs across refreshes and removing exited processes.
- [x] Preserve the verified server/client-version context on each process session and publish metadata changes without changing the stable session ID.
- [x] Establish a separate immutable character login/selected-character snapshot model and per-process-session state store; default state remains Unknown.
- [x] Define an optional character-session provider capability and bridge initial/live provider snapshots into the session store with stale-update protection.
- [x] Coordinate character and learned-skill state cleanup with verified process-session exit and coordinator disposal.
- [x] Define an isolated per-process telemetry factory/session contract and resolve it only from adapters that explicitly implement the capability.
- [x] Automatically create isolated telemetry scopes for verified sessions when an adapter explicitly provides a factory; start optional character/skill bridges and dispose scopes on process exit or compatibility changes, with partial-startup cleanup.
- [x] Expose per-process telemetry lifecycle states (unsupported, starting, active, failed, stopped), isolate diagnostics subscriber failures, and provide safe structured error codes without exposing raw exception messages.
- [x] Define optional inventory, party, and pet telemetry provider contracts and per-session snapshot bridges with initial reads, change notifications, stale-update protection, and disposal cleanup.
- [x] Define session-scoped character level telemetry independently from world-position telemetry.
- [x] Define a dedicated world-position snapshot, optional adapter provider, session-scoped state store and bridge, finite-coordinate validation, stale-update protection, and process-lifecycle cleanup.
- [x] Route planning consumes only the dedicated world-position capability; the current 1.611 adapter does not provide it.
- [x] Connect session-scoped training telemetry snapshots to the deterministic training-area decision service.
- [x] Define session-scoped monster telemetry snapshots, provider contract, bridge, stale-update protection, and process-lifecycle cleanup.
- [x] Connect verified character and monster snapshots to session-scoped attack target selection.
- [x] Add a session-safe combat cycle that resolves configured attack skills against the character's observed learned-skill snapshot, applies an explicit local pacing interval only after an adapter-confirmed action, and never sends game commands.
- [ ] Implement and verify client-specific telemetry readers; version registration alone is not telemetry support.
- [ ] Connect a verified client telemetry provider. The current Silkroad 1.611 adapter does not implement login or selected-character telemetry; the new provider contract is not a live integration.
- [x] Add a session registry for verified client processes and feed it from periodic connection-page refreshes.

## Phase 3 — Skills and client assets
- [x] Safe skill icon path normalization and metadata catalog.
- [x] Explicit-column TSV/TXT skill reference import.
- [x] Read-only unencrypted PK2 archive reader with bounds and path validation.
- [x] DDJ wrapper validation, DDS decoding, and WPF bitmap adapter.
- [x] Default icon fallback and bounded LRU bitmap cache.
- [ ] Obtain and validate a representative, legally usable Media.pk2 from the target client.
- [ ] Implement encrypted PK2 support only after the format/key handling is independently verified and covered by tests.
- [ ] Implement native client reference-file parsing after its actual format is established.
- [x] Publish imported metadata through a thread-safe shared catalog store and use a shared icon cache in the Skills configuration page.
- [x] Keep optional search/filter for reference metadata; it is not the primary Skills workflow.
- [x] Define immutable learned-skill snapshots and a client-adapter provider contract for automatic character skill loading.
- [x] Resolve learned-skill capability only from adapters that explicitly implement the skill-provider contract; ordinary version registration does not imply live skill support.
- [x] Bridge adapter snapshots and change notifications into the shared per-session skill store.
- [x] Manage per-session skill bridge startup, duplicate prevention, failure cleanup, stop, and disposal.
- [x] Enrich only observed learned skills with optional names/icons from the shared reference catalog, preserving adapter-provided metadata and never adding unlearned catalog entries.
- [x] Provide one shared presentation service that publishes enriched session snapshots and refreshes consumers when reference metadata changes.
- [ ] Bind the Skills, Attack, and Buff UI controls to the active character session and shared presentation service. The current connection screen verifies executable identity only; it does not establish a logged-in character session, so UI binding must wait for a real adapter/provider lifecycle.
- [x] Prevent stale initial snapshots from replacing newer skill updates.
- [ ] Implement and verify a supported client adapter that publishes learned skills and change notifications.
- [ ] Render live character skill snapshots in the Skills page and share the same source with Attack and Buff.
- [ ] Connect shared catalog and icon cache consumers to Attack and Buff configuration.
- [ ] Verify real icons against the target DuckRoad client.

## Phase 4 — Event and plugin foundation
- [x] Define versioned host-to-plugin event envelopes and typed character-session, learned-skill, Inventory, Party, and Pets event payloads.
- [x] Add a permission-aware asynchronous dispatcher with subscription disposal, dispatch-time grant checks, cancellation propagation, per-handler fault isolation, and framed Python worker event transport.
- [x] Define a bounded, versioned JSON IPC envelope codec and length-prefixed stream framing for the Python worker boundary, with strict fields, message allowlisting, cancellation, and payload-size/depth limits; process stdin/stdout are used as the local worker IPC channel.
- [x] Define a versioned Python plugin manifest, validate IDs/versions/API compatibility, reject unsafe entry-point paths, and map only known requested capabilities.
- [x] Implement per-folder plugin manifest discovery, strict bounded JSON parsing, entry-point existence checks, and per-plugin failure isolation; discovery never executes code or grants requested permissions.
- [x] Implement Python worker process launch/supervision with per-plugin ownership, status tracking, unexpected-exit monitoring, graceful shutdown, and forced process-tree termination.
- [x] Ship a minimal Python worker SDK and validate a versioned ready handshake before reporting a plugin worker as Ready.
- [x] Bridge character-session, learned-skill, Inventory, Party, and Pets events to Python workers over framed stdin IPC, gated by independent explicit grants and detached on worker shutdown; live adapter telemetry remains pending.
- [x] Add a thread-safe permission grant store with no implicit grants and explicit grant/revoke/clear operations; persist grants in the existing SQLite database.
- [x] Add a permission-gated `ui.publish` capability and Python SDK `publish_panel()` helper for bounded declarative panels rendered inside the WPF Plugins page.
- [x] Render validated action buttons and route clicks back to the owning Python worker as `plugin.ui.action` IPC events.
- [x] Add bounded text fields, toggles, and selectors to plugin panels; validate values against the published control definition and route changes to the owning worker as `plugin.ui.control.changed` events.
- [x] Add a sample Python plugin demonstrating the worker bootstrap and event callback contract.
- [x] Add automated Python SDK protocol tests and run them in GitHub Actions alongside the .NET suite.
- [x] Implement correlated worker-to-host request/response IPC and the first read-only capability broker: current character/session data requires CharacterRead; learned skills require SkillsRead.
- [x] Build the WPF plugin manager: discover per-user Python plugin folders, display plugin metadata and worker state, and approve/revoke requested permissions individually.
- [x] Gate plugin starts on explicit approval of every requested permission; reject grants for capabilities not declared in the manifest.
- [x] Connect UI Start/Stop actions to the supervised Python worker lifecycle and display safe worker state/error codes.
- [x] Persist explicitly approved plugin permission grants across application sessions with an additive SQLite migration; revocations and plugin grant clearing are persisted as well.
- [x] Define an independently implemented, conservative phBot-style compatibility API for Python plugins, with permission-checked character/skill reads and explicit fail-closed behavior for unsupported game-control APIs. Full phBot API coverage remains pending.
- [x] Add immutable per-session Inventory, Party, and Pets snapshot contracts and thread-safe state stores; reject stale snapshots and clear state when verified client sessions end.
- [x] Expose permission-checked read-only `inventory.get_current`, `party.get_current`, and `pets.get_current` host capabilities, with independent `inventory.read`, `party.read`, and `pets.read` grants.
- [x] Add phBot-style Python `get_inventory()`, `get_party()`, and `get_pets()` reads; return unavailable when the client adapter has not supplied real telemetry.
- [x] Add the first-party `xbot.inventory`, `xbot.party`, and `xbot.pets` Python API with session-scoped convenience queries and automated tests.
- [x] Integrate optional Inventory, Party, and Pets provider bridges into the per-process telemetry lifecycle; partial startup failures clean up all started bridges.
- [ ] Implement and verify concrete client-adapter providers and change events for Inventory, Party, and Pets. Current Silkroad 1.611 adapter does not publish these snapshots.
- [ ] Add inventory mutation, party commands, and pet commands only after safe client-adapter command contracts and per-action permissions are designed.

## Phase 5 — Navigation and task framework
- [x] Add a bounded, validated in-memory navigation graph and least-cost route planner with directed-edge and disconnected-route tests.
- [x] Integrate route planning into the cancellable task framework with per-session plan snapshots, progress reporting, cancellation checks, and process-exit cleanup.
- [x] Define and test a bounded, strict, versioned xBot JSON interchange format for importing navigation graphs; this is not a native Silkroad client map parser.
- [x] Add read-only Infrastructure file import for user-selected graph JSON, with pre-parse file-size checks and source-file preservation.
- [x] Add a WPF Navigation page for graph import, verified session selection, destination selection, and route preview; planning does not issue movement commands.
- [x] Add deterministic nearest-node resolution with an explicit caller-supplied snap-distance limit and reject out-of-range coordinates.
- [x] Add session-aware route planning from the latest optional character telemetry snapshot, with explicit waiting/out-of-range/invalid/unreachable outcomes; no movement commands are issued.
- [ ] Establish verified client navigation data formats and parsers from representative client assets; the generic xBot JSON import does not satisfy this requirement.
- [x] Implement per-session cancellable task orchestration, progress snapshots, one-active-task-per-session enforcement, safe failure codes, cancellation tests, and process-exit cancellation.
- [x] Add sequential task plans with aggregate progress and fail-fast cancellation; automatic retries remain intentionally disabled until individual task idempotency is established.
- [ ] Add safe task scheduling and recovery.
- [x] Add deterministic tests for task lifecycle, navigation plan results, cancellation, and multi-instance session isolation.

## Phase 6 — Verified gameplay integration
- [ ] Connect observed character and monster telemetry through a supported adapter.
- [ ] Implement authorized command abstractions for movement, combat, and skills.
- [ ] Integrate Attack and Training decision engines with live telemetry through a concrete verified client adapter; current 1.611 adapter does not provide live character, monster, or learned-skill telemetry.
- [ ] Add inventory, party, and pet observation workflows.
- [ ] Validate all behavior against each client/server profile independently.

## Release criteria
- CI build and unit tests pass on the current default branch.
- No user database is deleted or overwritten.
- No client/server compatibility claim is made without evidence.
- Unsupported encrypted formats and unavailable telemetry are reported explicitly.
- No anti-cheat bypass, stealth/evasion, credential theft, exploit, or unauthorized packet-injection features.

- [x] Add optional region-aware position snapping and a synthetic two-region graph fixture for Navigation UI smoke tests; real Silkroad map data remains unimplemented.
