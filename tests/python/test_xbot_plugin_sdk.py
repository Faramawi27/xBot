from __future__ import annotations

import json
import os
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import unittest
import uuid


REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
SDK_DIRECTORY = REPOSITORY_ROOT / "python"


def encode_frame(message: dict) -> bytes:
    payload = json.dumps(message, separators=(",", ":")).encode("utf-8")
    return struct.pack(">I", len(payload)) + payload


def read_exact(stream, size: int) -> bytes:
    data = bytearray()
    while len(data) < size:
        chunk = stream.read(size - len(data))
        if not chunk:
            raise EOFError("worker closed IPC stream early")
        data.extend(chunk)
    return bytes(data)


def read_frame(stream) -> dict:
    size = struct.unpack(">I", read_exact(stream, 4))[0]
    return json.loads(read_exact(stream, size).decode("utf-8"))


class PythonWorkerSdkTests(unittest.TestCase):
    def start_worker(self, script: str, plugin_id: str = "sample.test"):
        temporary = tempfile.TemporaryDirectory()
        plugin_directory = Path(temporary.name)
        entry_point = plugin_directory / "main.py"
        entry_point.write_text(script, encoding="utf-8")
        environment = os.environ.copy()
        environment["XBOT_PLUGIN_ID"] = plugin_id
        environment["PYTHONPATH"] = str(SDK_DIRECTORY) + os.pathsep + environment.get("PYTHONPATH", "")
        process = subprocess.Popen(
            [sys.executable, "-u", str(entry_point)],
            cwd=plugin_directory,
            env=environment,
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
        )
        self.addCleanup(temporary.cleanup)
        self.addCleanup(lambda: process.poll() is None and process.kill())
        return process

    def test_worker_sends_ready_and_receives_event_then_shutdown(self):
        with tempfile.TemporaryDirectory() as directory:
            marker = Path(directory) / "event.json"
            script = (
                "import json\n"
                "from pathlib import Path\n"
                "from xbot_plugin_sdk import run\n"
                f"marker = Path({str(marker)!r})\n"
                "def on_event(event):\n"
                "    marker.write_text(json.dumps(event), encoding='utf-8')\n"
                "run(on_event=on_event)\n"
            )
            process = self.start_worker(script)
            ready = read_frame(process.stdout)
            self.assertEqual("ready", ready["MessageType"])
            self.assertEqual("sample.test", ready["PluginId"])

            event_payload = {
                "eventId": str(uuid.uuid4()),
                "eventName": "character.session.changed",
                "contractVersion": 1,
                "sessionId": str(uuid.uuid4()),
                "data": {"Snapshot": {"CharacterName": "TestCharacter"}},
            }
            process.stdin.write(encode_frame({
                "ProtocolVersion": 1,
                "MessageType": "event",
                "MessageId": str(uuid.uuid4()),
                "PluginId": "sample.test",
                "Payload": event_payload,
            }))
            process.stdin.flush()

            process.stdin.write(encode_frame({
                "ProtocolVersion": 1,
                "MessageType": "shutdown",
                "MessageId": str(uuid.uuid4()),
                "PluginId": "sample.test",
                "Payload": {},
            }))
            process.stdin.flush()
            self.assertEqual(0, process.wait(timeout=5))
            self.assertEqual(event_payload, json.loads(marker.read_text(encoding="utf-8")))

    def test_callback_exception_does_not_terminate_worker(self):
        process = self.start_worker(
            "from xbot_plugin_sdk import run\n"
            "def on_event(event):\n"
            "    raise RuntimeError('callback failed')\n"
            "run(on_event=on_event)\n"
        )
        ready = read_frame(process.stdout)
        self.assertEqual("ready", ready["MessageType"])
        process.stdin.write(encode_frame({
            "ProtocolVersion": 1,
            "MessageType": "event",
            "MessageId": str(uuid.uuid4()),
            "PluginId": "sample.test",
            "Payload": {"eventName": "character.session.changed"},
        }))
        process.stdin.flush()
        process.stdin.write(encode_frame({
            "ProtocolVersion": 1,
            "MessageType": "shutdown",
            "MessageId": str(uuid.uuid4()),
            "PluginId": "sample.test",
            "Payload": {},
        }))
        process.stdin.flush()
        self.assertEqual(0, process.wait(timeout=5))


if __name__ == "__main__":
    unittest.main()
