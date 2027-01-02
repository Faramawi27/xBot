"""Conservative phBot-style compatibility helpers for xBot Python plugins.

Only read-only APIs explicitly backed by xBot capabilities are implemented.
Game-command, packet, process, and unrestricted filesystem APIs are intentionally
not emulated. Import this module as `phBot` in migrated plugins where practical.
"""
from __future__ import annotations

import threading
from types import ModuleType
from typing import Any, Callable

from xbot_plugin_sdk import PluginRequestError, log as _xbot_log, request, run

_context = threading.local()


class CompatibilityError(RuntimeError):
    """A phBot-style API is unavailable or requires an unsupported capability."""


def log(message: Any) -> None:
    """Write a plugin diagnostic to the worker's stderr channel."""
    _xbot_log(message)


def get_version() -> str:
    """Return the host and compatibility-layer version string."""
    return "xBot phBot-compat/1.0"


def set_session_id(session_id: str | None) -> None:
    """Set the verified xBot process-session ID for the current callback thread."""
    _context.session_id = session_id


def get_session_id() -> str | None:
    return getattr(_context, "session_id", None)


def _read(capability: str) -> Any:
    session_id = get_session_id()
    if not session_id:
        return None
    try:
        return request(capability, session_id)
    except (PluginRequestError, TimeoutError) as exc:
        _xbot_log("phBot compatibility read unavailable:", capability, getattr(exc, "code", type(exc).__name__))
        return None


def get_character_data() -> dict[str, Any] | None:
    """Return the current character snapshot, or None when not available/approved."""
    result = _read("character.get_current")
    return result if isinstance(result, dict) else None


def get_skills() -> list[dict[str, Any]] | None:
    """Return learned skills for the current character, or None when unavailable."""
    result = _read("skills.get_current")
    if not isinstance(result, dict):
        return None
    skills = result.get("skills")
    return skills if isinstance(skills, list) else None


def get_inventory() -> dict[str, Any] | None:
    """Return the current inventory snapshot when telemetry is available and approved."""
    result = _read("inventory.get_current")
    return result if isinstance(result, dict) else None


def get_party() -> list[dict[str, Any]] | None:
    """Return current party members when telemetry is available and approved."""
    result = _read("party.get_current")
    if not isinstance(result, dict):
        return None
    members = result.get("members")
    return members if isinstance(members, list) else None


def get_pets() -> dict[str, Any] | None:
    """Return currently observed pet states when telemetry is available and approved."""
    result = _read("pets.get_current")
    return result if isinstance(result, dict) else None



def get_inventory_items() -> list[dict[str, Any]] | None:
    """Return observed inventory item records, or None when unavailable."""
    snapshot = get_inventory()
    if snapshot is None:
        return None
    items = snapshot.get("items")
    return items if isinstance(items, list) else None


def find_item(name: str) -> dict[str, Any] | None:
    """Find the first item by case-insensitive display or server name."""
    if not isinstance(name, str) or not name.strip():
        return None
    items = get_inventory_items()
    if items is None:
        return None
    target = name.strip().casefold()
    return next((item for item in items if isinstance(item, dict) and
                 target in (str(item.get("name", "")).casefold(),
                            str(item.get("serverName", "")).casefold())), None)


def get_empty_inventory_slots() -> int | None:
    """Return the observed number of empty inventory slots."""
    snapshot = get_inventory()
    value = snapshot.get("emptySlots") if snapshot is not None else None
    return value if isinstance(value, int) and not isinstance(value, bool) else None


def get_party_members() -> list[dict[str, Any]] | None:
    return get_party()


def get_party_leader() -> dict[str, Any] | None:
    members = get_party_members()
    if members is None:
        return None
    return next((member for member in members if isinstance(member, dict) and
                 member.get("isLeader") is True), None)


def find_party_member(name: str) -> dict[str, Any] | None:
    if not isinstance(name, str) or not name.strip():
        return None
    members = get_party_members()
    if members is None:
        return None
    target = name.strip().casefold()
    return next((member for member in members if isinstance(member, dict) and
                 str(member.get("name", "")).casefold() == target), None)


def get_summoned_pets() -> list[dict[str, Any]] | None:
    snapshot = get_pets()
    if snapshot is None:
        return None
    pets = snapshot.get("pets")
    return [pet for pet in pets if isinstance(pet, dict) and pet.get("isSummoned") is True] if isinstance(pets, list) else None


def get_pet_by_type(pet_type: str) -> dict[str, Any] | None:
    if not isinstance(pet_type, str) or not pet_type.strip():
        return None
    pets = get_summoned_pets()
    if pets is None:
        return None
    target = pet_type.strip().casefold()
    return next((pet for pet in pets if str(pet.get("kind", "")).casefold() == target), None)


def get_mount() -> dict[str, Any] | None:
    pets = get_summoned_pets()
    if pets is None:
        return None
    return next((pet for pet in pets if pet.get("isMounted") is True or
                 str(pet.get("kind", "")).casefold() == "mount"), None)


def _unsupported(name: str) -> None:
    raise CompatibilityError(
        f"phBot API '{name}' is not implemented by xBot compatibility API 1.0. "
        "No game command, packet injection, or process-memory operation was performed."
    )


def inject_joymax(*args: Any, **kwargs: Any) -> None:
    _unsupported("inject_joymax")


def move_to(*args: Any, **kwargs: Any) -> None:
    _unsupported("move_to")


def use_skill(*args: Any, **kwargs: Any) -> None:
    _unsupported("use_skill")


def get_position(*args: Any, **kwargs: Any) -> None:
    _unsupported("get_position")


def run_plugin(plugin: ModuleType | Any) -> None:
    """Run a migrated module using safe lifecycle hooks.

    Supported optional hooks: joined_game(), left_game(), handle_event(event).
    Raw xBot events are always delivered to handle_event when present.
    """
    if plugin is None:
        raise TypeError("A plugin module or object is required.")

    def dispatch(event: dict[str, Any]) -> None:
        session_id = event.get("sessionId")
        set_session_id(session_id if isinstance(session_id, str) else None)
        event_name = event.get("eventName", "")
        data = event.get("data")
        if event_name == "character.session.changed" and isinstance(data, dict):
            snapshot = data.get("Snapshot", data.get("snapshot", data))
            if isinstance(snapshot, dict):
                state = snapshot.get("LoginState", snapshot.get("loginState"))
                if state == "LoggedIn":
                    hook = getattr(plugin, "joined_game", None)
                    if callable(hook):
                        hook()
                elif state == "NotLoggedIn":
                    hook = getattr(plugin, "left_game", None)
                    if callable(hook):
                        hook()
        hook = getattr(plugin, "handle_event", None)
        if callable(hook):
            hook(event)

    run(on_event=dispatch)
