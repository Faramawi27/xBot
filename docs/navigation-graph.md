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

## Limits and non-goals

- Graph import does not establish coordinate units, world origin, map regions, collision, terrain, or teleport semantics.
- No verified native client map parser, coordinate snapping, collision/terrain handling, teleport logic, or live character movement is included.
- A route is a planning result, not proof that a client can traverse it. A compatible adapter must supply validated map and position data before in-game navigation can be considered.
