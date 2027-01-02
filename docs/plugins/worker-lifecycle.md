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

The SDK reserves stdout for framed IPC; use `log()` for stderr diagnostics. It accepts host `event`, `request`, and `shutdown` messages, but request/capability handling is intentionally not exposed until the permission-checked broker exists.

## Lifecycle states

- `Starting`: the host accepted the launch request and is starting the process.
- `ProcessStarted`: reserved intermediate state for process creation.
- `Ready`: the worker completed the validated ready handshake.
- `Stopping`: the host requested shutdown.
- `Stopped`: the process exited and the session was released.
- `Failed`: process launch or lifecycle monitoring failed.

A supervisor prevents duplicate active workers for the same plugin, exposes status snapshots/events, observes unexpected process exit, and isolates status-subscriber exceptions. It reports `Ready` only after the launcher validates the worker handshake.

## Shutdown

The host writes a framed `shutdown` envelope to worker stdin, waits for the configured grace period (default three seconds), and kills the worker process tree if it does not exit. The process session also applies the same graceful-then-forced policy when disposed.

## Current limitations

This is the process ownership/lifecycle foundation, not a completed Python plugin runtime:

- Host-to-worker event delivery and request/response correlation over stdio are still pending.
- The SDK currently accepts shutdown and event frames; host capability requests are deliberately ignored until the permission broker is implemented.
- No OS sandbox or restricted token/job-object policy is configured. A separate process alone is not a security sandbox.
- Plugin stdout must follow the framed IPC contract; arbitrary print output will corrupt the channel. Plugin diagnostics belong on stderr.
- The supervisor's `ProcessStarted` state must not be displayed as plugin-ready.

The next stage is the Python worker bootstrap and host/worker handshake, followed by permission-checked event and capability messages.
