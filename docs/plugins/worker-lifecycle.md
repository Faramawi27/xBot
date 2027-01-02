# Python plugin worker lifecycle

## Process ownership

xBot now has a host-side worker supervisor and a process launcher abstraction.

- One Python interpreter process is launched per plugin.
- The interpreter executable is configurable with `XBOT_PYTHON_EXECUTABLE`; the default is `python`.
- The process is started without a shell, in the plugin directory, with stdin/stdout/stderr redirected.
- The plugin entry point is passed as an argument, never concatenated into a shell command.
- Standard output is reserved for framed IPC. Standard error is drained separately so plugin diagnostics cannot corrupt the protocol stream.
- The launcher sets host-provided environment metadata: plugin ID, plugin API version, and IPC protocol version.
- Entry points are checked to remain inside the plugin directory.

## Python SDK and ready handshake

The desktop build now ships `python/xbot_plugin_sdk.py` beside the application. The launcher adds that directory to `PYTHONPATH`. A plugin entry point can import `run` from `xbot_plugin_sdk` and call `run(on_event=...)`. The SDK sends the versioned `ready` envelope on stdout before entering its message loop. The launcher waits for this exact message, verifies protocol version and plugin ID, and fails startup on invalid, mismatched, or timed-out handshakes. Startup timeout defaults to five seconds.

The SDK reserves stdout for framed IPC; use `log()` for stderr diagnostics. The host sends event envelopes with event ID/name, contract version, client session ID, occurrence time, and the typed event data. The SDK passes the event payload to `on_event`. A callback exception is logged to stderr and does not terminate the worker message loop. Python plugins can call `request(capability, session_id, timeout=...)` from an event callback. The SDK sends a request frame with a unique message ID and waits for the matching host response while the worker's main IPC reader remains active.

## Lifecycle states

- `Starting`: the host accepted the launch request and is starting the process.
- `Ready`: the worker completed the validated ready handshake.
- `Stopping`: the host requested shutdown.
- `Stopped`: the process exited and the session was released.
- `Failed`: process launch or lifecycle monitoring failed.

A supervisor prevents duplicate active workers for the same plugin, exposes status snapshots/events, observes unexpected process exit, and isolates status-subscriber exceptions. It reports `Ready` only after the launcher validates the worker handshake.

## Permission-gated event delivery

The host connects the in-process event dispatcher to each worker through `PluginWorkerEventBridge`. A worker receives `character.session.changed` only when its plugin ID has an explicit `CharacterRead` grant, and `character.skills.changed` only with an explicit `SkillsRead` grant. Requested manifest permissions are not grants. Grants are checked when subscriptions are created and again at dispatch time; revoking a grant prevents subsequent deliveries. Subscriptions are detached when the worker stops or exits.

Event writes share a per-worker serialization lock with shutdown writes, so concurrent host publishers cannot interleave frames on stdin. Delivery currently covers only the two versioned character/session event contracts. Live game telemetry is still unavailable until a supported client adapter publishes those events.

## Shutdown

The host writes a framed `shutdown` envelope to worker stdin, waits for the configured grace period (default three seconds), and kills the worker process tree if it does not exit. The process session also applies the same graceful-then-forced policy when disposed.

## Current limitations

This is the process ownership/lifecycle foundation, not a completed Python plugin runtime:

- Worker-to-host request/response correlation and a permission-checked read-only capability broker are implemented. Initial capabilities are `character.get_current` (CharacterRead) and `skills.get_current` (SkillsRead), both scoped to an explicit client session ID.
- The SDK caps outstanding requests at 64, supports per-request timeouts, and raises `PluginRequestError` for host-side denials or failures.
- No OS sandbox or restricted token/job-object policy is configured. A separate process alone is not a security sandbox.
- Plugin stdout must follow the framed IPC contract; arbitrary print output will corrupt the channel. Plugin diagnostics belong on stderr.
- The supervisor's `Ready` state means the Python SDK handshake completed; it does not mean the plugin has game telemetry or that game automation is active.

The next stage is the plugin approval UI, persistent permission grants, and a broader capability surface with per-operation tests.
