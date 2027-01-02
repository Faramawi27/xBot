"""Read-only summoned pet helpers."""
from __future__ import annotations
from typing import Any
from xbot_plugin_sdk import request
from .context import get_session_id

def get_snapshot(session_id: str | None = None) -> dict[str, Any] | None:
    result = request("pets.get_current", session_id or get_session_id())
    return result if isinstance(result, dict) else None

def get_summoned(session_id: str | None = None) -> list[dict[str, Any]] | None:
    snapshot = get_snapshot(session_id)
    pets = snapshot.get("pets") if snapshot else None
    return [p for p in pets if isinstance(p, dict) and p.get("isSummoned") is True] if isinstance(pets, list) else None

def get_by_type(pet_type: str, session_id: str | None = None) -> dict[str, Any] | None:
    if not isinstance(pet_type, str) or not pet_type.strip():
        return None
    pets = get_summoned(session_id)
    target = pet_type.strip().casefold()
    return next((p for p in pets if str(p.get("kind", "")).casefold() == target), None) if pets is not None else None

def get_mount(session_id: str | None = None) -> dict[str, Any] | None:
    pets = get_summoned(session_id)
    return next((p for p in pets if p.get("isMounted") is True or str(p.get("kind", "")).casefold() == "mount"), None) if pets is not None else None
