# Client Manager — Implementation Contract

## Purpose

The Client Manager discovers and tracks user-selected Silkroad client installations and running client processes. It does not claim to authenticate to a game server or control gameplay.

## Scope for the first implementation

1. Select an executable through a standard file picker while the game is closed.
2. Validate that the selected file exists and has an expected executable name or explicitly supported override.
3. Persist the selected path through the existing application persistence/configuration mechanism.
4. Detect running client processes and expose PID, executable path, and process start time.
5. Support multiple client processes without assuming that the first matching process is the user's intended instance.
6. Handle process exit and access-denied races without crashing the desktop application.

## Proposed application contracts

The names below are illustrative until the existing solution is reviewed. Prefer adapting current interfaces rather than introducing duplicate services.

- `IClientInstallationStore`: save, load, and remove configured installation paths.
- `IClientProcessMonitor`: enumerate currently running client processes and report changes.
- `IClientPathValidator`: validate a selected executable path and extract safe metadata.
- `IClientManagerService`: coordinate selection, persistence, and process-to-installation matching.

A process snapshot should include:
- Process ID
- Executable path when accessible
- Process start time when accessible
- Process name
- Observation timestamp

## Matching rules

- Prefer exact normalized executable-path matches.
- Do not match solely by process name when multiple installations are configured.
- If executable path access is denied, expose an unknown/unresolved match rather than guessing.
- Treat PID as transient; it may be reused after a process exits.
- Refresh process snapshots and tolerate processes exiting between enumeration and metadata reads.

## State separation

The UI must distinguish:
- Configured installation path
- Process state: stopped / running / unavailable
- Connection state: unknown unless reliable evidence exists
- Bot engine state: not started in this phase

A running process must never be displayed as proof of a successful server connection.

## Persistence and database safety

Use the existing database and migration chain after inspecting the current entities and DbContext. Do not create a second database, reset migrations, delete database files, or change the database location as part of this feature without a separately reviewed migration plan.

## Acceptance tests

- Selecting a valid executable stores the path and restores it after restart.
- A missing or invalid path produces a clear validation error and does not overwrite the last valid path.
- Process detection reports the correct PID and path for one running client.
- Two client processes are represented independently.
- An inaccessible process path does not crash the app or produce a false match.
- Process exit updates the UI state.
- No database or migration files are deleted or regenerated.
- Unit tests cover path normalization, matching, and process snapshot edge cases.

## Out of scope

This phase does not implement game login, gameplay automation, packet manipulation, anti-cheat bypass, stealth behavior, or protocol reverse engineering.
