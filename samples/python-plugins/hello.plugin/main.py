from xbot_plugin_sdk import log, publish_panel, run


def on_event(event: dict) -> None:
    # Diagnostics go to stderr through log(); stdout is reserved for IPC frames.
    log("Hello Worker received event:", event.get("eventName", "unknown"))
    publish_panel(
        "Hello Worker",
        description="This panel is rendered by xBot from a bounded JSON definition.",
        items=[
            {"label": "Last event", "value": event.get("eventName", "unknown")},
            {"label": "Worker", "value": "Ready"},
        ],
    )


if __name__ == "__main__":
    run(on_event=on_event)
