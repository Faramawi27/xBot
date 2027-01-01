# phBot Attack Feature Reference for xBot

This document records the user-provided phBot guide text as behavioral requirements for an independently implemented xBot feature set. It is a reference specification, not a claim of feature parity or runtime support.

## Attack

- Maintain an ordered list of attack skills; exclude passive and imbue skills from the ordinary attack-skill picker.
- Support skill assignments by monster type, with a general fallback. Optional progressive fallback descends one type at a time (for example Giant -> Champion -> General).
- Support Imbue for compatible character/build types.
- Support casting skills in configured order, resetting the sequence on a newly selected monster when enabled.
- Configurable policies: kill-steal targeting, do-not-attack mode, party-member protection (optionally restricted to a named member), lower monster-type priority, DOT count before switching targets, and lower-skill fallback.
- Advanced options described by the reference: slower attack mode, lag-resilient mode, nearby unique/titan selection while not botting, and movement/teleport skills.

## Buffs

- Maintain buffs across weapon sets and plan required weapon switches.
- Optional buff refresh while attacking.
- Optional Devil's Spirit / Angel's Spirit and Mirror Reflect use.
- Emergency buff triggers based on HP threshold, MP threshold, and number of attacking monsters.
- Optional Force Cure for supported Chinese builds.
- Optional refresh of all secondary-weapon buffs when any one expires.

## Party Buffs

- Assign party buffs to selected player names.
- Configure maximum travel radius and optional return to training-area center.
- The guide describes an unsafe/broad option that buffs all nearby players regardless of party/list; xBot should keep any such behavior disabled by default and require an explicit opt-in if ever implemented.
- Support start/stop conditions based on nearby named players.

## Resurrect

- Maintain a revive allow-list or revive all party members.
- Prefer group resurrection when multiple party members are dead; otherwise use single-target resurrection.
- Configure radius, retry delay, maximum attempts, automatic acceptance, and party-only acceptance.
- Resurrection requires the relevant skill to be configured in the buff/skill system.

## Healing

- Heal an individual party member below an HP percentage.
- Group-heal based on average party HP percentage.
- Self-heal below an HP percentage.
- Maintain a configurable healing-skill list.

## Lure

- Support bounded walk-out-and-return luring with configurable waits and a configured lure skill (commonly Howling Shout).
- Support recorded/scripted paths with skill-cast markers.
- Optional suppression of buffs until the lure script finishes.
- Stop conditions include dead party-member count, party giant count, total monster count in the training area, and party members being away from the training area.
- If luring character should not fight, enable the Attack do-not-attack policy.

## Attack Log

- Record player identities that attacked or killed the character, subject to available and verified client telemetry.

## Implementation order

1. Attack policy and typed skill selection/fallback (pure domain logic + unit tests).
2. Ordered skill rotation and per-target reset behavior.
3. Party protection and lower-monster priority decisions.
4. Buff scheduling and emergency triggers.
5. Party buff assignment and safety/range rules.
6. Healing and resurrection decision engines.
7. Lure planning and stop-condition engine.
8. UI wiring and persistence, then supported client-adapter integration.

## Integration boundary

All decisions must consume verified telemetry and produce explicit action intents. Do not send game commands until a supported client adapter and its allowed command contract are implemented and tested. No anti-cheat bypass, stealth/evasion, exploit, or unauthorized packet injection is in scope.
