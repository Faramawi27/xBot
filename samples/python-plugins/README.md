# Python plugin sample

Copy the `hello.plugin` folder into the configured xBot plugins directory. The host discovers its manifest and validates the entry point, but discovery does not start the plugin.

The desktop app ships `python/xbot_plugin_sdk.py` and adds that directory to the worker's `PYTHONPATH`. The sample imports `run`, sends the ready handshake, and waits for host messages. It writes diagnostics to stderr using `log()`; do not print to stdout because stdout is the framed IPC channel.

The current SDK handles event callbacks and shutdown. Event delivery from the host and permission-checked capability requests are not yet wired into the desktop runtime, so the sample will start and become Ready but will not receive live game events yet.
