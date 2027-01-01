# Reference Package Inspection

## phBot Manager archive

The available `phBot_Manager.zip` archive was inspected as a ZIP container.

Verified observations:
- The archive contains one entry: `Manager.exe`.
- The executable is approximately 11.7 MB.
- No source code, project files, or build scripts are included in this archive.

Limitations:
- This archive inventory does not establish the Manager's internal architecture, programming language, UI framework, or runtime behavior.
- No executable was run.
- Features discussed elsewhere (multi-instance management, hide/show, restart behavior, command-line options) remain reference requirements and are not independently verified by this archive inspection.

## Implications for xBot

Use the Manager feature requirements as product-design input, but implement xBot independently. Do not copy proprietary binaries or code. The xBot Manager should have documented instance state, safe process ownership, restart backoff, and clear separation between process, connection, and engine status.
