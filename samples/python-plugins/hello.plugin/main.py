from xbot_plugin_sdk import log, run


def on_event(event: dict) -> None:
    # Diagnostics go to stderr through log(); stdout is reserved for IPC frames.
    log("Hello Worker received event:", event.get("eventName", "unknown"))


if __name__ == "__main__":
    run(on_event=on_event)
