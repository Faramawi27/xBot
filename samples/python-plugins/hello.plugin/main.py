from xbot_plugin_sdk import log, publish_panel, run


def on_event(event: dict) -> None:
    event_name = event.get("eventName", "unknown")
    if event_name == "plugin.ui.control.changed":
        log("Hello Worker control changed:", event.get("controlId"), event.get("value"))
        return

    if event_name == "plugin.ui.action":
        action_id = event.get("actionId", "")
        log("Hello Worker UI action:", action_id)
        publish_panel(
            "Hello Worker",
            description="The host delivered your button action to this Python worker.",
            items=[{"label": "Last action", "value": action_id}],
            actions=[{"id": "refresh", "label": "Refresh panel"}],
            controls=[
                {"id": "enabled", "label": "Enabled", "type": "toggle", "value": "true"},
                {"id": "mode", "label": "Mode", "type": "select", "value": "Safe", "options": ["Safe", "Fast"]},
            ],
        )
        return

    log("Hello Worker received event:", event_name)
    publish_panel(
        "Hello Worker",
        description="This panel is rendered by xBot from a bounded JSON definition.",
        items=[
            {"label": "Last event", "value": event_name},
            {"label": "Worker", "value": "Ready"},
        ],
        actions=[{"id": "refresh", "label": "Refresh panel"}],
    )


if __name__ == "__main__":
    run(on_event=on_event)
