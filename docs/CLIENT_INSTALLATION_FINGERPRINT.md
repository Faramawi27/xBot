# Client installation fingerprint

xBot now has a read-only installation inspector for a user-selected Silkroad executable.

## Report format

The JSON report includes `schemaVersion: 1` so future report formats can evolve without guessing. It also records `inspectedAtUtc`, the executable SHA-256, byte length, last-write UTC timestamp, optional Windows file/product version metadata, and the adjacent `Media.pk2` fingerprint when present.

## Collected evidence

- SHA-256, byte length, and last-write UTC timestamp of the selected executable.
- Windows file and product version metadata when embedded in the executable.
- SHA-256, byte length, and last-write UTC timestamp of an adjacent `Media.pk2`, when present.

The inspector opens files read-only, does not launch or attach to the game, does not enumerate arbitrary folders, and does not modify client files.

## Generate a report from xBot

1. Open **Clients** in the xBot Client Manager.
2. Select a saved client or browse to its `sro_client.exe`.
3. Click **INSPECT CLIENT**.
4. Save the JSON report and share it with the maintainers for compatibility investigation.

The report contains local file paths and hashes. Review it before sharing if you do not want to disclose the installation path.

## What this proves

The SHA-256 values identify the exact files inspected and let maintainers compare reports from different installations. File version metadata is informational only.

A matching hash does **not** establish that a client version is protocol-compatible, that a packet layout is known, or that live telemetry is implemented. No memory offsets, packet opcodes, encryption keys, or undocumented client structures are inferred by this feature.

## DuckRoad 1.611 validation

The expected next evidence is a fingerprint generated from the user's actual DuckRoad client installation. Until that exact executable and Media.pk2 are inspected and the relevant data formats are independently verified, the 1.611 adapter remains identity-only and must not claim Inventory, Party, Pets, login, or skill telemetry.
