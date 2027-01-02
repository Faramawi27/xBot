from __future__ import annotations

import sys
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPOSITORY_ROOT / "python"))

import phbot_compat as phbot


class PhBotCompatibilityTests(unittest.TestCase):
    def setUp(self):
        phbot.set_session_id(None)

    def test_character_data_uses_current_session_capability(self):
        session_id = "a13c5b0e-7c2f-4d80-9c2e-0e7b6a8f9123"
        phbot.set_session_id(session_id)
        expected = {"characterName": "TestCharacter", "loginState": "LoggedIn"}
        with patch.object(phbot, "request", return_value=expected) as request:
            self.assertEqual(expected, phbot.get_character_data())
        request.assert_called_once_with("character.get_current", session_id)

    def test_skills_returns_only_learned_skill_list(self):
        session_id = "a13c5b0e-7c2f-4d80-9c2e-0e7b6a8f9123"
        phbot.set_session_id(session_id)
        expected = [{"skillId": 10, "level": 3}]
        with patch.object(phbot, "request", return_value={"skills": expected}):
            self.assertEqual(expected, phbot.get_skills())

    def test_read_api_returns_none_without_session_or_permission(self):
        with patch.object(phbot, "request") as request:
            self.assertIsNone(phbot.get_character_data())
            request.assert_not_called()
        phbot.set_session_id("a13c5b0e-7c2f-4d80-9c2e-0e7b6a8f9123")
        with patch.object(phbot, "request", side_effect=phbot.PluginRequestError("PERMISSION_DENIED", "Denied")):
            self.assertIsNone(phbot.get_skills())

    def test_unsupported_game_commands_fail_closed(self):
        for function in (phbot.inject_joymax, phbot.move_to, phbot.use_skill,
                         phbot.get_position):
            with self.subTest(function=function.__name__):
                with self.assertRaises(phbot.CompatibilityError):
                    function()

    def test_inventory_party_and_pets_use_separate_read_capabilities(self):
        phbot.set_session_id("a13c5b0e-7c2f-4d80-9c2e-0e7b6a8f9123")
        inventory = {"capacity": 100, "items": []}
        party = [{"name": "Member", "level": 20}]
        pets = {"pets": [{"uniqueId": 7, "kind": "Pickup"}]}
        with patch.object(phbot, "request", side_effect=[inventory, {"members": party}, pets]) as request:
            self.assertEqual(inventory, phbot.get_inventory())
            self.assertEqual(party, phbot.get_party())
            self.assertEqual(pets, phbot.get_pets())
        self.assertEqual(["inventory.get_current", "party.get_current", "pets.get_current"], [call.args[0] for call in request.call_args_list])

    def test_inventory_helpers_find_items_and_empty_slots(self):
        inventory = {"emptySlots": 12, "items": [
            {"name": "Wolf Summon", "serverName": "ITEM_ETC_PET_WOLF", "slot": 7},
            {"name": "Potion", "serverName": "ITEM_ETC_POTION", "slot": 8},
        ]}
        with patch.object(phbot, "get_inventory", return_value=inventory):
            self.assertEqual(12, phbot.get_empty_inventory_slots())
            self.assertEqual(7, phbot.find_item("item_etc_pet_wolf")["slot"])
            self.assertEqual(2, len(phbot.get_inventory_items()))

    def test_party_helpers_find_leader_and_member(self):
        members = [
            {"name": "Leader", "isLeader": True},
            {"name": "Friend", "isLeader": False},
        ]
        with patch.object(phbot, "get_party_members", return_value=members):
            self.assertEqual("Leader", phbot.get_party_leader()["name"])
            self.assertEqual("Friend", phbot.find_party_member("friend")["name"])

    def test_pet_helpers_filter_summoned_and_find_mount(self):
        pets = {"pets": [
            {"name": "Stored wolf", "kind": "Fellow", "isSummoned": False},
            {"name": "Horse", "kind": "Mount", "isSummoned": True},
            {"name": "Grab pet", "kind": "Pickup", "isSummoned": True},
        ]}
        with patch.object(phbot, "get_pets", return_value=pets):
            self.assertEqual(2, len(phbot.get_summoned_pets()))
            self.assertEqual("Horse", phbot.get_mount()["name"])
            self.assertEqual("Grab pet", phbot.get_pet_by_type("pickup")["name"])

    def test_run_plugin_maps_joined_and_left_game_hooks_and_raw_event(self):
        calls = []
        plugin = SimpleNamespace(
            joined_game=lambda: calls.append("joined"),
            left_game=lambda: calls.append("left"),
            handle_event=lambda event: calls.append(event["eventName"]),
        )
        with patch.object(phbot, "run") as run:
            phbot.run_plugin(plugin)
            dispatch = run.call_args.kwargs["on_event"]
            dispatch({
                "eventName": "character.session.changed",
                "sessionId": "a13c5b0e-7c2f-4d80-9c2e-0e7b6a8f9123",
                "data": {"Snapshot": {"LoginState": "LoggedIn"}},
            })
            dispatch({
                "eventName": "character.session.changed",
                "sessionId": "a13c5b0e-7c2f-4d80-9c2e-0e7b6a8f9123",
                "data": {"Snapshot": {"LoginState": "NotLoggedIn"}},
            })
        self.assertEqual(["joined", "character.session.changed", "left", "character.session.changed"], calls)


if __name__ == "__main__":
    unittest.main()
