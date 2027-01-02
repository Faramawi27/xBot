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

## Lifecycle states

- `Starting`: the host accepted the launch request and is starting the process.
- `ProcessStarted`: the OS process started. This does **not** mean the plugin completed initialization or is ready.
- `Stopping`: the host requested shutdown.
- `Stopped`: the process exited and the session was released.
- `Failed`: process launch or lifecycle monitoring failed.

A supervisor prevents duplicate active workers for the same plugin, exposes status snapshots/events, observes unexpected process exit, and isolates status-subscriber exceptions.

## Shutdown

The host writes a framed `shutdown` envelope to worker stdin, waits for the configured grace period (default three seconds), and kills the worker process tree if it does not exit. The process session also applies the same graceful-then-forced policy when disposed.

## Current limitations

This is the process ownership/lifecycle foundation, not a completed Python plugin runtime:

- A Python worker bootstrap/SDK and ready-handshake are still pending.
- The host has not yet implemented bidirectional message dispatch, request correlation, or capability request handling over stdio.
- No OS sandbox or restricted token/job-object policy is configured. A separate process alone is not a security sandbox.
- Plugin stdout must follow the framed IPC contract; arbitrary print output will corrupt the channel. Plugin diagnostics belong on stderr.
- The supervisor's `ProcessStarted` state must not be displayed as plugin-ready.

The next stage is the Python worker bootstrap and host/worker handshake, followed by permission-checked event and capability messages.
