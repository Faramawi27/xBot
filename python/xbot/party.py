"""Read-only current party helpers."""
from __future__ import annotations
from typing import Any
from xbot_plugin_sdk import request
from .context import get_session_id

def get_members(session_id: str | None = None) -> list[dict[str, Any]] | None:
    result = request("party.get_current", session_id or get_session_id())
    members = result.get("members") if isinstance(result, dict) else None
    return members if isinstance(members, list) else None

def get_leader(session_id: str | None = None) -> dict[str, Any] | None:
    members = get_members(session_id)
    return next((m for m in members if isinstance(m, dict) and m.get("isLeader") is True), None) if members is not None else None

def find_member(name: str, session_id: str | None = None) -> dict[str, Any] | None:
    if not isinstance(name, str) or not name.strip():
        return None
    members = get_members(session_id)
    if members is None:
        return None
    target = name.strip().casefold()
    return next((m for m in members if isinstance(m, dict) and str(m.get("name", "")).casefold() == target), None)
