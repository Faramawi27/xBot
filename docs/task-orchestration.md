# Task Orchestration

`BotTaskCoordinator` provides a small, session-safe execution boundary for future training, navigation, and combat tasks.

## Contract

- A task implements `IBotTask` with a stable ID and asynchronous `ExecuteAsync` method.
- Every task receives a verified process `SessionId`, an `IProgress<BotTaskProgress>` reporter, and a cancellation token.
- Only one task may be active per process session. Different sessions may run independently.
- `StopAsync` cancels one session's task; `StopAllAsync` cancels all active tasks.
- Progress is bounded to 0–100 and cannot move backwards.
- Completion, cancellation, and failure are exposed as snapshots. Failure details are intentionally reduced to the safe `TASK_FAILED` code.
- Subscriber exceptions do not interrupt task execution.

## Boundaries

The coordinator does not provide navigation data, movement commands, combat commands, retry policy, or persistence. A task must not claim game actions succeeded unless a supported adapter confirms them. Cancellation is cooperative: an implementation must observe its token.

Task snapshots are in-memory and scoped by process session. The current implementation is a foundation, not a finished in-game task scheduler.

## Sequential plans

`SequentialBotTask` composes 1–64 existing tasks into an ordered plan, maps child progress into an overall 0–100 range, and stops immediately on failure or cancellation. It deliberately performs no automatic retries: gameplay steps may not be idempotent, and retry policy must be designed per task after adapter behavior is verified. Active tasks receive cancellation requests when their verified client process session ends.
