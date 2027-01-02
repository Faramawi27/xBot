"""Minimal xBot Python plugin worker SDK.

The worker protocol uses 4-byte big-endian length-prefixed UTF-8 JSON frames.
stdout is reserved for protocol frames; use log() for stderr diagnostics.
"""
from __future__ import annotations

import json
import os
import struct
import sys
import uuid
from typing import Any, Callable

PROTOCOL_VERSION = 1
MAX_MESSAGE_BYTES = 1024 * 1024


def log(*values: Any) -> None:
    print(*values, file=sys.stderr, flush=True)


def _write_frame(message: dict[str, Any]) -> None:
    data = json.dumps(message, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    if not data or len(data) > MAX_MESSAGE_BYTES:
        raise ValueError("IPC message size is outside the allowed range.")
    sys.stdout.buffer.write(struct.pack(">I", len(data)))
    sys.stdout.buffer.write(data)
    sys.stdout.buffer.flush()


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
    if message.get("MessageType") not in {"event", "request", "shutdown"}:
        raise ValueError("Unsupported host message type.")
    if not isinstance(message.get("MessageId"), str):
        raise ValueError("IPC message ID is missing.")
    return message


def run(
    on_event: Callable[[dict[str, Any]], None] | None = None,
) -> None:
    """Send the ready handshake, then process host events and shutdown messages."""
    plugin_id = os.environ.get("XBOT_PLUGIN_ID")
    if not plugin_id:
        raise RuntimeError("XBOT_PLUGIN_ID was not supplied by the host.")

    _write_frame({
        "ProtocolVersion": PROTOCOL_VERSION,
        "MessageType": "ready",
        "MessageId": str(uuid.uuid4()),
        "PluginId": plugin_id,
        "Payload": {"state": "ready"},
    })

    while True:
        message = _read_frame()
        if message is None:
            return
        message_type = message["MessageType"]
        payload = message.get("Payload")
        if message_type == "shutdown":
            return
        if message_type == "event" and on_event is not None:
            if isinstance(payload, dict):
                try:
                    on_event(payload)
                except Exception as exc:
                    # A plugin callback failure must not terminate the worker's IPC loop.
                    log("Plugin event callback failed:", type(exc).__name__)
        elif message_type == "request":
            # Host capability requests are intentionally unavailable until the
            # permission-checked request/response broker is implemented.
            log("Received unsupported host request; ignoring it.")
