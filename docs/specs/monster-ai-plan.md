# Monster AI: pursuit, boss actions and claws

Status: implemented; a playtest is open.

Monsters lost a hero who ran or stepped behind a column, and hits cancelled boss attacks. Now they close the gap, bosses finish what they start, and clawed monsters claw. How it works: [monster authoring](../monster-authoring-design.md), [combat system](../combat-system.md#poise-and-hit-reactions).

## Decisions

1. The pursuit dash deals no damage and gets no ground warning.
2. The vampire's dash is a fast flight without a length limit. It passes over low obstacles the hero has to run around.
3. The chain always pulls the hero right up to the Warden, from any distance, and stuns them.
4. Falling Rock is gone. The pillars of the Warden's room block the chain instead.
5. A boss finishes every action it starts. A broken poise bar or a parry staggers it afterwards.
6. Clawed monsters slash, with a claw effect whose direction changes from swing to swing. The zombie swipes without marks and bites. Every bite shows short streaks that snap together from both sides. Ants and spiders close two curved pincers instead.

Golem, cube, troll and zombie stay slow: being outrun is what they are. Golem and cube lob over cover instead.

## Who gets what

| Monster | Change |
| --- | --- |
| Vampire Overlord | Flying pursuit in both phases, own distance band (2.5 / 4.5 / 7 m), Mist Step in both phases within 3 m and possibly behind the hero, a poise bar |
| Werewolf, succubus, wraith, Medusa | Pursuit from 7 to 9 m or out of sight |
| Orc warrior, zealot, kobold, skeleton warrior, gargoyle, ghoul | Pursuit, and a lunge of 2.5 m from just beyond their normal reach |
| Black ant, giant rat, giant spider | Pursuit, and rushes from up to 1.5 m farther |
| Demon, Minotaur, Warden | Pursuit only out of sight; the Minotaur bellows only at a hero in sight |
| Troll | A second blow, a sweep with a 2.5 m step |
| Werewolf, ghoul, gargoyle, imp, zombie | Slash clips instead of punches; the werewolf has a one-handed swipe, a two-handed rake with crossed marks, and a grab and bite; the zombie bites too |

## Measured

45 s per case in the combat arena.

| | Before | After |
| --- | --- | --- |
| Monsters and phases, of 27, that never attack a hero circling a pillar | 22 | 2 (troll; the snake, which slept through the probe) |
| Gatekeeper staggers under hits without a pause | 6 to 8, 20 to 26% of the time | 3 to 5, 10 to 16% |
| Gatekeeper actions cancelled by hits | several per fight | none |
| Distance to the Warden after a chain from 12.5 m | 6.4 m | 1.8 m |

Fewer staggers needed more than the new rule: gatekeeper poise is 20 hits, up from 8 (`POISE` in `params.py`).

## Open

- **Difficulty.** Everything here makes monsters land more. Threat levels follow the measurement, so floors may hold fewer of them; the feel needs a playtest.
- **The vampire's first flight** may start a moment late, because the air flow field is built on demand.
