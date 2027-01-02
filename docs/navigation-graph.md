# Navigation Graph Foundation

`NavigationGraph` is a validated in-memory model of nodes and weighted edges. It intentionally does not assume a Silkroad client file format. A future adapter-specific parser must be based on representative, legally usable client data before it can populate this graph.

`NavigationRoutePlanner` uses Dijkstra's algorithm to find a least-cost route, supports directed and bidirectional edges, and reports invalid or unreachable requests. It returns node IDs only and never issues movement commands.

## Limits

- Maximum 100,000 nodes and 500,000 edges per graph.
- Node IDs must be unique and edge costs must be finite and positive.
- No map parser, coordinate snapping, collision/terrain handling, teleport logic, or live character movement is included.
- Route output is a planning result, not proof that a client can traverse the route.
