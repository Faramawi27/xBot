"""Minimal xBot Python plugin worker SDK.

stdout is reserved for length-prefixed UTF-8 JSON IPC frames. Use log() for diagnostics.
"""
from __future__ import annotations

import json
import os
import struct
import sys
import threading
import uuid
from typing import Any, Callable

PROTOCOL_VERSION = 1
MAX_MESSAGE_BYTES = 1024 * 1024
_write_lock = threading.Lock()
_pending_lock = threading.Lock()
_pending: dict[str, tuple[threading.Event, dict[str, Any]]] = {}
_running = False


class PluginRequestError(RuntimeError):
    """Raised when the host rejects or cannot complete a capability request."""

    def __init__(self, code: str, message: str):
        super().__init__(message)
        self.code = code


def log(*values: Any) -> None:
    print(*values, file=sys.stderr, flush=True)


def _write_frame(message: dict[str, Any]) -> None:
    data = json.dumps(message, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    if not data or len(data) > MAX_MESSAGE_BYTES:
        raise ValueError("IPC message size is outside the allowed range.")
    with _write_lock:
        sys.stdout.buffer.write(struct.pack(">I", len(data)))
        sys.stdout.buffer.write(data)
        sys.stdout.buffer.flush()


def request(capability: str, session_id: str | None = None, *, timeout: float = 10.0, arguments: dict[str, Any] | None = None) -> Any:
    """Request a permission-checked capability from xBot.

    Safe to call from an event callback. The SDK dispatches callbacks on a
    separate thread so the IPC reader remains available to receive the response.
    """
    if not _running:
        raise RuntimeError("The xBot worker message loop is not running.")
    if not isinstance(capability, str) or not capability.strip():
        raise ValueError("A capability name is required.")
    parsed_session = None
    if session_id is not None:
        try:
            parsed_session = uuid.UUID(str(session_id))
        except (ValueError, TypeError, AttributeError) as exc:
            raise ValueError("A valid session ID is required.") from exc
        if parsed_session.int == 0:
            raise ValueError("A valid session ID is required.")
    if arguments is not None and (not isinstance(arguments, dict) or {"capability", "sessionId"} & arguments.keys()):
        raise ValueError("Request arguments must be a dictionary without reserved fields.")
    if timeout <= 0:
        raise ValueError("Request timeout must be positive.")

    message_id = str(uuid.uuid4())
    completed = threading.Event()
    result: dict[str, Any] = {}
    with _pending_lock:
        if len(_pending) >= 64:
            raise RuntimeError("Too many outstanding xBot capability requests.")
        _pending[message_id] = (completed, result)

    try:
        payload: dict[str, Any] = {"capability": capability}
        if parsed_session is not None:
            payload["sessionId"] = str(parsed_session)
        if arguments:
            payload.update(arguments)
        _write_frame({
            "ProtocolVersion": PROTOCOL_VERSION,
            "MessageType": "request",
            "MessageId": message_id,
            "PluginId": os.environ.get("XBOT_PLUGIN_ID"),
            "Payload": payload,
        })
        if not completed.wait(timeout):
            raise TimeoutError("The xBot capability request timed out.")
        if "error" in result:
            error = result["error"]
            raise PluginRequestError(str(error.get("code", "REQUEST_FAILED")), str(error.get("message", "Request failed.")))
        return result.get("result")
    finally:
        with _pending_lock:
            _pending.pop(message_id, None)


def publish_panel(
    title: str,
    *,
    description: str | None = None,
    items: list[dict[str, str]] | None = None,
    actions: list[dict[str, str]] | None = None,
    controls: list[dict[str, Any]] | None = None,
    timeout: float = 10.0,
) -> Any:
    """Publish a bounded declarative panel in xBot (requires the ui.panel permission)."""
    panel: dict[str, Any] = {"title": title, "items": items or [], "actions": actions or [], "controls": controls or []}
    if description is not None:
        panel["description"] = description
    return request("ui.publish", timeout=timeout, arguments={"panel": panel})


def _read_exact(size: int) -> bytes | None:
    chunks = bytearray()
    while len(chunks) < size:
        chunk = sys.stdin.buffer.read(size - len(chunks))
        if not chunk:
            if not chunks:
                return None
            raise EOFError("IPC frame ended unexpectedly.")
        chunks.extend(chunk)
    return bytes(chunks)


def _read_frame() -> dict[str, Any] | None:
    header = _read_exact(4)
    if header is None:
        return None
    size = struct.unpack(">I", header)[0]
    if size <= 0 or size > MAX_MESSAGE_BYTES:
        raise ValueError("IPC frame length is outside the allowed range.")
    payload = _read_exact(size)
    if payload is None:
        raise EOFError("IPC frame payload ended unexpectedly.")
    message = json.loads(payload.decode("utf-8"))
    if not isinstance(message, dict):
        raise ValueError("IPC envelope must be a JSON object.")
    if message.get("ProtocolVersion") != PROTOCOL_VERSION:
        raise ValueError("Unsupported xBot IPC protocol version.")
    if message.get("PluginId") != os.environ.get("XBOT_PLUGIN_ID"):
        raise ValueError("IPC plugin identity mismatch.")
    if message.get("MessageType") not in {"event", "response", "error", "shutdown"}:
        raise ValueError("Unsupported host message type.")
    if not isinstance(message.get("MessageId"), str):
        raise ValueError("IPC message ID is missing.")
    return message


def run(on_event: Callable[[dict[str, Any]], None] | None = None) -> None:
    """Send ready, then dispatch events and correlate capability responses."""
    global _running
    plugin_id = os.environ.get("XBOT_PLUGIN_ID")
    if not plugin_id:
        raise RuntimeError("XBOT_PLUGIN_ID was not supplied by the host.")
    if _running:
        raise RuntimeError("The xBot worker loop is already running.")
    _running = True

    _write_frame({
        "ProtocolVersion": PROTOCOL_VERSION,
        "MessageType": "ready",
        "MessageId": str(uuid.uuid4()),
        "PluginId": plugin_id,
        "Payload": {"state": "ready"},
    })

    try:
        while True:
            message = _read_frame()
            if message is None:
                return
            message_type = message["MessageType"]
            if message_type == "shutdown":
                return
            if message_type in {"response", "error"}:
                with _pending_lock:
                    pending = _pending.get(message["MessageId"])
                if pending is not None:
                    completed, result = pending
                    payload = message.get("Payload")
                    if isinstance(payload, dict):
                        if message_type == "error" or payload.get("ok") is False:
                            result["error"] = payload.get("error", {"code": "REQUEST_FAILED", "message": "Request failed."})
                        else:
                            result["result"] = payload.get("result")
                    else:
                        result["error"] = {"code": "INVALID_RESPONSE", "message": "The host response was invalid."}
                    completed.set()
                continue
            payload = message.get("Payload")
            if message_type == "event" and on_event is not None and isinstance(payload, dict):
                def invoke(event_payload: dict[str, Any]) -> None:
                    try:
                        on_event(event_payload)
                    except Exception as exc:
                        log("Plugin event callback failed:", type(exc).__name__)
                threading.Thread(target=invoke, args=(payload,), daemon=True).start()
    finally:
        _running = False
        with _pending_lock:
            outstanding = list(_pending.values())
            _pending.clear()
        for completed, result in outstanding:
            result["error"] = {"code": "WORKER_STOPPED", "message": "The xBot worker stopped."}
            completed.set()
