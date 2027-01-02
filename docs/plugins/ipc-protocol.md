# xBot plugin worker IPC protocol

## Scope

This document defines the first bounded message-envelope contract between the xBot host and a future isolated Python worker. It does not launch Python, provide a transport, or claim that plugins are sandboxed.

## Envelope

Each message uses these fields:

| Field | Meaning |
|---|---|
| `ProtocolVersion` | IPC protocol version; currently `1`. |
| `MessageType` | One of the stable message types below. |
| `MessageId` | Unique non-empty GUID for this message. |
| `PluginId` | Plugin identity assigned by the host. |
| `Payload` | Opaque JSON object, array, or null; validated by the handler for its message type. |

Supported message types:

- `hello` — worker handshake request.
- `ready` — worker reports that initialization completed.
- `event` — host delivers an approved event.
- `request` — worker requests a host capability operation.
- `response` — host or worker replies to a request.
- `error` — safe protocol/runtime error response.
- `shutdown` — host requests worker shutdown.

## Current codec guarantees

- Strict property names and rejection of unknown envelope fields.
- Exact protocol version and message-type allowlist.
- Non-empty message ID and bounded plugin ID.
- Payload must be a JSON object, array, or null.
- Maximum encoded message size is 1 MiB; JSON nesting depth is limited to 16.
- No plugin code is executed by the codec.

## Stream framing foundation

The application now includes a length-prefixed stream framing primitive. Each frame starts with a 4-byte big-endian signed length followed by exactly that many JSON bytes. The reader rejects zero, negative, and over-1-MiB lengths, detects truncated headers/payloads, supports clean end-of-stream, and propagates cancellation. The writer enforces the same bounds and flushes after each frame. The framing primitive is transport-agnostic and does not create or authenticate a pipe/socket.

## Required next transport layer

The host/worker transport must add request/response correlation, handshake timeout, bounded queues, worker exit detection, graceful shutdown followed by forced termination, and cancellation. It must authenticate the worker connection to the expected plugin instance and must not accept a plugin ID supplied by an untrusted worker as proof of identity. It must authenticate the worker connection to the expected plugin instance and must not accept a plugin ID supplied by an untrusted worker as proof of identity.

## Security boundary

A separate operating-system process is isolation from the WPF process, not by itself a complete sandbox. The future worker must run with least privilege and a restricted working directory/environment. The host must expose only approved capability requests over IPC; it must never pass raw process handles, arbitrary filesystem access, unrestricted network access, or direct game-memory/packet operations to plugins. No anti-cheat bypass or stealth mechanism is part of this protocol.
