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

            deadline = __import__("time").monotonic() + 5
            observed_event = None
            while __import__("time").monotonic() < deadline:
                try:
                    observed_event = json.loads(marker.read_text(encoding="utf-8"))
                    break
                except (FileNotFoundError, json.JSONDecodeError):
                    __import__("time").sleep(0.01)
            self.assertEqual(event_payload, observed_event)

            process.stdin.write(encode_frame({
                "ProtocolVersion": 1,
                "MessageType": "shutdown",
                "MessageId": str(uuid.uuid4()),
                "PluginId": "sample.test",
                "Payload": {},
            }))
            process.stdin.flush()
            self.assertEqual(0, process.wait(timeout=5))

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


    def test_callback_can_request_permission_checked_host_capability(self):
        with tempfile.TemporaryDirectory() as directory:
            marker = Path(directory) / "result.json"
            session_id = str(uuid.uuid4())
            script = (
                "import json\n"
                "from pathlib import Path\n"
                "from xbot_plugin_sdk import run, request\n"
                f"marker = Path({str(marker)!r})\n"
                "def on_event(event):\n"
                "    result = request('character.get_current', event['sessionId'], timeout=5)\n"
                "    marker.write_text(json.dumps(result), encoding='utf-8')\n"
                "run(on_event=on_event)\n"
            )
            process = self.start_worker(script)
            ready = read_frame(process.stdout)
            self.assertEqual("ready", ready["MessageType"])

            process.stdin.write(encode_frame({
                "ProtocolVersion": 1,
                "MessageType": "event",
                "MessageId": str(uuid.uuid4()),
                "PluginId": "sample.test",
                "Payload": {"eventName": "character.session.changed", "sessionId": session_id},
            }))
            process.stdin.flush()

            request_message = read_frame(process.stdout)
            self.assertEqual("request", request_message["MessageType"])
            self.assertEqual("character.get_current", request_message["Payload"]["capability"])
            process.stdin.write(encode_frame({
                "ProtocolVersion": 1,
                "MessageType": "response",
                "MessageId": request_message["MessageId"],
                "PluginId": "sample.test",
                "Payload": {"ok": True, "result": {"characterName": "TestCharacter"}},
            }))
            process.stdin.flush()

            deadline = __import__("time").monotonic() + 5
            observed_result = None
            while __import__("time").monotonic() < deadline:
                try:
                    observed_result = json.loads(marker.read_text(encoding="utf-8"))
                    break
                except (FileNotFoundError, json.JSONDecodeError):
                    __import__("time").sleep(0.01)
            self.assertEqual({"characterName": "TestCharacter"}, observed_result)

            process.stdin.write(encode_frame({
                "ProtocolVersion": 1,
                "MessageType": "shutdown",
                "MessageId": str(uuid.uuid4()),
                "PluginId": "sample.test",
                "Payload": {},
            }))
            process.stdin.flush()
            self.assertEqual(0, process.wait(timeout=5))


    def test_plugin_can_publish_read_only_panel_without_game_session(self):
        with tempfile.TemporaryDirectory() as directory:
            marker = Path(directory) / "panel-result.json"
            script = (
                "import json\n"
                "from pathlib import Path\n"
                "from xbot_plugin_sdk import run, publish_panel\n"
                f"marker = Path({str(marker)!r})\n"
                "def on_event(event):\n"
                "    if event.get('eventName') == 'plugin.ui.action':\n"
                "        marker.write_text(json.dumps({'actionId': event.get('actionId')}), encoding='utf-8')\n"
                "        return\n"
                "    result = publish_panel('Plugin status', description='Worker ready', "
                "items=[{'label': 'Mode', 'value': 'Monitoring'}], actions=[{'id': 'refresh', 'label': 'Refresh'}], controls=[{'id': 'enabled', 'label': 'Enabled', 'type': 'toggle', 'value': 'true'}, {'id': 'mode', 'label': 'Mode', 'type': 'select', 'value': 'Safe', 'options': ['Safe', 'Fast']}], timeout=5)\n"
                "    marker.write_text(json.dumps(result), encoding='utf-8')\n"
                "run(on_event=on_event)\n"
            )
            process = self.start_worker(script)
            ready = read_frame(process.stdout)
            self.assertEqual("ready", ready["MessageType"])
            process.stdin.write(encode_frame({
                "ProtocolVersion": 1,
                "MessageType": "event",
                "MessageId": str(uuid.uuid4()),
                "PluginId": "sample.test",
                "Payload": {"eventName": "test.panel"},
            }))
            process.stdin.flush()

            request_message = read_frame(process.stdout)
            self.assertEqual("request", request_message["MessageType"])
            self.assertEqual("ui.publish", request_message["Payload"]["capability"])
            self.assertNotIn("sessionId", request_message["Payload"])
            self.assertEqual("Plugin status", request_message["Payload"]["panel"]["title"])
            self.assertEqual("refresh", request_message["Payload"]["panel"]["actions"][0]["id"])
            process.stdin.write(encode_frame({
                "ProtocolVersion": 1,
                "MessageType": "response",
                "MessageId": request_message["MessageId"],
                "PluginId": "sample.test",
                "Payload": {"ok": True, "result": {"title": "Plugin status", "itemCount": 1, "actionCount": 1, "controlCount": 2}},
            }))
            process.stdin.flush()

            deadline = __import__("time").monotonic() + 5
            observed_result = None
            while __import__("time").monotonic() < deadline:
                try:
                    observed_result = json.loads(marker.read_text(encoding="utf-8"))
                    break
                except (FileNotFoundError, json.JSONDecodeError):
                    __import__("time").sleep(0.01)
            self.assertEqual({"title": "Plugin status", "itemCount": 1, "actionCount": 1, "controlCount": 2}, observed_result)

            process.stdin.write(encode_frame({
                "ProtocolVersion": 1,
                "MessageType": "event",
                "MessageId": str(uuid.uuid4()),
                "PluginId": "sample.test",
                "Payload": {"eventName": "plugin.ui.action", "actionId": "refresh"},
            }))
            process.stdin.flush()
            deadline = __import__("time").monotonic() + 5
            observed_action = None
            while __import__("time").monotonic() < deadline:
                try:
                    observed_action = json.loads(marker.read_text(encoding="utf-8"))
                    if observed_action.get("actionId") == "refresh":
                        break
                except (FileNotFoundError, json.JSONDecodeError):
                    __import__("time").sleep(0.01)
            self.assertEqual({"actionId": "refresh"}, observed_action)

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
