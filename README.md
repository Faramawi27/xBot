# xBot

**xBot** is an independent, open-source project for building a modular Silkroad Online companion and automation framework.

The project is being developed in C# on modern .NET, with a WPF desktop application. Its initial engineering focus is reliable client management, clear separation of responsibilities, testability, and a documented extension model.

> **Development status:** Early development. The repository currently contains project documentation and planning material. Features listed below are goals, not claims of implemented or verified functionality.

## Project goals

- Manage configured Silkroad client installations and running client processes.
- Support multiple client instances through explicit instance profiles.
- Separate client-family compatibility from server connection profiles.
- Provide a modular bot engine with clear lifecycle and cancellation behavior.
- Build an event-driven application API and plugin system.
- Add profiles, navigation data, task scheduling, logging, and a maintainable desktop manager.
- Keep the project understandable, testable, and welcoming to contributors.

## Planned technology

- C# / .NET
- WPF desktop UI
- SQLite for local application data
- Entity Framework Core
- Dependency injection and hosted services
- xUnit for automated tests

## Planned solution layout

```text
xBot/
├── src/
│   ├── xBot.Desktop/
│   ├── xBot.Domain/
│   ├── xBot.Application/
│   └── xBot.Infrastructure/
├── tests/
│   └── xBot.UnitTests/
├── docs/
│   ├── architecture.md
│   ├── roadmap.md
│   └── compatibility.md
├── .editorconfig
├── .gitignore
└── README.md
```

The existing local solution may use the historical `SilkroadBot.*` project names. Renaming or moving those projects is intentionally deferred until the current source tree and database migrations have been reviewed. No existing database should be deleted or overwritten as part of that work.

## Safety and project boundaries

xBot is intended for independent development. The project will not include features designed to bypass anti-cheat or access controls, conceal unauthorized activity, steal credentials, exploit servers, or circumvent game protections. Any client integration must be documented, permission-aware, and reviewed for security and legal implications.

Do not commit:
- Passwords, tokens, private keys, or server credentials.
- Personal data, production databases, or database backups.
- Local machine paths or environment-specific secrets.
- Build output, IDE caches, or unreviewed third-party binaries.
- Proprietary phBot code or other material without redistribution rights.

## Getting started

The application source and build instructions will be added after the existing local solution has been audited and safely brought into this repository. Until then, see [the architecture](docs/architecture.md) and [the roadmap](docs/roadmap.md).

## Contributing

Please read [CONTRIBUTING.md](CONTRIBUTING.md) before opening a pull request. Do not submit credentials, proprietary code, or security-circumvention functionality.
