# Navigation Graph Foundation

`NavigationGraph` is a validated in-memory model of nodes and weighted edges. `NavigationRoutePlanner` uses Dijkstra's algorithm to find a least-cost route, supports directed and bidirectional edges, and reports invalid or unreachable requests. It returns node IDs only and never issues movement commands.

## xBot graph JSON import

`NavigationGraphJsonReader` reads the explicit xBot interchange format, schema version 1. It is a generic data-import contract and **not** a Silkroad client map parser or a Media.pk2 parser.

Example:

```json
{
  "schemaVersion": 1,
  "nodes": [
    { "id": "town-center", "x": 100, "y": 200, "region": "Example" },
    { "id": "west-gate", "x": 150, "y": 200 }
  ],
  "edges": [
    { "from": "town-center", "to": "west-gate", "cost": 50, "bidirectional": true }
  ]
}
```

- `schemaVersion` must be 1.
- Node IDs are unique strings (1–128 characters); coordinates are signed 32-bit integers; region is optional.
- Edge endpoints must reference existing nodes; cost must be finite and positive; bidirectional defaults to true.
- Unknown or duplicate properties are rejected.
- Maximum document size is 10 MiB, 100,000 nodes, 500,000 edges, and JSON depth 32.
- The reader never loads external files, follows paths, scans client folders, or executes imported content.

## Read-only file import

The Infrastructure layer exposes `NavigationGraphFileReader` for a user-selected JSON file. It opens the file read-only with shared read access, checks the 10 MiB size limit before parsing, and delegates schema validation to the domain reader. It never modifies the source file or scans the client installation. The WPF Navigation page now exposes this reader through a user-selected JSON file dialog, lists imported destination nodes, and displays the graph counts.

## Position-to-node resolution

`NavigationPositionResolver` can map a supplied coordinate to its nearest graph node. The caller must explicitly provide a maximum snap distance in the same coordinate units as the graph; no unit conversion or default tolerance is assumed. Ties are resolved deterministically by ordinal node ID. A coordinate outside the allowed distance returns `NoNodeWithinRange` rather than silently snapping to a distant node.

This resolver does not read live game coordinates itself. A verified client adapter must implement the optional `ICharacterWorldPositionProvider` capability to supply the position. xBot bridges it into a process-session-scoped store, rejects stale or non-finite snapshots, and clears it when the process session ends. The caller must still establish that its coordinate system matches the imported graph. If the adapter supplies a region identifier, snapping is restricted to nodes with the matching region (case-insensitive), preventing a coordinate match in an unrelated map region. Training level telemetry is separate and is not used as a substitute for world-position telemetry.

## Limits and non-goals

- Graph import does not establish coordinate units, world origin, map regions, collision, terrain, or teleport semantics.
- No verified native client map parser, coordinate snapping, collision/terrain handling, teleport logic, or live character movement is included.
- A route is a planning result, not proof that a client can traverse it. A compatible adapter must supply validated map and position data before in-game navigation can be considered.


A synthetic UI-testing sample is available at `samples/navigation/example-navigation-graph.json`. Its node names, coordinates, and costs are invented test data and **must not** be treated as Silkroad world coordinates or used for live navigation. It exists only to verify file import, destination selection, and route display.


## Synthetic UI smoke-test graph

The repository includes `samples/navigation/synthetic-two-regions.json`. It is deliberately synthetic and exists only to test graph import, destination selection, region-aware snapping, and route display in the Navigation page. Its coordinates and node names are not Silkroad map data and must never be treated as real in-game locations. A position provider reporting `synthetic_town` will resolve only against town nodes; `synthetic_dungeon` resolves only against dungeon nodes.
