"""Read-only character inventory helpers."""
from __future__ import annotations
from typing import Any
from xbot_plugin_sdk import request
from .context import get_session_id

def get_snapshot(session_id: str | None = None) -> dict[str, Any] | None:
    result = request("inventory.get_current", session_id or get_session_id())
    return result if isinstance(result, dict) else None

def get_items(session_id: str | None = None) -> list[dict[str, Any]] | None:
    snapshot = get_snapshot(session_id)
    items = snapshot.get("items") if snapshot else None
    return items if isinstance(items, list) else None

def find_item(name: str, session_id: str | None = None) -> dict[str, Any] | None:
    if not isinstance(name, str) or not name.strip():
        return None
    items = get_items(session_id)
    if items is None:
        return None
    target = name.strip().casefold()
    return next((item for item in items if isinstance(item, dict) and
                 target in (str(item.get("name", "")).casefold(),
                            str(item.get("serverName", "")).casefold())), None)

def get_empty_slots(session_id: str | None = None) -> int | None:
    snapshot = get_snapshot(session_id)
    value = snapshot.get("emptySlots") if snapshot else None
    return value if isinstance(value, int) and not isinstance(value, bool) else None
