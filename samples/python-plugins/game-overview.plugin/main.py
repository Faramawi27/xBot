"""Read-only overview of the current Inventory, Party, and Pets snapshots."""

import xbot
from xbot_plugin_sdk import PluginRequestError, log, publish_panel, run

ACTIVE_SESSION_ID = None


def _read_status(reader):
    try:
        value = reader()
        return value, None
    except PluginRequestError as exc:
        if exc.code == "NOT_AVAILABLE":
            return None, "البيانات غير متاحة من Client Adapter حالياً"
        if exc.code == "PERMISSION_DENIED":
            return None, "الصلاحية غير ممنوحة"
        log("Snapshot request failed:", exc.code)
        return None, "تعذر قراءة البيانات"


def refresh(session_id=None):
    if not session_id:
        publish_panel(
            "xBot Game Overview",
            description="في انتظار جلسة عميل موثّقة من Adapter متوافق.",
            items=[
                {"label": "Inventory", "value": "لا توجد جلسة موثّقة"},
                {"label": "Party", "value": "لا توجد جلسة موثّقة"},
                {"label": "Pets", "value": "لا توجد جلسة موثّقة"},
            ],
            actions=[{"id": "refresh", "label": "Refresh"}],
        )
        return

    xbot.set_session_id(session_id)

    inventory, inventory_error = _read_status(xbot.inventory.get_snapshot)
    party, party_error = _read_status(xbot.party.get_members)
    pets, pets_error = _read_status(xbot.pets.get_summoned)

    items = []

    if inventory is None:
        items.append({"label": "Inventory", "value": inventory_error or "لا توجد بيانات"})
    else:
        inventory_items = inventory.get("items", [])
        items.append({"label": "Inventory items", "value": str(len(inventory_items))})
        items.append({"label": "Empty slots", "value": str(inventory.get("emptySlots", "—"))})

    if party is None:
        items.append({"label": "Party", "value": party_error or "لا توجد بيانات"})
    else:
        leader = next((member for member in party if member.get("isLeader") is True), None)
        items.append({"label": "Party members", "value": str(len(party))})
        items.append({"label": "Party leader", "value": leader.get("name", "غير محدد") if leader else "لا يوجد"})

    if pets is None:
        items.append({"label": "Pets", "value": pets_error or "لا توجد بيانات"})
    else:
        items.append({"label": "Summoned pets", "value": str(len(pets))})
        mount = next((pet for pet in pets if pet.get("isMounted") is True or pet.get("kind") == "Mount"), None)
        items.append({"label": "Mount", "value": mount.get("name", "موجود") if mount else "لا يوجد"})

    publish_panel(
        "xBot Game Overview",
        description="قراءة فقط — اضغط Refresh لإعادة قراءة آخر snapshots متاحة.",
        items=items,
        actions=[{"id": "refresh", "label": "Refresh"}],
    )


def on_event(event):
    global ACTIVE_SESSION_ID
    event_name = event.get("eventName", "unknown")
    session_id = event.get("sessionId")
    if isinstance(session_id, str) and session_id:
        ACTIVE_SESSION_ID = session_id

    if event_name == "plugin.ui.action":
        if event.get("actionId") == "refresh":
            refresh(ACTIVE_SESSION_ID)
        return

    if event_name == "plugin.ui.control.changed":
        return

    # Session ID is supplied only when the host event is associated with a verified client session.
    refresh(event.get("sessionId"))


if __name__ == "__main__":
    run(on_event=on_event)
