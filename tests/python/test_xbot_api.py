from __future__ import annotations

import sys
import unittest
from pathlib import Path
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "python"))

import xbot
from xbot import inventory, party, pets


class XBotApiTests(unittest.TestCase):
    def setUp(self):
        xbot.set_session_id(None)

    def test_inventory_helpers_use_session_scoped_capability(self):
        session = "a13c5b0e-7c2f-4d80-9c2e-0e7b6a8f9123"
        xbot.set_session_id(session)
        snapshot = {"emptySlots": 4, "items": [
            {"name": "Wolf Scroll", "serverName": "ITEM_ETC_PET_WOLF"},
            {"name": "Potion"},
        ]}
        with patch("xbot.inventory.request", return_value=snapshot) as request:
            self.assertEqual(4, inventory.get_empty_slots())
            self.assertEqual("Wolf Scroll", inventory.find_item("item_etc_pet_wolf")["name"])
            self.assertEqual(2, len(inventory.get_items()))
        self.assertEqual(3, request.call_count)
        request.assert_called_with("inventory.get_current", session)

    def test_party_helpers_find_leader_and_member(self):
        session = "a13c5b0e-7c2f-4d80-9c2e-0e7b6a8f9123"
        members = [{"name": "Leader", "isLeader": True}, {"name": "Friend"}]
        with patch("xbot.party.request", return_value={"members": members}):
            xbot.set_session_id(session)
            self.assertEqual("Leader", party.get_leader()["name"])
            self.assertEqual("Friend", party.find_member("friend")["name"])

    def test_pet_helpers_filter_summoned_and_find_mount(self):
        session = "a13c5b0e-7c2f-4d80-9c2e-0e7b6a8f9123"
        snapshot = {"pets": [
            {"name": "Stored pet", "kind": "Fellow", "isSummoned": False},
            {"name": "Horse", "kind": "Mount", "isSummoned": True},
            {"name": "Grab pet", "kind": "Pickup", "isSummoned": True},
        ]}
        with patch("xbot.pets.request", return_value=snapshot):
            xbot.set_session_id(session)
            self.assertEqual(2, len(pets.get_summoned()))
            self.assertEqual("Horse", pets.get_mount()["name"])
            self.assertEqual("Grab pet", pets.get_by_type("pickup")["name"])

    def test_session_context_is_thread_local_and_validated(self):
        xbot.set_session_id("a13c5b0e-7c2f-4d80-9c2e-0e7b6a8f9123")
        import threading\n        observed = []\n        worker = threading.Thread(target=lambda: observed.append(xbot.get_session_id()))\n        worker.start()\n        worker.join(timeout=2)\n        self.assertEqual([None], observed)
        self.assertEqual("a13c5b0e-7c2f-4d80-9c2e-0e7b6a8f9123", xbot.get_session_id())
        with self.assertRaises(ValueError):
            xbot.set_session_id("not-a-guid")


if __name__ == "__main__":
    unittest.main()
