# phBot compatibility API

xBot provides a conservative Python compatibility module for migrating suitable phBot plugins. It is a compatibility surface, not a full phBot emulator. Import it as `phBot` when adapting existing source:

```python
import phbot_compat as phBot

def handle_event(event):
    if event.get("eventName") == "character.session.changed":
        character = phBot.get_character_data()
        if character:
            phBot.log("Character:", character.get("characterName"))

if __name__ == "__main__":
    phBot.run_plugin(__import__(__name__))
```

## Supported API 1.0

| API | xBot behavior | Required permission |
|---|---|---|
| `log(message)` | Writes a diagnostic to worker stderr. | None |
| `get_version()` | Returns the xBot compatibility version string. | None |
| `get_character_data()` | Returns the current verified session's character snapshot, or `None` when unavailable. | `character.read` |
| `get_skills()` | Returns the learned-skill list for the current verified session, or `None` when unavailable. | `skills.read` |
| `get_inventory()` | Returns an inventory snapshot with capacity, empty slots, and observed items, or `None` when unavailable. | `inventory.read` |\n| `get_inventory_items()` / `find_item(name)` | Lists observed items or finds one by display/server name. | `inventory.read` |\n| `get_empty_inventory_slots()` | Returns the observed empty-slot count. | `inventory.read` |
| `get_party()` / `get_party_members()` | Returns the current party member list, or `None` when unavailable. | `party.read` |\n| `get_party_leader()` / `find_party_member(name)` | Finds the leader or a named member in the observed party. | `party.read` |
| `get_pets()` | Returns observed pet states, or `None` when unavailable. | `pets.read` |\n| `get_summoned_pets()` / `get_pet_by_type(type)` / `get_mount()` | Filters currently summoned pets or finds a pet by kind/mount state. | `pets.read` |
| `run_plugin(module)` | Runs the module using xBot events and maps verified login transitions to optional `joined_game()` / `left_game()` hooks. | Depends on APIs used |

The current callback's verified process-session ID is scoped to that callback thread. Character and skill reads use xBot's permission-checked host capability broker; the compatibility module does not scrape process memory or read game files.

## Intentionally unsupported APIs

The following common game-control APIs are not implemented yet: `inject_joymax`, `move_to`, `use_skill`, and `get_position`. Calls raise `CompatibilityError` rather than silently pretending to work. No packet injection, game command, process-memory access, or anti-cheat circumvention is performed.

Inventory, party, and pet read capabilities now have session-scoped host contracts and permission-checked Python reads. They return `None` when a verified adapter has not published a snapshot. The current Silkroad 1.611 adapter does not yet provide these three live snapshots. Inventory mutation, party commands, pet commands, movement, combat, chat interception, timers, and the wider phBot callback surface remain unsupported.

## Migration guidance

1. Keep the plugin's business logic and event handlers where possible.
2. Replace `import phBot` with `import phbot_compat as phBot`.
3. Add `run_plugin(module)` as the worker entry point.
4. Request `character.read` and/or `skills.read` in `plugin.json` when those read APIs are used; users must approve each permission in xBot.
5. Review every unsupported API and replace it only when xBot exposes an equivalent documented capability.

The compatibility API is versioned independently in its documentation and is not a promise that arbitrary phBot plugins can run unchanged.
