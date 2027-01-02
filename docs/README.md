# Documentation

## Vision and delivery

| Document | Purpose |
| --- | --- |
| [Game Design Document](game-design.md) | Intended player experience, design principles, and open gameplay decisions; not an implementation inventory |
| [Development Roadmap](development-roadmap.md) | Existing foundations, acceptance outcomes and open work, linked to GitHub issues |
| [Architecture](../ARCHITECTURE.md) | Current system responsibilities, composition, and project conventions |

## Gameplay concepts

These documents define world building and the intended shape of features; each marks what is implemented.

| Document | Concept coverage |
| --- | --- |
| [Dungeon layout, access, and discovery](dungeon-exploration-design.md) | Realm room pools, floor obligations, composed doors and locks, gatekeeper seals and room-owned secrets |
| [Realms and monster design](realms-and-monster-design.md) | The Sinking World premise, the epoch theme pool, the realm cadence, realm casts and encounter direction |

## Implemented systems

These documents explain code that exists today. Proposed extensions are marked separately; a description is not a claim that every path has been tested.

### World and generation

| Document | Coverage |
| --- | --- |
| [Level design](level-design.md) | Realms, floor plans and room groups, room assembly with room-owned doorways and theme tags, encounters (packs, budgets, nests, gatekeepers), fountains, trap gauntlets, triggers and plate traps, loot, corridor styling, lighting and atmosphere, clearance-grid navigation, fog of war and reachability |
| [Realm content](realm-content.md) | Each realm's arc across its floors: room windows, headline candidates, rare rooms, motifs and the set dressing they switch on |
| [Door access](door-access.md) | Locks, lock presets and key chains, consumable keys/picks, colored door markers, room-owned secret doors, discovery and saved access state |
| [Randomness and seeds](randomness-and-seeds.md) | Run and level seeds, generation streams, run-wide schedules, loot RNG, identification and saved world changes |
| [Runs, saving and permadeath](run-lifecycle.md) | Run start, the descent through six realms, saving on floor arrival and exit, death records and the death screen |

### Actors and combat

| Document | Coverage |
| --- | --- |
| [Monster design and authoring](monster-authoring-design.md) | Composition and authoring, data-driven actions (targets, conditions, weights), health phases, signature capabilities (charge, lob, ambush, theft, blink, flight, revive), bodies, defense, validation, awareness and strength |
| [Balance model](balance-model.md) | Progression, threat-based XP, floor budgets, armor, footwork, gear, supplies, traps and class parity from one model and its simulator; calibration and remaining work |
| [Character classes](character-classes.md) | Authored classes, starting gear, stat profiles, and model integration |
| [Actor actions and world interactions](actor-actions-and-interactions.md) | Controls, item quick slots and timed interactions; monster interactions and levers remain proposed |
| [Combat actions and defense](combat-system.md) | Action ownership, dashes, hit feedback, dodge, guard/parry/guard break, poise and knockback in metres, threat tiers and telegraphs, trap hazards, contact resolution, sneak attacks, attack slots and flanking, persistence |
| [Weapon attacks](weapon-attack-system.md) | Hand capabilities, paired melee, spell weapons and magic missiles, the elemental spell roster with targeting and wards, shared player/monster spell definitions, projectile flight and lobs, combos, rig timing and melee contact |
| [Movement presentation](movement-feedback.md) | Shared locomotion animation sync and size-aware run, stop and dash cues |

### Items and economy

| Document | Coverage |
| --- | --- |
| [Stats and itemization](stats-and-itemization.md) | Actor-neutral buffs/statuses, venom/poison, attributes, modifiers, equipment tiers and quality, loot rolls and enchantment, curses, loot sources, portable lights, item ownership and theft |
| [Item identification](item-identification-system.md) | Per-run disguises, discovery, jewelry, scrolls and targeting |
| [Shops](shops.md) | The Quartermaster on the first floor of each realm after the Garrison, trade tabs in the run menu, merchant profiles, prices, finite stock and saved purchases |

### Presentation

| Document | Coverage |
| --- | --- |
| [Audio system](audio-system.md) | Mixing and preferences, cue ownership, combat timing, gatekeeper music and the camera listener |
| [Music](music.md) | The shared theme, current tracks, musical direction and what was tried |
| [User interface](user-interface.md) | Visual language and layout rules, fonts, the generated UI kit, the theme and its variations, the front end on its 3D stage, depth card, HUD and message feed, floor map, run menu (Inventory, Notes, System; Buy and Sell for trades), death and confirmation |
| [Cutscenes](cutscenes.md) | Opening and closing cutscenes, 2.5D storybook chronicle slides, unified word-synced voiceover captions, direct 2D↔3D cross-fades, Depth 25 World-Anchor climax and repeatable VO/plate authoring workflow |
| [Actor and item world effects](world-effects.md) | Reusable burst/sustained VFX, status looks (frozen, chilled, burning, goo, invisibility), shared cloak/skin ownership, item auras (curse, spell element), glowing weapons, item-use and level-up bursts, fountains, teleports and the workbench |
| [Screen effects](screen-effects.md) | Focus blur, darkness, blindness, poison, near-death and curse overlays, their wiring through health, light and status conditions, and the harness |
| [Ambient motion](ambient-motion.md) | Generated banner/foliage motion, shared airflow, per-prop response components and exported authoring controls |

### Tools

| Document | Coverage |
| --- | --- |
| [Combat harness and traces](combat-harness.md) | The game's debug menu in an arena: passive dummy, scatter spawns, hero builds, wall layouts, scenario table, JSONL trace schema and analyzer |
| [Debug harnesses](../scenes/debug/README.md) | The in-game debug menu and its tools, the room, map, combat and effects entry points, and the shot recorder for trailer footage |

## Remaining implementation plans

Each plan describes only proposed work; the linked feature documents own what is implemented.

| Document | Remaining scope |
| --- | --- |
| [Dungeon progression](specs/level-progression-prototype-plan.md) | Delivered: schedules, floor plans, room groups, locks and the gatekeeper's seal |
| [Trap hazards and gauntlets](specs/trap-hazards-plan.md) | Corridor gauntlets, realm hazard pacing and the cathedral nave, optional spike strips, vault gauntlets, burning spouts, acid pipes |
| [Triggers: switches, puzzles and linked doors](specs/triggers-plan.md) | Switches, puzzle conditions, item-weighted plates, saved latches, doors as receivers, then a quest seam |
| [Realm content pacing](specs/realm-content-pacing-plan.md) | Monster habitat tuning; open decisions on realm merchants and bridging rooms |
| [World atlas and content placement](specs/world-placement-plan.md) | One description of the world: an atlas of realms and run features, tags, and one placement profile on every room, style, prop, plan, pack, item and trap, with a generated report and an audit |
| [Floor progression](specs/floor-progression-plan.md) | A fixed realm rhythm with content drawn by probability: rooms by chance, motifs that move, one schedule for special floors (the labyrinth at or above the Minotaur, lake floors, one to four dark floors), the Sanctum's hellish depths and gear met in a different order each run |
| [Room and realm identity](specs/room-identity-plan.md) | Built, phone check open: common, flavour, landmark and rare rooms, one realm per room type, new rooms for the Sewer, Mines and Sanctum, stairs rooms that hand over at the borders |
| [Boss rooms](specs/boss-rooms-plan.md) | Built: a room for each of the six gatekeepers, laid out around how it fights, their answers to ranged weapons, and the cutscenes that bring them in |
| [Realm transitions](specs/realm-transitions-plan.md) | Walls and corridors that change with a realm's floors, so a look change spreads over the floors around its border; its rooms in the next realm's look were replaced by the stairs rooms' hand-over |
| [Props for the new floor plans](specs/floor-plan-props.md) | Missing prayer kneeler, well, garden bed and chasm, lake and lava pieces, with mount, size and the rooms they serve |
| [Measured runs](specs/measured-runs-plan.md) | In progress, the fights are measured: whole runs, class parity and floor attrition added up from the hero bot's real fights, in place of the simulated ones |
| [Encounter pacing, escorts and lairs](specs/encounter-pacing-plan.md) | Packs that fade after their debut, monsters that bring an escort, and packs that live in their rooms as lairs |
| [Realm monster roster](specs/realm-monster-roster-plan.md) | Today's casts by role, the monsters still to come realm by realm, elites between brutes and gatekeepers, late-game hordes and the hunter idea |
| [Monster attack kits](specs/monster-attack-kits-plan.md) | One attack per monster, at most two, a shove for shooters and casters, shared attack kinds and movement patterns, and phase tempo for gatekeepers |
| [Combat redesign](specs/combat-redesign-plan.md) | The playtest risks to watch |
| [Class move upgrades](specs/class-move-upgrades-plan.md) | Moves that gain effects at levels 8 and 16: all four are built and await a playtest; their descriptions and the balance model are open |
| [Combat roles](specs/combat-roles-plan.md) | Melee, crossbow and magic on equal footing: the 360° heavy attack, consumable special bolts on the crossbow's K and missiles that refill mana for priced spells (done); spells for one monster or a pack, with area spells exposing monsters to direct hits, priced in the model (done; a Mage playtest remains) |
| [Combat effects](specs/combat-effects-review.md) | Done, but a playtest of the mark's follow-up: measured crowd control, level series from the level rules, one contact payload carrying a stagger or a push, one fixed list of effects (health, push, stagger, cure, health over time, slowed, stunned, vulnerable, stat change, ward, blinded, confused, invisible) that every attack, spell, trap, potion, food and scroll draws from with a chance, looks separate from rules, Vulnerable as the one +50% damage bonus, every spell reviewed for what it logically does, play styles by hands, spells in crystals that any wand or staff holds, five damage types against armor and elemental resistances |
| [Caster crowd control](specs/caster-crowd-control-plan.md) | Built: volleys that spread over a pack; whether to keep the spread waits on a playtest |
| [Monster review](specs/monster-review.md) | Every monster's blows, signature moves, effects and resistances from what it is, with no hero spells cast for want of better: elements only on elemental blows, a resistance and weakness from the body, flyers above ground effects, gatekeeper kits that grow with depth, guards that hold their ground and dodges by reaction time |
| [The Evil Sorceress and her risen court](specs/sorceress-court-plan.md) | Built, playtest open: a skeleton pack she raises for as long as she lives, so she has to die first |
| [Monster AI](specs/monster-ai-plan.md) | Implemented, playtest open: pursuit dashes, lunges and the vampire's flight, boss actions that finish, a chain that pulls all the way and stuns, claw slashes |
| [Magic missile](specs/magic-missile-plan.md) | The finished dart look (shard and roll, launch rune, impacts, garnish) and acceptance |
| [Potion and scroll feedback](specs/consumable-feedback-plan.md) | Not started: a unique activation signature for all 20 potion and scroll types, with world and screen channels and catalog coverage checks |
| [Gear requirements and weapon speed](specs/gear-requirements-plan.md) | Slices 1–2 done: fast wands, slow staves, per-base speed grades and weapon tier variants; attribute requirements derived from the classes each family suits, which since 2026-12-28 lock unmet gear instead of weakening it. Slice 3 built: bases above and below their tier's curve, magic robes, bear hoods for medium helmets and two-handers priced against a shield, waiting on a playtest. Not started: item lines after the inventory rework |
| [Curse playtests](specs/curses-plan.md) | Natural encounters, cure access, feedback and tuning questions for the eight families. |
| [Item knowledge and loot variety](specs/item-knowledge-plan.md) | Slices 1–3 built: affix names on drop with numbers learned by use or Identify, Detect Magic naming unknown properties, earlier Magic and Rare with finer rungs, Rare double names; later named artifacts and new effects by realm |
| [Shop rooms and future merchants](specs/shop-design.md) | A dedicated shop room with a safe threshold, a shelf for every depth, later merchants |
| [Run statistics](specs/run-statistics-plan.md) | All slices built: what a run records per floor (cause of death, damage by monster, weapon and spell use, gold, secrets, time, distance, hit and dodge rates and more), saved for the death and victory screen, the debug menu and playtest logs. Later: PostHog |
| [Logging](specs/logging-plan.md) | Internal and Debug channels replacing the Combat/AI log toggles, settings, command-line switches and JSONL output |
| [Landscape touch HUD](specs/hud-touch-plan.md) | Reviewed layout, virtual joystick, thumb actions and phone verification |
| [Original sound and music](specs/audio-system-plan.md) | Mix and phone targets, attack outcomes and materials, six gatekeepers, spells, curses, story cutscenes, and effect, music and ambience production |
| [Audio listening and acceptance](specs/audio-combat-integration-plan.md) | Bite and slash timing pilot, encounter, ending and content checks, loudness, phone and voice limits |
| [UI redesign](specs/ui-system-plan.md) | Credits, the remaining settings, run menu follow-ups and later polish |
| [Story, ending and cutscenes](specs/story-and-cutscenes-plan.md) | Implemented (see [Cutscenes](cutscenes.md)); open decisions remain on optional post-victory Ascent mode and repeat-run auto-skip |
| [Color scheme](specs/color-scheme-plan.md) | Slices 1–3 done (the `GamePalette` source and audit script; the combat read: warning tiers, Vulnerable numbers and fill, steel poise meter; the elements: ochre earth, teal air, deep water, arcane teleport, element tints on badges, bolts and crystals); lightning waits for the effects rework; next: statuses and text. One meaning per color family for gameplay feedback, the audit of today's colors and their conflicts, and the recoloring slices |

Completed plans are consolidated into current-system documents and removed. The [roadmap](development-roadmap.md) owns priority and acceptance. Use the [program-design skill](../.agents/skills/program-design/SKILL.md) for substantial future changes; a plan describes proposed work, not delivered behavior.

## Content and authoring references

- [Level generation folders](../scenes/levels/README.md): generator code, realms, floor profiles, room types and their content.
- [Room assembly authoring](../scenes/levels/generators/assembly/README.md): props, groups, styles, steps and room types, scheduling a room in a realm; harness and editor plugin.
- [Gameplay item catalog](item-catalog.md), the [body armor gallery](item-catalog/armor.md), the [helmet gallery](item-catalog/helmets.md), the [weapon and shield gallery](item-catalog/README.md) and the [monster catalog](monster-catalog/README.md): references for authored gameplay content. Use the Asset Studio catalogs below for published models and previews.
- [Asset Studio](../asset-studio/README.md) covers [new character and wearable art](../asset-studio/character-workflow.md), [standalone items](../asset-studio/README.md#standalone-item-workflow), and [existing recipe maintenance](../asset-studio/maintenance/character-and-wearable-recipes.md). See the [architecture and export boundary](../asset-studio/ARCHITECTURE.md) and the [item](../asset-studio/catalogs/items/README.md) and [character](../asset-studio/catalogs/characters/README.md) visual catalogs.

## Organization rules

Keep feature documents flat under `docs/` to preserve links, and implementation plans in `docs/specs/`. Add a current-system document when a feature needs an explanation of its implemented design.

The GDD owns intended gameplay, feature documents own current design and behavior, implementation plans own proposed code changes, and the roadmap owns delivery status. Prefer a link over a second copy of the same rules. Clearly label known limitations, proposals, and open decisions. Changes to a plan alone do not change the current-system description. When a plan lands, move its lasting rules into the owning feature document and remove the plan, or cut it to what remains. Keep algorithms, call stacks, numbers that mirror authored Resources, and implementation details in code; keep test logs, benchmark runs and debugging history out of living documentation.
