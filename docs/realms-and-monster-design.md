# Realms and Monster Design

Status: world concept and design direction. The run is six realms: Garrison (depths 1–5), Prison (6–10), Sewer (11–15), Mines (16–20), Cathedral (21–23) and Sanctum (24–25); [level design](level-design.md#current-generation) describes how they generate and [realm content](realm-content.md) how each stages its rooms across its floors. The [monster catalog](monster-catalog/README.md) lists each realm's current cast, [monster design and authoring](monster-authoring-design.md) owns capabilities and composition, and the [realm monster roster](specs/realm-monster-roster-plan.md) proposes the casts still missing. Room, access and discovery rules live in [Dungeon Layout, Access, and Discovery](dungeon-exploration-design.md); the [Game Design Document](game-design.md) owns the intended experience.

---

## 1. Narrative Premise and Run Objective

### The Sinking Keep and the Stolen Light
In Rogue Gauntlet, civilizational decline is a physical, geological reality. Beneath the mountain, an ancient mechanism drags fallen ages down into the earth — stacking ruined fortresses, jails, cities, and temples one atop another as each era collapses under its own weight.

The old Garrison above is fracturing now: tremors crack its masonry, the dead rise in its halls, and every sensible soul has fled.

### The World-Anchor
At the bottom of all history sits the **World-Anchor**, a colossal forged-iron capstan winch suspended over a molten abyss. It siphons and bottles the living hearth-light of every sunken kingdom, using that trapped weight to drag the next era downward. The glowing cyan-gold crystals dug up in the Mines and tended in the Cathedral are leaked sparks of that captive light trying to rise back to the surface.

- **Tone:** Pulp-adventure sword-and-sorcery with a deadpan streak — a sincere, slightly wry narrator sets epic stakes while the tiny, chunky KayKit hero treats every peril with utter dark-fantasy solemnity.
- **The Climax:** On Depth 25, behind the Horned Demon in the Anchor Sanctum, the player enters the Anchor Chamber, smashes the Crystal Keystone pinning the capstan's gears, and unleashes the trapped light of six sunken ages back toward the surface — securing run victory ([story and cutscenes plan](specs/story-and-cutscenes-plan.md)).
- **Run Length and Victory:** The full journey spans 25 depths. Shattering the World-Anchor after defeating the Depth 25 Horned Demon ends the run in victory. Death anywhere during the descent ends the active run.
- **Post-Victory Considerations:** An optional high-difficulty return trial (an escape ascent back to Depth 1 through collapsing ruins against surging hordes) is reserved as an advanced post-game challenge mode rather than a requirement for the initial game loop.

### The realm arc
Each realm lies beneath the one above and is older than it, so the descent reads as digging down through one place and back through time:

| Depths | Realm | What it is | Why it lies here |
| --- | --- | --- | --- |
| 1–5 | Garrison | A feudal keep sinking into its own tombs | The top layer: the era sinking now |
| 6–10 | Prison | The keep's dungeon, taken over by an orc warband | Beneath the keep, in the same era |
| 11–15 | Sewer | The jail's drains, down into the cisterns of an older, classical city | The keep was built on that city |
| 16–20 | Mines | Bedrock: a kobold mine giving way to crystal caves and the ruins of a jungle people | Below the built city lies rock, dug for its crystals |
| 21–23 | Cathedral | The temple the oldest faith built around the World-Anchor, hewn into the bedrock, where a vampire priest rules | The oldest built place; the miners broke into it from above |
| 24–25 | Sanctum | The lava depths around the World-Anchor, where the Anchor has melted the bedrock | The bottom of all history, where the Anchor lies |

- **The Anchor's seep.** The crystals are the Anchor's power seeping up through the rock. They thicken the deeper the hero goes, the kobolds mine them, they light the underground lakes of the deep mine, and they light the temple below.
- **The temple.** The Cathedral is the oldest place of the run. Its faithful still tend the upper floors, candlelit and lit by the crystals; its priest, a vampire who has outlived his faith, rules the temple and guards its lower halls. Below him, in the Sanctum, the Anchor's pull has melted the bedrock into lava, fire and brimstone. Depth 25, the Anchor Sanctum, is where the chain plunges into a lava lake, and the Horned Demon is the Anchor's guardian.
- **One continuous place.** Each realm's look builds up over its floors, the next realm leaks into the last floors of the one above ([realm transitions](specs/realm-transitions-plan.md)), and every floor brings new rooms, set dressing, monsters and gear ([floor progression](specs/floor-progression-plan.md)).

---

## 2. The Sunken Epochs

The original concept partitioned the descent into eight sunken epochs. They are now a pool of themes for realms, not fixed depths or content IDs: the Garrison draws on the first, the Sewer on the second's cisterns, the Mines' ruins on the third's jungle terraces, the Cathedral on the seventh's divine monuments and the Sanctum on the eighth's primordial rift around the Anchor; the rest stay a pool for later realms. Each represents a fallen civilization with its own architecture, hazards and ecology.

1. **The Sunken Garrison:** Feudal military fortress; damp stone cellars, barracks, armories, and iron portcullises. Scavenging vermin and brittle skeleton sentries.
2. **The Drowned Forum / Cisterns:** Classical antiquity; flooded colonnades, aqueducts, and sunken arches. Aquatic lurkers, spear guards, and slowing water hazards.
3. **The Jade Undergrowth:** Primeval jungle terraces; roots tearing through stone, toxic spore pods, and fast predatory reptiles.
4. **The Ashen Scriptorium:** Ancient occult scholarship; multi-tiered library shelves, wax homunculi, living grimoires, and teleporting casters.
5. **The Iron Foundry:** Brutalist precursor industry; iron catwalks over open slag channels, steam pistons, and armored automata.
6. **The Glacial Necropolis:** Boreal permafrost tombs; translucent ice sheets, frost wraiths, yeti brutes, and frozen footing.
7. **The Gilded Pantheon:** Divine monuments; colossal golden obelisks, skybridges over chasms, leaping vanguards, and sweeping solar beams.
8. **The Primordial Rift:** Bedrock of reality; floating void monoliths, gravitational distortions, phase stalkers, and the World-Anchor.

---

## 3. The Realm Cadence

Every realm escalates recognizably from its first floor to its gatekeeper floor, and the floors between share the escalation role. The first four realms span five floors; the Cathedral's three leave one escalation floor and the Sanctum's two none, so the descent closes faster at the end, and harder: the last two realms are the run's deadliest. These are intended roles, not a claim that every encounter, room or merchant is implemented.

| Floor | Progression role | Content direction |
| --- | --- | --- |
| First | Ingress and reconnaissance | Introduce realm architecture, baseline monsters and hazards; restrained patrols and optional supplies; from the second realm on, a merchant near the arrival |
| Middle | Escalation and swarm pressure | Nest chambers, denser encounters, specialists and optional guarded rewards |
| Last | Gatekeeper trial | Gatekeeper location and visibly sealed descent |

Realm room pools and floor recipes select architecture appropriate to each depth. Required presence, required traversal and required encounter completion are distinct constraints, as defined in [Dungeon Layout, Access, and Discovery](dungeon-exploration-design.md).

### Ingress and reconnaissance

Introduce the realm's monster roles through small, readable encounters. Room purposes guide supplies and optional risks. Mechanical locks protect optional rooms or rewards; matching keys and lockpicks follow the shared access design rather than a universal colored-key scheme. After a gatekeeper, the first floor greets the hero with a [merchant](shops.md), the chance to recover and prepare.

### Escalation and swarm pressure

Nests create reinforcement pressure in selected rooms; optional elite or locked reward branches invite resource decisions. Nest counts, caps and pacing remain tuning choices rather than an obligation to spawn indefinitely.

### Gatekeeper trial

The staircase is visible but sealed by the realm's Gatekeeper condition. Finding the stairs or bypassing the boss spatially does not permit descent. Defeating the Gatekeeper automatically removes the seal and permanently enables descent for that run. A specific traversal constraint or arena lockdown can be authored for an encounter, but neither is required for this progression rule. Each gatekeeper has a signature mechanic the realm's monsters have prepared the hero for.

High-tier boss rewards and Realm Sigils remain intended reward and attunement content; they are not random prerequisites for opening the seal. A guaranteed boss-key variant is possible later under the shared required-access guarantees.

---

## 4. Realm casts

Each realm fields a cast that supports its tactical focus, read at a glance in the KayKit style, and teaches at least one new way to move or attack: the Garrison's skeletons, rats and spiders teach melee approach, frontal defense and ranged pressure, and the giant spider's web holds the hero for its pounce; the Prison's orc warband, and flying bats teach crowd control; the Sewer's thieving nymph teaches guarding the pack, and its oozes, ambushing snakes and the tentacle lurking in its pools teach that not everything should be fought in melee. Some realms field one tiered humanoid family (skeletons, orcs) whose tiers differ in gear, size and one capability. Monster identity, fixed strength, movement, attack and defense policies, threat and XP are defined in [monster design and authoring](monster-authoring-design.md); concrete numbers live in the authored Godot Resources and the [balance model](balance-model.md).

## 5. Encounter direction

Mix complementary roles within finite threat budgets and respect available fighting space. Selection frequency is a tuning decision of its own; threat cost follows from combat strength through the balance model. Realm encounter resources and depth eligibility control where monsters appear; monsters do not automatically scale with dungeon depth. Monsters keep returning on every later realm's floors after their debut, less often than each realm's own cast; gatekeepers stay home. A special monster (a thief) stays rare through a per-floor cap rather than a low weight.

Nests provide bounded reinforcement pressure, with authored interval, batch size, simultaneous cap and total summon slots. Destroying a source stops further summons, while the minions it already released fight on. [Level design](level-design.md#encounters) records the current nests, persistence and gatekeeper behavior.
