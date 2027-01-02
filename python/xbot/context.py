"""Per-callback session context for xBot capability helpers."""
from __future__ import annotations
import threading
import uuid

_local = threading.local()

def set_session_id(session_id: str | None) -> None:
    if session_id is None:
        _local.session_id = None
        return
    try:
        parsed = uuid.UUID(str(session_id))
    except (ValueError, TypeError, AttributeError) as exc:
        raise ValueError("A valid session ID is required.") from exc
    if parsed.int == 0:
        raise ValueError("A valid session ID is required.")
    _local.session_id = str(parsed)

def get_session_id() -> str | None:
    return getattr(_local, "session_id", None)
