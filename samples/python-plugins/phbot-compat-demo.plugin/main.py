import sys

import phbot_compat as phBot


def joined_game():
    character = phBot.get_character_data()
    skills = phBot.get_skills()
    if character:
        phBot.log("Character:", character.get("characterName"))
    if skills is not None:
        phBot.log("Learned skills:", len(skills))


def left_game():
    phBot.log("Character session ended.")


def handle_event(event):
    phBot.log("xBot event:", event.get("eventName", "unknown"))


if __name__ == "__main__":
    phBot.run_plugin(sys.modules[__name__])
