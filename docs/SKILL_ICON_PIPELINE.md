# xBot Skill Icon Pipeline

## Goal

Display the real Silkroad Online skill icons in xBot's Skills and Attack configuration views. Icon assets are read from the user's configured game client's `Media.pk2`; xBot does not need to ship copyrighted game assets or ask users to upload them.

## Verified reference-data flow

The RSBot implementation provides a useful behavioral reference:

- Its skill reference record reads `UI_IconFile` from reference-data column 61.
- A skill icon is resolved as `icon/{UI_IconFile}` inside the client's Media.pk2 archive.
- Missing or unreadable icons fall back to `icon/icon_default.ddj`.
- The skill list caches decoded images by skill ID and reuses them across skill, attack, and buff lists.
- A DDJ file has a 20-byte JoyMax wrapper before its DDS payload. The reference decoder strips that wrapper before decoding the DDS data.

Reference locations:
- https://github.com/JellyBitz/RSBot/blob/master/Library/RSBot.Core/Client/ReferenceObjects/RefSkill.cs
- https://github.com/JellyBitz/RSBot/blob/master/Library/RSBot.Core/Extensions/Pk2ArchiveExtensions.cs
- https://github.com/JellyBitz/RSBot/blob/master/Library/RSBot.Core/Extensions/ListViewExtensions.cs

These links document observed behavior only. xBot must not copy RSBot source code or assume compatibility with its implementation details.

## Planned xBot architecture

1. **Reference metadata adapter**
   - `SkillReferenceMetadata` now defines the normalized skill ID, display name, and exact `UI_IconFile` value contract.
   - `SkillReferenceCatalog` validates positive unique IDs and non-empty names, trims display names, and exposes deterministic ID ordering and lookup.
   - The catalog resolves safe icon archive paths through `SkillIconPathResolver`, with the default icon for missing or unsafe names.
   - `SkillReferenceTextReader` can import a tabular text export when the caller explicitly supplies the ID, name, and icon column indexes, delimiter, and header setting. It validates rows and builds the catalog; it does not claim to parse proprietary client files.
   - Client-specific binary/reference-file parsing remains outstanding; no undocumented binary format is assumed.

2. **Safe path normalization**
   - Use `SkillIconPathResolver` before archive access.
   - Reject rooted paths, traversal segments, invalid separators, and non-DDJ names.
   - Resolve invalid or missing icon names to `icon/icon_default.ddj`.

3. **Read-only Media.pk2 provider**
   - Open only the configured client's Media.pk2 with read-only file access.
   - Read the normalized icon path through the independently implemented `Pk2ReadOnlyArchive`.
   - Validate archive bounds, directory-chain offsets, path segments, and entry sizes before reading.
   - Never expose archive write, rename, or delete operations.
   - The initial reader supports unencrypted PK2 indexes; encrypted PK2 indexes are detected and rejected explicitly until a separately tested Blowfish implementation is added.
   - Report missing archive, encrypted archive, missing entry, and malformed archive as distinct diagnostics.

4. **DDJ/DDS decoder**
   - Validate the 20-byte JoyMax wrapper and DDS signature before decoding.
   - Validate DXT1, DXT3, DXT5 and 24/32-bit RGB pixel layouts, including contiguous channel masks, row pitch, and payload length.
   - Enforce sane width, height, and pixel-data limits to avoid malformed-file memory exhaustion.
   - Decode DXT1 transparency, DXT3 explicit alpha, DXT5 interpolated alpha, and masked RGB channels into a tightly packed BGRA32 buffer.
   - Keep the decoder independent of WPF; the desktop layer can create a BitmapSource from the returned buffer.

5. **Cache and UI**
   - Cache frozen WPF bitmaps by canonical archive path, archive length, last-write timestamp, and normalized entry path.
   - Use a bounded, thread-safe LRU cache (256 entries by default) so repeated icon requests reuse decoded images without unbounded memory growth.
   - Archive replacement or modification changes the cache identity and prevents stale bitmap reuse.
   - Reuse one cached image across Skills, Attack, and Buff lists through the shared cache service.
   - Use `icon/icon_default.ddj` when a specific skill entry is missing; report the fallback in the Skills page instead of failing the whole list.
   - Keep archive reads and decoding off the UI thread.

## Licensing and dependency decision

RSBot is licensed under AGPL-3.0. Its source is not being copied into xBot. A separate public Pk2Lib repository was also inspected; its current repository contains C++ and Rust implementations rather than a ready-to-use .NET package, and its root does not provide a clear license file. Do not add it as a dependency until its licensing and redistribution terms are confirmed.

Prefer an independently implemented, read-only PK2 reader and a clearly licensed DDS decoder dependency, or an independently implemented decoder if a suitable dependency cannot be verified.

## Test plan

- Normalize safe icon names, including Windows separators and an optional `icon/` prefix.
- Reject absolute paths, traversal, empty segments, control characters, and non-DDJ extensions.
- Verify DDJ wrapper and DDS signature validation.
- Verify supported DDS formats and reject unsupported/corrupt payloads safely.
- Verify archive-not-found and icon-not-found behavior.
- Verify default-icon fallback.
- Verify cache reuse and cache separation when the configured Media.pk2 changes.
- Verify no archive write operations are exposed by the provider.
- Verify the UI remains responsive while icons are loaded.

## Current status

- Safe icon-path normalization and unit tests are implemented.
- DDJ wrapper extraction and structural validation are implemented and tested.
- DDS header/layout validation is implemented and tested for DXT1, DXT3, DXT5, and 24/32-bit RGB formats. DDJ extraction now rejects unsupported or truncated DDS payloads before returning them.
- Pixel decompression is implemented in `DdsPixelDecoder` and returns tightly packed BGRA32 data for DXT1, DXT3, DXT5, RGB24, and RGBA32 layouts. Unit tests cover solid color blocks, DXT1 transparency, DXT3 alpha, padded RGB rows, and partial edge blocks.
- WPF `BitmapSource` creation is implemented in `DdsBitmapSourceFactory`; the result is frozen for safe UI reuse.
- A dedicated Skills page is integrated into main navigation. It can select a local Media.pk2, read `icon/icon_default.ddj` through the read-only archive reader, extract the DDS payload, decode it, and preview the default icon.
- The page performs archive reading and DDJ extraction on a background task; WPF bitmap creation and display happen after returning to the UI thread.
- A thread-safe bounded LRU cache stores frozen WPF bitmaps (256 entries by default), keyed by canonical archive path, archive length, last-write timestamp, and normalized entry path. The Skills page now reuses the cached default icon when the same unchanged archive is selected again.
- The WPF layer exposes one application-wide `SkillIconCache.Shared` instance. The Skills page uses it now; future Attack and Buff views can reuse the same frozen bitmaps without introducing duplicate caches. Cache keys normalize safe icon paths through `SkillIconPathResolver`.
- A normalized `SkillReferenceMetadata` contract and validated `SkillReferenceCatalog` are implemented and unit-tested.
- An explicit-layout tabular text reader is implemented and tested for headers, BOM, malformed rows, empty icons, and duplicate IDs. This is an import adapter for documented/exported tables, not a native proprietary reference-file parser.
- Client-specific reference-file parsing and actual character-skill listing remain outstanding. Encrypted PK2 indexes remain unsupported. The Skills page now falls back to the default icon when an individual icon entry is absent.
- An independent read-only PK2 index reader is implemented for unencrypted archives, with path, offset, directory-chain, and file-size validation. Its entry-name field uses the full 89-byte on-disk field, and its header signature check matches `JoyMax File Manager!`.
- Encrypted PK2 indexes are detected but not yet decoded.
- The metadata contract and catalog are implemented; client-specific reference-data parsing remains outstanding. Bounded icon caching is implemented.
- No real in-game icon rendering is claimed at this stage.


## Skills page integration

The application now exposes `SkillReferenceCatalogStore.Shared`, a thread-safe holder for the latest immutable imported catalog. The Skills page publishes a catalog after a successful import, allowing future Attack and Buff views to consume the same metadata rather than reparsing the export.

The Skills page can import a tab-separated text export. Its UI exposes
zero-based column indexes for skill ID, name, and UI icon filename (defaults
0, 1, and 2), plus an option to skip a first-row header. This is an
interchange format for verified exports, not a parser for proprietary binary
reference files.

Imported metadata is displayed in the skill table. Selecting a row resolves
its normalized icon archive path against the selected Media.pk2 and loads only
that icon on demand. Decoded WPF bitmaps are reused through the bounded LRU
cache. The archive remains read-only. Missing or encrypted archive entries are
reported rather than silently treated as successfully loaded.
