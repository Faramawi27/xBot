# xBot

**xBot** is an independent, open-source Silkroad Online companion and automation framework under active development.

The current desktop application uses C#/.NET 10, WPF, SQLite, and Entity Framework Core. The repository contains working client-process management, profile persistence, connection probing, domain decision logic for combat/training, and a Skills Library pipeline. It does **not** yet contain a live in-game automation engine or verified character telemetry for DuckRoad.

## Current implemented areas

- WPF desktop shell with Dashboard, Characters, Connection, Training, Skills, Inventory, Party, Pets, Scripts, Settings, and Client Manager pages.
- Local SQLite persistence for characters, profiles, and server definitions; additive EF Core migrations.
- Client instance profile management with atomic JSON writes and malformed-file preservation.
- Detection of running `sro_client` processes, executable metadata, and cached SHA-256 fingerprints.
- Explicit separation of process detection, executable fingerprint verification, TCP reachability, login state, and bot-engine state.
- DuckRoad adapter profile for client version 1.611. Its endpoint and expected executable hash are configuration/compatibility data, not proof that the current local client matches.
- Pure decision engines for selecting eligible combat targets and training areas. These engines evaluate supplied telemetry; they do not send game commands.
- Skills Library: explicit-column TSV/TXT import, validated skill catalog, safe icon paths, read-only unencrypted PK2 reading, DDJ/DDS validation and decoding, default-icon fallback, and bounded WPF bitmap caching.

## Current limitations

- No live character/monster telemetry provider is connected to DuckRoad.
- No bot engine currently executes movement, combat, skills, or training commands. The Start Bot UI is not a live engine.
- Encrypted PK2 indexes are detected but unsupported.
- Skill reference import currently requires a verified tab-separated export and explicit column mapping. Native proprietary reference-file parsing is not implemented.
- Actual Media.pk2 rendering against the user's DuckRoad installation has not been verified in this repository environment.
- The Python worker supervisor launches one interpreter process per plugin, validates the versioned ready handshake, monitors exit, and performs graceful shutdown with forced process-tree termination. The shipped Python SDK receives character-session and learned-skill event frames through a permission-gated host bridge; `CharacterRead` and `SkillsRead` grants are required independently, and subscriptions are removed when workers stop. Worker-to-host request/response routing and a permission-checked read-only capability broker are implemented: `character.get_current` requires `CharacterRead`, and `skills.get_current` requires `SkillsRead`. The WPF Plugins page supports explicit permission approval, SQLite-persisted grants, worker lifecycle controls, and bounded declarative plugin panels with text items, action buttons, and validated text/toggle/select controls through the `ui.panel` permission. Button clicks and control changes are delivered back to the plugin worker as IPC events. A conservative phBot-style compatibility module is also shipped for permission-checked character/skill reads and lifecycle hooks; unsupported game-control APIs fail closed. Full phBot API coverage and OS sandboxing remain pending. The project also has versioned plugin manifests, strict discovery, explicit SQLite-persisted grants, versioned event contracts, and bounded IPC framing. These contracts do not imply live DuckRoad telemetry: no verified adapter currently emits real character events.
- DuckRoad compatibility is not verified until the configured client's executable hash and permitted live-client observations are validated.

## Build and test

Requirements:
- Windows 10/11
- .NET 10 SDK

Build and run unit tests:

```powershell
dotnet restore SilkroadBot.sln
dotnet build SilkroadBot.sln --configuration Release --no-restore
dotnet test tests/SilkroadBot.UnitTests/SilkroadBot.UnitTests.csproj --configuration Release --no-build
```

The GitHub Actions workflow builds the solution on Windows with .NET 10 and runs the xUnit test suite.

## Data and privacy

Runtime SQLite data is stored under:

`%LOCALAPPDATA%\SilkroadBot\silkroadbot.db`

Client instance metadata is stored under:

`%LOCALAPPDATA%\SilkroadBot\client-instances.json`

Do not delete or replace existing databases as part of development. Do not commit passwords, tokens, private server credentials, personal data, production databases, proprietary client assets, or unreviewed binaries.

## Project boundaries

xBot will not implement anti-cheat bypass, stealth/evasion, credential theft, server exploitation, CAPTCHA bypass, or unauthorized packet injection. Client integration must use documented, authorized interfaces and clearly report what has and has not been verified.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md), [the architecture blueprint](docs/architecture.md), [the roadmap](docs/roadmap.md), and [compatibility tracking](docs/compatibility.md).


## Python plugin manager

The Plugins page discovers plugin folders under `%LOCALAPPDATA%\\SilkroadBot\\Plugins`. Each plugin must contain a valid `plugin.json` and its declared Python entry point. Discovery does not execute plugin code. Review each requested permission and explicitly approve it before starting; all requested permissions must be approved. Permissions can be revoked while the worker is running, and capability requests are checked against the current grants. Grants are stored in the existing SQLite database at `%LOCALAPPDATA%\\SilkroadBot\\silkroadbot.db` and are preserved across restarts.

The manager can start and stop Python worker processes and reports their lifecycle state. A `Ready` state means only that the worker completed the xBot IPC handshake; it does not mean the game client is connected or that automation is running. Plugins with `ui.panel` can publish a bounded panel containing a title, description, up to 20 label/value items, and 10 action buttons. Permission grants are persisted in the existing SQLite database and survive application restarts. Python workers are separate processes but are not OS-sandboxed; they run with the current Windows user's permissions.
