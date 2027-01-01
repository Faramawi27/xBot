# Contributing to xBot

Thanks for your interest in contributing.

## Before opening a pull request
- Keep changes focused and explain the problem they solve.
- Include tests for behavior changes where practical.
- Update documentation when APIs, configuration, or user-visible behavior changes.
- Do not commit local databases, backups, credentials, tokens, private keys, personal data, or machine-specific configuration.
- Do not submit copied proprietary source or binaries without clear redistribution rights.

## Code quality
- Prefer clear, small interfaces and dependency injection.
- Keep UI code separate from application and domain logic.
- Make asynchronous operations cancellable and avoid blocking the UI thread.
- Handle errors explicitly and log useful diagnostic context without secrets.
- Preserve database migration history and existing user data.

## Project boundaries
Contributions must not implement anti-cheat bypass, stealth/evasion, credential theft, server exploitation, or circumvention of game protections. Any client integration must be reviewed for security, authorization, and applicable terms.

## Reporting issues
Include the application version or commit, operating system, steps to reproduce, expected behavior, actual behavior, and relevant redacted logs. Never attach credentials or private account data.
