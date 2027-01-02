# Navigation Tasks

`PlanNavigationRouteTask` implements the shared `IBotTask` contract. It receives a validated navigation graph and start/destination node IDs, calculates a least-cost route, and publishes a `NavigationPlanSnapshot` into `NavigationPlanStateStore` under the task's verified process session ID.

## Session behavior

- Each process session has an independent latest route plan.
- The task reports route-planning progress through the task coordinator's `IProgress<BotTaskProgress>` channel.
- A valid route, unreachable destination, or invalid request is recorded as an explicit navigation status. A missing route does not throw an opaque task failure.
- Cancellation is checked before and after route calculation.
- Navigation plan state is cleared when the corresponding verified client process session exits or the lifecycle coordinator is disposed.

## Important boundary

This task only plans. It does not read the character's live position, parse client map assets, move the character, or send client commands. Start and destination node IDs must come from a trusted caller and a graph populated from a verified map source. A successful plan is not proof that the in-game route is traversable.


## Planning from live session position

`SessionNavigationRoutePlanningService` uses the latest `CharacterTrainingTelemetryStateStore` snapshot for the requested verified process session. It resolves the observed X/Y coordinates to the nearest graph node under an explicit maximum snap distance, then plans to the requested destination. Missing telemetry, an out-of-range position, invalid destination, and unreachable route are distinct statuses.

This uses the existing optional character training telemetry contract; it does not add a second position reader. The adapter must provide trustworthy X/Y values, and the imported graph must use the same coordinate system and units. The current 1.611 adapter does not provide this live telemetry, so the service correctly returns `WaitingForPosition` until a compatible provider exists. It does not send movement commands.


## Cancellable live-position route task

`PlanSessionNavigationRouteTask` wraps session-aware planning in the existing `BotTaskCoordinator`. It resolves the current position, checks cancellation before publishing, and writes a route snapshot only for the task's verified process session. Missing position telemetry is published as an explicit invalid/waiting message instead of fabricating a start node. Completion means the plan was evaluated and published, not that the character moved.
