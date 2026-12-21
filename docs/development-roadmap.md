# Development roadmap

The priority is a varied, readable and enjoyable first realm (depths 1–5). [Game design](game-design.md) owns the intended experience; [the documentation index](README.md) links current systems and plans. This page separates implemented foundations from acceptance and proposed work, and links each open item to its GitHub issue.

## Existing foundations

- **Dungeon:** six realms over 25 depths (Garrison, Prison, Sewer and Mines of five floors, Cathedral of three, Sanctum of two) with room schedules, headlines and motifs, weighted floor plans and boss plans, room groups with must-traverse members, theme-tagged room types with room-owned doorways and secret doors, locks and key chains, fountains, fog of war and a floor map ([level design](level-design.md), [door access](door-access.md)).
- **Monsters:** casts in every realm ([catalog](monster-catalog/README.md)) with data-driven actions, health phases and signature capabilities (charge, lob, ambush, theft, blink, flight, revive); six gatekeepers (Warden, Minotaur, Gelatinous Cube, Stone Golem, Vampire Overlord, Horned Demon) seal their realm's descent; threat budgets with per-monster floor caps and finite nests ([monster authoring](monster-authoring-design.md)).
- **Combat:** shared action ownership, timed contact, dodge, guard/parry/guard break, poise, threat tiers and telegraphs, attack slots and flanking, knockback in metres ([combat](combat-system.md), [weapon attacks](weapon-attack-system.md)).
- **Traps:** hidden pressure plates fire spikes, darts or fireballs; visible spouts and pendulum blades form gauntlet rooms placed before a few descents per run ([trap gauntlets](level-design.md#trap-gauntlets), [triggers](level-design.md#triggers)).
- **Magic:** four elemental spells on wands and staves (Normal/Magic/Rare crystals across five spell levels), free homing missiles and a character-owned mana pool ([elemental spells](weapon-attack-system.md#elemental-spells)).
- **Items:** Diablo II-style [quality and affixes](stats-and-itemization.md#equipment-quality-affixes-and-enchantment), per-run identification and hidden curses, grouped loot, backpack upgrades from 20 to 25 and 30 slots, quick slots, body armor and helmets worn on the rig, and a [Quartermaster](shops.md) on the first floor of each realm after the Garrison.
- **Interface:** front end, depth card, HUD with a message feed, floor map, run menu (Inventory, Notes, System, and Buy/Sell when trading), death screen and confirmations ([user interface](user-interface.md)).
- **Balance:** the [balance model](balance-model.md) and its simulator derive monster stats, XP, floor budgets and trap damage.
- **Runs:** class selection, saving on floor arrival and exit, and [permadeath](run-lifecycle.md) with a death screen.

These systems exist; they do not establish final pacing, balance or a complete run. Studio exports supply art independently of gameplay definitions: an available model is not a reason to add content before its role and behavior are useful.

## Room variety and furnishing

[Room assembly](level-design.md#room-assembly) builds every room from a room type over shared props, groups and styles, with [reachability](level-design.md#reachability) keeping content out of inaccessible space. Remaining:

- **More variety:** further room types, props, groups and wall/floor styles; authoring work on the existing strategies (see the [authoring guide](../scenes/levels/generators/assembly/README.md)), including the [missing floor-plan props](specs/floor-plan-props.md).
- **Secret entrances:** playtest [room-owned secret doors](door-access.md#generation-and-guaranteed-sources); hidden buttons that reveal them are part of [#160](https://github.com/arabold/rogue-gauntlet/issues/160).
- **Opaque partitions and internal locks:** a room-local sight boundary projected through rotation and placement; internal mechanical locks need guaranteed reachable sources and saved state. Bars and fences stay non-occluding.
- **Sewer crossings:** bridges or stepping stones over impassable pools; flyers already cross water on their own air grid.
- **Trap pacing:** corridor gauntlets, realm hazard pacing and the remaining hazards ([trap plan](specs/trap-hazards-plan.md), [#159](https://github.com/arabold/rogue-gauntlet/issues/159)); switches, puzzles and switch-opened doors ([triggers plan](specs/triggers-plan.md), [#160](https://github.com/arabold/rogue-gauntlet/issues/160)).
- **Encounters follow motifs:** packs weighted by a floor's motifs and rooms that prefer certain packs ([pacing plan](specs/realm-content-pacing-plan.md), [#161](https://github.com/arabold/rogue-gauntlet/issues/161)).

<a id="first-three-floor-acceptance"></a>
## First-realm acceptance

Play two contrasting classes across three seeds through the Garrison (depths 1–5) into the first Prison floor's shop, with save/resume and revisits ([#30](https://github.com/arabold/rogue-gauntlet/issues/30)). Tune authored Resources; balance changes go through the [balance model](balance-model.md), and `simulate.py playtest` measures a run against the role targets and floor attrition.

| Depth | Content | Review |
| --- | --- | --- |
| 1 | Rat packs, skeleton pairs and warriors | Wind-ups, group size, supplies |
| 2 | Rat hordes, patrols, sentries and two bone nests | Escape space, nest pacing, doorway congestion |
| 3–4 | Warbands with the mage's healing; plate traps and gauntlets | Focus fire, trap reading, attrition |
| 5 | The Forsaken Warden's three phases | Reachability, guard/recovery openings, Tremor timing, rewards |

Check that pressured or cornered crossbowmen still shoot, retreat never traps or indefinitely disables them, flanking rats stay fair against melee and ranged heroes, and the Warden stays within its clearance. Cleared enemies, nest slots, gatekeeper defeat and claimed rewards must survive reconstruction. Prison, Sewer and Mines monsters and gatekeepers have harness tests but no playtest acceptance yet.

Combat needs the same review: the [combat redesign](specs/combat-redesign-plan.md) is implemented except a guarded walk ([#41](https://github.com/arabold/rogue-gauntlet/issues/41)); the Warden's overhead already breaks guard. Human review at normal speed remains for dash responsiveness and the bent dodge path. The [combat harness](combat-harness.md) hosts the game's debug menu, whose Monsters and Combat tools control AI, defense modes, invulnerability and debug drawing; whole-world hit stop remains a separate pacing decision.

Authoring acceptance also requires creating an inherited monster scene in Godot, adding/removing guard or dodge with explicit references, saving/reopening, and checking two independent instances; [monster authoring](monster-authoring-design.md#create-a-monster-in-godot) owns that workflow. Automated checks support these reviews; real navigation and fun require playtesting.

## Monster roster

The [realm monster roster](specs/realm-monster-roster-plan.md) ([#158](https://github.com/arabold/rogue-gauntlet/issues/158)) plans the rest realm by realm: mostly variants of landed models, rare elites between brutes and gatekeepers, new models for goblins and a werewolf, and larger hordes with a member to focus in the Cathedral and the Sanctum (zealots, fiends, manes, a fire elemental, a brimstone rift), and the capabilities they need (grasp, root, bind, rust, invisibility). It also records an idea for a rare hunter that haunts some runs. Monsters do not open doors yet ([#44](https://github.com/arabold/rogue-gauntlet/issues/44)).

## Dungeon progression

[Dungeon design](dungeon-exploration-design.md) owns realm pools, required routes, composed access and secrets. Realm schedules, floor plans, must-traverse room groups, gatekeeper-sealed descents (a label over the stairs, enforced on every travel path), theme-tagged rooms and room-owned doorways are delivered. Guaranteed locations per floor and a visible gatekeeper seal remain in the [progression plan](specs/level-progression-prototype-plan.md) ([#32](https://github.com/arabold/rogue-gauntlet/issues/32)).

Acceptance must validate actual geometry and access solutions, including loops, locked/closed states, discovery and save/load. Required rooms and routes cannot disappear when optional content does not fit.

## Actions, magic and useful objects

Dedicated weapon inputs, four item quick slots, timed interactions, active defenses and paired hand capabilities are implemented ([actor actions](actor-actions-and-interactions.md)). Wands, staves, scrolls, potions and innate monster abilities invoke the same spell definitions through their own activation owners; area spells use shared area contacts. [Weapon attacks](weapon-attack-system.md#elemental-spells) describes the four-spell crystal roster, targeting and missiles, and the [magic missile plan](specs/magic-missile-plan.md) the darts' finished look ([#162](https://github.com/arabold/rogue-gauntlet/issues/162)).

[Actor and item world effects](world-effects.md) cover authored looks, status looks (frozen, chilled, burning, goo-bound, invisibility), potion, scroll and level-up cues, item auras and glowing weapons. Visual review of final quality, GPU timing and readability at the gameplay camera remains ([#37](https://github.com/arabold/rogue-gauntlet/issues/37)), as does a distinct activation signature for every potion and scroll ([consumable feedback plan](specs/consumable-feedback-plan.md), [#36](https://github.com/arabold/rogue-gauntlet/issues/36)).

[Dark floors and portable lighting](game-design.md#dark-floors-and-portable-lighting-planned) make visibility an equipment choice ([#38](https://github.com/arabold/rogue-gauntlet/issues/38)). The debug darkness switch and six off-hand portable lights exist: without a held light, an unlit dark floor closes sight to a small circle, and a held torch or lamp lights the way on any floor. Seeded dark floors, light supply in loot and shops, fuel and manual ignition remain. Tools ([#48](https://github.com/arabold/rogue-gauntlet/issues/48)), deferred potions ([#47](https://github.com/arabold/rogue-gauntlet/issues/47)) and later itemization ([#46](https://github.com/arabold/rogue-gauntlet/issues/46), [#33](https://github.com/arabold/rogue-gauntlet/issues/33)) should each add an observable choice; model exports alone do not implement them.

## Combat design to revisit

Gaps found while balancing combat, kept here until each gets a decision or an issue.

- **Combat effects:** the [combat effects review](specs/combat-effects-review.md) proposes one rule for every effect a hit carries. Slice 1 (the model, the economy and every spell's level series), slice 2 (one contact payload carrying a stagger or a push, the one push and the punish window) and slice 3 (every attack, spell, trap, potion, food and scroll on one fixed list of effects, with Vulnerable as the one damage bonus) and slice 4 (the list priced, every spell, ward and staff derived, the Mage's builds in parity but the shield Mage) are done; a playtest of the mark's follow-up remains. Slice 5 (spells in crystals that any wielded wand or staff holds, with their art) and slice 6 (resistances on monsters and gear, elemental monster blows) is done.

- **Monster behavior:** the [monster review](specs/monster-review.md) proposes every monster's blows, effects and resistances from what it is, with changes landing beside the combat effects slices.
- **Guards and dodges:** `Orc Spearman`, `Kobold`, `Cultist Zealot`, and `Succubus` dodge (stone `Gargoyle` and `Skeleton Warrior` do not), using rolled reaction delays on both melee wind-ups and incoming projectiles. Note whether the [mark](combat-system.md#facing-and-sneak-attacks) should open guards; for now it leaves them alone.
- **Deferred from the tactical combat rework:**
  - *Gargoyle & Imp flight:* flipping `Navigation.Layer = 1`, `Gravity = 0` awaits dedicated flight/hover clips on both rigs and keeping `gargoyle_statue.tscn` grounded.
  - *Dungeon encounter population & pack diversity pass:* rebalancing [realm-monster-roster-plan.md](specs/realm-monster-roster-plan.md) pack weights so dominant packs don't crowd out other realm monsters.
  - *Hybrid physical/elemental crossbow bolts:* splitting special bolts between armor-checked physical damage and resistance-checked elemental damage.
  - *Balance model coverage gaps:* `scripts/balance/model.py` does not yet price monster `Dodge`, polearm `Reach`, or 2H 3rd-hit combo guard-break/riposte interplay; keep tracking them in harness tests until modeled.
- **Spells on one monster:** `audit` flags aimed spells below half their pack worth on a lone monster once multi-shot fan patterns spread past a single target. Decide whether Fireball needs a change that keeps secondary fan shots from missing a lone target.
- **The Mage past depth 20:** watch class parity for the four-spell crystal roster across late depths and gatekeeper fights in `simulate.py parity` and playtesting.
- **Heavy attack's push:** priced as a push lands, the melee heavy attack is worth less, and the Barbarian sits at the edge of parity at depth 5 (1.10). Watch it when the heavy attack is next tuned.
- **Support spells for melee classes:** a Knight's pool pays for fewer higher-level casts; keep watching how melee classes engage off-hand wands in playtesting.
- **The human factor (2026-12-05):** the model counts wind-up against human reaction time (`REACTION`), so quick tells are avoided less. Its curve rests on about 120 blows of one player's 2026-11-12 to 14 playtests, where speeds changed as well; the rats footwork was fitted to were avoided by spacing, not reaction. Record arena sessions and fit `react`/`spread` per tier from `calibrate`'s wind-up table. A monster's own attacks do not wait out a reaction (decided 2026-12-05): the hero sees it coming, and a random delay would only punish anticipation. The derive prices quick tells in threat (more XP, a bigger share of the floor budget, so fewer of them), not in softer hits, which stay sized to the hero's health. A minimum wind-up for blows meant to be dodged (about 0.4 s) stays open if quick monsters still feel unfair.
- **Opening area spells:** a sneak attack counts for every hit, so an area spell cast on an unaware pack lands half again on each monster it catches first; the model does not price it.
- **The mark's follow-up** (`VULNERABLE["follow"]`, 0.5) is unmeasured: the `mark_follow` scenario's scripted aim reaches 0.84, a player less. Measure it in a playtest with a marking spell; the 2026-12-05 Mage playtest found none.
- **Interrupted monsters are Vulnerable:** an interruption's reel (`HurtBoxComponent.HitRecovery`, 0.3 s, on monsters without poise) counts as a stagger, so a wand's or staff's volley lands its second and third darts half again harder whenever its first interrupts. In the 2026-12-05 playtest 38% of the staff's hits on swarmers landed Vulnerable, about 15% more damage, which the model does not price. Decide whether a reel should count.
- **Aimed spells while retreating:** the hero faces where it moves, and aim assist turns it only for melee (`PlayerAttackController.FindMeleeAimAssistTarget`), so a Mage running from a pack has to turn back toward it to throw a Fireball; in the 2026-12-05 playtest that sent a few the wrong way. Homing darts need no aim. Options: aim assist for aimed spells, a separate aim input, or casting at the monster last struck.
- **Mana fountains:** darts restore mana on hit and the pool regenerates 2% a second (`ATTRIBUTES` `mana_regen`), so the walk between fights refills it, as the economy intends (`MAGIC`); in the 2026-12-05 playtest a mana fountain was never needed. Give the fountain a use regeneration cannot match, or drop the mana kind.
- **Floor difficulty:** a Mage playtest (2026-12-05, depths 1–13, skilled by `calibrate`) felt rather easy: floors cost 25% of the hero's max health on average, none more than 60%, and its health never fell below 27%. The model sees the same drift: at the reference skill ordinary floors cost the classes 36–41% and gatekeeper floors 47–63%, against `ATTRITION`'s 60% and 75%, and a skilled Mage 35% a floor over depths 1–13. The floor budget was last fit in [#154](https://github.com/arabold/rogue-gauntlet/pull/154) (2026-11-27), and the hero has changed since; `simulate.py fit` sizes it again. Overall difficulty stays the user's call, as curses and the variety of potions and scrolls are still unmodeled.
- **Horde density (2026-12-08):** swarmers fall to one or two blows of any class, so the budget buys more of them, while a floor holds at most 20 ordinary monsters and fills its slots with packs worth the budget, and nests release their minions faster up to 32 living monsters a floor ([horde density](balance-model.md#floors-and-gatekeepers)). After a 2026-12-08 playtest felt nests farmable, each keeps 3 alive and releases 5 in all. Playtest it before tuning its dials. Class parity and floor attrition barely moved in the model; area spells gained up to a tenth at depth 5. Watch whether rats and bats still threaten anyone once they die to one blow, and whether 20 monsters plus a nest's horde hold the frame rate.
- **Stagger lock (2026-12-08):** three Orc Warriors broke a Mage's poise three times in five seconds and killed it from 58 health. The hero's poise never grows after a break (`player_poise.tres` has no `BreakGrowth`, which keeps monsters from being chained), and a dodge pressed during a stagger is refused and lasts only the input buffer's 0.2 s, so the last press ran out one frame before the stagger ended. Options: let a dodge pressed during a stagger fire when it ends, give the hero `BreakGrowth`, or a short grace after a stagger in which poise cannot break.
- **Gear requirements:** attribute requirements on weapons, armor and shields (`gear-requirements-plan.md`, Slices 1–3 built) wait on a playtest across off-hand wands, shields, magic robes, bear hoods and two-handers.
- **Ground warnings on plain swings (2026-12-12):** every monster attack used to paint its hit area on the floor, which read as excessive with many monsters about; most action games warn on the ground only where the body cannot show the reach. Plain swings (guardable melee that neither travels nor strikes all around — plus `SuppressWarning` fast beast lunges) now warn through their wind-up alone (`AttackController.WarnsPlainSwings`, off); heavy, unblockable, all-around, charging/pouncing and aimed attacks and spells still warn, and Combat's **Plain swing warnings** turns the old look back on. A 2026-12-12 playtest found it looks and feels better. Still open: the model's `REACTION` assumes every tell is seen, so plain swings may land more often than it counts; measure it in a recorded arena session before re-deriving monsters.
- **Special bolts' effects:** the fire bolt's burn and the frost bolt's chill are not in the bolts' price (`model.bolt_hits` counts hits), and the simulator plays the chill but not the burn.

## Later delivery

- **Architecture cleanup** ([#39](https://github.com/arabold/rogue-gauntlet/issues/39)): item use through one context (consumable and scroll-effect signatures, `ActionManager` slot creation), and a scene autoload for the session-flow scene paths shared with `SceneDebugBootstrap`.
- **Logging** ([#49](https://github.com/arabold/rogue-gauntlet/issues/49)): the player channel, narrator, HUD feed and saved Notes exist ([user interface](user-interface.md#message-feed-and-notes)); Internal/Debug channels replacing the Combat/AI log toggles, settings, command-line switches and JSONL output remain ([logging plan](specs/logging-plan.md)).
- **Shops** ([#165](https://github.com/arabold/rogue-gauntlet/issues/165)): equipment stock beyond tier 1 (deeper shelves sell supplies only), playtesting gold and purchase choices after the Warden, then the [shop room and realm merchants](specs/shop-design.md).
- **Complete run** ([#40](https://github.com/arabold/rogue-gauntlet/issues/40)): a provisional victory at the final depth of the 25-depth, six-realm journey (the descent currently continues past depth 25), and a full playthrough. Restarting a fallen run from depth 1 with its seed is a small addition. Permanent progression remains undecided.
- **UI** ([#163](https://github.com/arabold/rogue-gauntlet/issues/163)): gamepad glyphs, readable item lines, settings and credits, later the touch HUD ([UI plan](specs/ui-system-plan.md)).
- **Audio:** the game has no sound yet; a gameplay [audio system](https://github.com/arabold/rogue-gauntlet/pull/96) is an open pull request.
- **Scale** ([#45](https://github.com/arabold/rogue-gauntlet/issues/45)): [attack slots](combat-system.md#attack-slots) bound simultaneous attackers; establish a readable crowd size and a measured performance budget before increasing density or adding coordinated AI.

Further merchants, group shelter, crafting, hunger and permanent progression are not prerequisites for the current slice. Promote them when a playtested need supports the design pillars. Mark work complete only when its player-facing acceptance is met; keep implementation and test history in code and delivery reports.
