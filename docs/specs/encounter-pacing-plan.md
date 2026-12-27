# Encounter pacing, escorts and lairs

Status: proposed. The [world atlas](world-placement-plan.md) gave every pack placements: a window of realm floors at full weight, then an afterwards share on every deeper floor. Monsters' spawn profiles also prefer room tags. [Level design](../level-design.md#encounters) describes today's encounters and the [balance model](../balance-model.md#floors-and-gatekeepers) their budgets. This plan adds three things:

- Packs fade out after their window instead of dropping at once.
- A monster brings a fixed escort.
- Packs that live in their rooms hold them as lairs.

It authorizes design, not implementation.

## Today

- **Packs** (`MonsterPack`) live in one `EncounterCatalog`. Each has a placement per realm it belongs to (`PlacementProfile`). A placement sets a window of realm floors, a weight, a run chance and an `AfterwardsWeight`: the share it keeps on every floor deeper than its window, which is a third today. Together, returning packs hold at most `ReturningShare` (a quarter) of a floor's draw weight.
- **Spawn profiles** (`MonsterSpawnProfile`) let a monster prefer room tags (`graves`, `crypt`, `caverns`).
  - Where its pack spawns: a pack whose members have profiles takes a matching room at `PreferredRoomChance`.
  - How often it is drawn: on a floor without a matching room, the pack's weight drops by `OutsideHabitatWeight`.
  - Profiles exist for the ghoul and zombie walker (graves, then crypt), the ghost, the wraith and the soldier ant.

What is missing:

1. **Debuts come all at once, then nothing fades.** The Garrison staggers its packs, but the Prison opens 10 of its 11 packs on its first floor, the Sewer 7 of 9 and the Mines 6 of 7 ([floor progression](floor-progression-plan.md#today)). A spider brood keeps full weight through Garrison floor 5, then drops to a third at the stairs.
2. **No strays.** The smallest spider formation is a brood of three, and the smallest rat formation a pack of three.
3. **A preference is a bias, not a home.**
   - A floor that builds a graveyard may draw no undead, since the draw doesn't depend on which rooms were built.
   - Any other pack may spawn in the graveyard.
   - The undead still spawn outside their rooms: on a floor without a matching room at a quarter of their weight, and in 15% of placements otherwise.
4. **No escorts.** The monster-groups session's escort work was never committed. It covers the mage's and the Warden's minions and a pack alert, and it was written against the encounter factory that the catalog has since replaced.

## Goals

- A family arrives in stages: stray spiderlings, then broods, then swarms, then the giant spider. Rats and other swarms do the same.
- A pack is common on the floors that introduce it, then thins out over the next floors instead of dropping at a realm border.
- Some monsters live somewhere: ghouls and zombies in graveyards and crypts, and spider swarms in ruins. Orcs, skeletons and strays roam anywhere.
- **A room never brings in a monster.** A room hosts only packs whose curve is already live at that depth. Rooms decide *where*, packs decide *when*, and a pack's members decide *with whom*.

Non-goals: monster stats that scale with depth, blending budgets across realms, and new monsters (the [roster plan](realm-monster-roster-plan.md) owns those).

## Design

| Question | Owner | Mechanism |
| --- | --- | --- |
| When | The pack's placement | Window, `FadeFloors`, `AfterwardsWeight` |
| With whom | The monster (`MonsterDefinition`) | `Escort`: scenes that spawn around it wherever it is placed |
| Where | Room tags, the monster's spawn profile, the pack's `Residence` | Roams, prefers its rooms, or resides in them as a lair |

Timing stays on packs, not monsters: one monster appears in several formations at different times, such as the spiderling as a stray, a brood and a swarm. Use a pack for a formation that changes with depth. Use an escort for fixed company that follows a leader everywhere.

### Fade curves

`PlacementProfile.FadeFloors` shapes the weight after the window:

1. **Window:** full `Weight` on the realm floors from `FirstFloor` to `LastFloor`, as today.
2. **Fade:** for `FadeFloors` floors after the window's last depth, the share falls in even steps toward `AfterwardsWeight`. Fade floor *k* (from 0) carries `A + (1 − A) × (F − k) / (F + 1)`. The count crosses realm borders.
3. **Afterwards:** `AfterwardsWeight` on every deeper floor. `0` retires the pack.

With `FadeFloors` 0, the weight drops straight to the afterwards share, as today. Like `AfterwardsWeight`, a fade needs exactly one realm among the placement's tags.

On a floor of the pack's own realm, a fading pack is **at home**. In later realms it is **returning**, under the `ReturningShare` cap. Today every placement that has an afterwards share runs to its realm's last floor, so this rule changes no floor.

The spider family across the Garrison and into the Prison, with the weights the content below proposes. Prison floors show weights before the returning cap.

| Depth | Lone spiderling (floor 2, fade 2, retires) | Brood (3–4, fade 3, ⅓) | Swarm (4–5, fade 2, ⅓) | Giant spider (5, fade 2, ⅓) |
| --- | ---: | ---: | ---: | ---: |
| 1 | — | — | — | — |
| 2 | 2 | — | — | — |
| 3 | 1.33 | 3 | — | — |
| 4 | 0.67 | 3 | 2 | — |
| 5 | — | 2.5 | 2 | 2 |
| 6 (Prison 1) | — | 2.0 | 1.55 | 1.55 |
| 7 | — | 1.49 | 1.11 | 1.11 |
| 8 and deeper | — | 0.99 | 0.66 | 0.66 |

Summons (`CreateEnemy`) draw with the same weights and ignore residence, as they ignore budgets.

### Escorts

`MonsterDefinition.Escort` lists monster scenes that spawn around the monster wherever generation places it, in a pack or as a gatekeeper. This ports the monster-groups work onto the catalog.

- **In packs:** a pack's members expand to each member followed by its escort, before pricing. Escorts count in the pack's cost, toward `MaximumMonsters` and the draw's free slots, and toward each monster's `MaximumPerFloor`. `EncounterPack.Members` carries the expanded list, so escorts stand around the anchor like members. An escort's own escort is ignored.
- **Around a gatekeeper:** the escort stands on a ring just outside the gatekeeper's `GatekeeperFit.MinimumClearance`. `GeneratedFloor.TryPlacePackMember` gains an inner radius for this. The escort spawns with IDs `{GatekeeperId}:escort:{n}`. Water monsters lurk in the room's pools and disguised ones flank the way to the gatekeeper. Like the gatekeeper, it is outside the floor's pack budget; the model prices it in `GatekeeperFloorShare`.
- **Alone:** summons, the summon scroll and the debug tools spawn the monster without its escort.
- **Validation:** `ValidatePack` checks escort scenes like member scenes. A water monster may not have an escort.
- **Content:** the Skeleton Mage brings two Skeleton Minions, and every gatekeeper [its own company](../realm-content.md#gatekeepers-rooms). The skeleton warband then costs more, so it debuts on Garrison floor 4 instead of 3 (accepted on 2026-11-14; check it again against today's budgets).
- **Optional, from the same branch:** `EnemyBehaviorProfile.AlertRadius` (8 m; 0 disables it). A monster that spots the hero wakes the unaware allies it can see within that distance. Woken allies don't pass the alert on.

### Residence and lairs

`MonsterPack.Residence` sets how strictly a pack keeps to the rooms its members' spawn profiles name:

- **`Prefers`** (default): today's behavior. The pack takes a matching unclaimed room at `PreferredRoomChance`, and its weight drops by `OutsideHabitatWeight` on floors without one. A pack without profiled members roams.
- **`Roams`:** ignores its members' profiles. The stray spiderling roams although the spiderling's profile names ruins for its swarms.
- **`Resides`:** spawns only as the resident of a lair and never joins the ordinary draw. A floor without a lair that suits it never draws it.

A **lair** is a placed room with a room tag and a free, reachable, spaced anchor, outside secret rooms and the gatekeeper's arena. A `Resides` pack suits a lair when the room carries a tag that every profiled member prefers.

- **Lair draw:** residents join the floor's draw at their weight while a lair they suit is free; each one drawn takes the first such lair in room order. (Landed first as a separate draw before the ordinary one, up to `LairShare` of the budget; replaced on 2026-12-09 because lairs spending first priced out large roaming packs. See decision 3.)
- **Weights:** the lair draw uses the same candidate weights as the ordinary draw, returning cap included. So a realm's own residents usually win its lairs over returning ones.
- **Filled by weight:** a lair takes a resident only when the floor's draw picks one, so a graveyard may stand empty (see decision 5).
- **Closed:** a room holding residents takes no other pack: no ordinary pack, no `Prefers` pack and no nest. A lair no live pack suits stays an ordinary room.

Changes to `MonsterSpawnProfile`:

- `PreferredRoomChance` and `OutsideHabitatWeight` apply to `Prefers` packs only.
- `SpawnWeightMultiplier` goes: no profile sets it, and it duplicates the placement's weight.

`WorldAudit` reports a `Resides` placement as dead content when no room carrying its tags can be placed on its live floors.

### Floor draw and placement

```text
MapGenerator.GenerateEnemySpawnPoints
├─ hidden, pools = WaterSites(hidden), candidates = open tiles − hidden
├─ spawnPoints = mimics + the reserved gatekeeper site
├─ roomSites = LandRoomSites(candidates, spawnPoints)        // open anchors by room tag, as today
├─ lairs = Lairs(candidates, spawnPoints)                    // tagged rooms with an open anchor, in room order
├─ drawn = MobFactory.CreatePacks(place, threat, rng, new FloorSites(pools.Count, roomSites.Keys, lairs))
│   └─ EncounterCatalog.CreatePacks
│       ├─ candidates = home (window and own-realm fade) + returning (later-realm fade and afterwards, capped)
│       │     priced on members with their escorts
│       ├─ plan: draw by weight (SlotShare, MaximumPerFloor, MaximumMonsters, cost up to the whole budget) until it
│       │     covers the budget; a Resides pack only while a lair it suits is free, and it claims that lair
│       │     └─ EncounterPack.LairRoomId = lair.RoomId
│       ├─ place the plan most expensive first, each pack the budget left affords
│       └─ fill: what is left over Prefers and Roams candidates the budget affords
├─ residents first: an anchor in their lair, members and escorts around it; their rooms close to everyone else
├─ the gatekeeper stands beside the packs; nests take the cheapest *ordinary* land packs  // never a resident
├─ ordinary packs in draw order, as today, outside claimed lairs
│     Prefers: a matching unclaimed room at PreferredRoomChance; Roams: TryPickSpawn
├─ the gatekeeper's escort on its ring
└─ PlaceWaterPacks
```

Pack IDs stay `depth:N:pack:{draw index}:{member}`. Drawing lairs first shifts the draw indices, and escorts add members, so slices 2 and 3 each bump `SaveGame.CurrentVersion`.

### Types and signatures

Proposed; unchanged members are omitted.

```csharp
// ~ scenes/world/PlacementProfile.cs
/// <summary>Floors after the window over which the weight falls in even steps to the <see cref="AfterwardsWeight"/>
/// share; 0 drops it there at once. Needs exactly one realm among <see cref="Requires"/>, like the afterwards share.</summary>
[Export(PropertyHint.Range, "0,25")] public int FadeFloors { get; set; }
/// <summary>The weight beyond the window: the fade's steps, then the afterwards share; 0 when the run left it out.</summary>
public float AfterwardsAt(FloorPlace place, string key);   // today's method, now with the fade
/// <summary>Whether <paramref name="place"/> lies in the realm the placement requires, where a fading pack is at home.</summary>
public bool InOwnRealm(FloorPlace place);

// ~ scenes/levels/encounters/MonsterPack.cs (the enum shares the file)
public enum PackResidence { Prefers, Roams, Resides }
[Export] public PackResidence Residence { get; set; }

// ~ scenes/levels/encounters/MobFactory.cs: the water-site count and room tags become FloorSites
public virtual List<EncounterPack> CreatePacks(FloorPlace place, ThreatProfile threat, RandomNumberGenerator rng, FloorSites sites = null);
public sealed record FloorSites(int WaterSites, IReadOnlySet<WorldTag> LandRoomTags, IReadOnlyList<Lair> Lairs);
public readonly record struct Lair(int RoomId, IReadOnlyList<WorldTag> Tags);

// ~ scenes/levels/encounters/EncounterPack.cs
public sealed record EncounterPack(PackedScene[] Members, bool InWater, MonsterSpawnProfile[] SpawnProfiles, int LairRoomId = -1);

// ~ scenes/enemies/MonsterDefinition.cs
[Export(PropertyHint.TypeString, "4/13:*.tscn")] public string[] Escort { get; set; } = [];

// ~ scenes/enemies/EnemyBehaviorProfile.cs (optional)
[Export(PropertyHint.Range, "0,30,0.5,or_greater")] public float AlertRadius { get; set; } = 8f;
```

Error contracts stay as today. Validation collects every error before the first draw, and `CreatePacks` throws one `InvalidOperationException` listing them all. Errors include:

- a fade without exactly one realm;
- a `Resides` pack whose profiled members share no room tag;
- a `Resides` water pack;
- a missing escort scene;
- an escorted water monster.

A floor with no lair, or a lair that no live pack suits, isn't an error.

## Content

The content slice authors one realm at a time, the Garrison first. The tables are a starting point to tune in play.

### The Garrison

| Pack | Members | Window | Weight | Fade | Afterwards | Residence |
| --- | --- | --- | ---: | ---: | ---: | --- |
| lone rat (new) | rat | 1 | 3 | 2 | 0 | Roams |
| rat pack | rat ×3 | 1–2 | 6 | 2 | ⅓ | Prefers (`stores`) |
| rat horde | rat ×5 | 2– | 3 | 0 | ⅓ | Prefers (`stores`) |
| fodder pair | minion ×2 | 1– | 2 | 0 | ⅓ | Roams |
| lone warrior | warrior | 1– | 2 | 0 | ⅓ | Roams |
| patrol | warrior, minion | 2– | 2 | 0 | ⅓ | Roams |
| skeleton sentry | crossbowman | 2– | 1 | 0 | ⅓ | Roams |
| skeleton warband | warrior ×2, mage (escort: minion ×2) | 4– | 2 | 0 | ⅓ | Roams |
| lone spiderling (new) | spiderling | 2 | 2 | 2 | 0 | Roams |
| spider brood | spiderling ×3 | 3–4 | 3 | 3 | ⅓ | Prefers (`ruins`) |
| spider swarm | spiderling ×5 | 4–5 | 2 | 2 | ⅓ | Resides (`ruins`) |
| giant spider | giant spider | 5 | 2 | 2 | ⅓ | Resides (`ruins`) |
| restless graves | zombie walker ×3, buried | 3–5, 9–10 | 2, then 3 | 2 | ⅓ | Resides (`graves`, `crypt`) |
| rising dead | zombie walker ×4, buried | 4 | 1 | 2 | ⅓ | Resides (`graves`, `crypt`) |
| grave horde | zombie walker ×5, buried | 4 | 1 | 2 | ⅓ | Resides (`graves`, `crypt`) |
| haunted graves | ghoul, zombie walker ×2, buried | 3–4 | 2 | 2 | ⅓ | Resides (`graves`, `crypt`) |

- The spiderling and the giant spider get a spawn profile naming `ruins`, and rats one naming `stores`. Both tags come from the roster plan's first slice.
- Ruins are on offer on Garrison floors 3–5 in four runs of five. A floor without them draws no swarm or giant spider. A run without them meets both in later realms' ruins.
- The undead now fade and return instead of retiring. They return wherever graves or crypts are built: in the Cathedral's and the Sanctum's crypts, and in the lower Prison once the next item lands.
- **"A random one in the lower Prison":** the crypt gets a placement on Prison floors 4–5 with a run chance of one half. Its returning undead are then that floor's residents.

### Later realms

The Prison, Sewer and Mines get the same treatment, one realm per change and each playtested:

- **Stagger the debuts** so each floor adds a formation. In the Prison: a lone grunt, a sentry and bat swarms on floor 1; guard posts and ghosts on floor 2; warbands, the vanguard, grunt trios and bat flocks on floor 3.
- **Fade the realm's strays.**
- **Keep orcs and skeletons roaming.** Lairs go to families with a home: undead, spiders, and later the roster plan's room dwellers.

## Affected files

```text
Slice 1: fade curves
~ scenes/world/PlacementProfile.cs                   FadeFloors; AfterwardsAt fades; InOwnRealm; validation
~ scenes/levels/encounters/EncounterCatalog.cs       a placement fading in its own realm is at home, in later realms returning
~ scenes/world/WorldAudit.cs                         the world report lists each pack's weight per floor
~ tests/RealmEncounterTest.cs                        home vs returning while fading; fade shares as a plain C# test

Slice 2: escorts
~ scenes/enemies/MonsterDefinition.cs, EnemyBehaviorProfile.cs, ai/EnemyContext.cs
~ scenes/levels/encounters/EncounterCatalog.cs, MobFactory.cs   escorts expand packs, costs, limits and slots
~ scenes/levels/generators/MapGenerator.cs, GeneratedFloor.cs   the gatekeeper's escort ring
~ scenes/enemies/skeleton/skeleton_mage_definition.tres, forsaken_warden/forsaken_warden_definition.tres
~ scenes/levels/encounters/packs/skeleton_warband.tres         debuts on floor 4
~ scripts/balance/{params,model,content,simulate}.py           packs and gatekeepers count their escorts
~ scenes/levels/encounters/threat_profile.tres                 budgets and the gatekeeper share re-derived
~ scripts/saves/SaveGame.cs
~ tests/RealmEncounterTest.cs, WardenTest.cs, CombatPositioningTest.cs, ShippedFloorTest.cs

Slice 3: residence and lairs
~ scenes/levels/encounters/{MonsterPack,EncounterCatalog,MobFactory,EncounterPack}.cs
~ scenes/levels/generators/MapGenerator.cs           Lairs; residents first; claimed rooms closed
~ scenes/enemies/MonsterSpawnProfile.cs              SpawnWeightMultiplier removed; Resides validation
~ scenes/world/WorldAudit.cs                         dead Resides placements
~ scenes/levels/encounters/packs/{haunted_graves,restless_graves}.tres   the undead move in first
~ scripts/saves/SaveGame.cs
~ tests/GeneratedFloorSweepTest.cs, MonsterSpawnProfileTest.cs

Slice 4: content
~ scenes/levels/encounters/packs/*.tres              windows, fades, residence
+ scenes/levels/encounters/packs/{lone_rat,lone_spiderling}.tres; encounter_catalog.tres lists them
~ scenes/enemies/{spider,rat}/*_definition.tres      spawn profiles (ruins, stores)
~ scenes/levels/rooms/room_types/crypt.tres          lower Prison placement
~ scripts/balance/params.py or content.py            per open decision 2
+ scenes/debug/balance/EncounterPacingProbe.cs, encounter_pacing_probe.tscn
~ scripts/saves/SaveGame.cs
~ docs/level-design.md, realm-content.md, monster-catalog/README.md, monster-authoring-design.md, balance-model.md
```

## Slices

1. **Fade curves.** Only code changes: every placement keeps `FadeFloors` 0, so no floor changes and the save version stays. When it lands, curves can be authored and nothing plays differently.
   - Verify: floor fingerprints of `main` and the branch match at every depth for a few seeds, monster scenes included.
   - Verify: `RealmEncounterTest`, and `simulate.py audit` without `derive`.
2. **Escorts.** Port the monster-groups diff onto the catalog (`Loaded`, `EncounterPack`, `MaximumPerFloor`, `SlotShare`), with the optional pack alert. It is independent of slice 1. It changes the balance model's packs, so it needs a `derive` run, with the user's go-ahead. When it lands, the mage and the Warden bring their minions.
   - Verify: its tests, ported.
   - Verify: in the combat harness, the mage spawns with two minions.
   - Verify: on a generated Garrison floor 5, the Warden's escort stands at the edge of its arena.
   - Verify: `audit`.
3. **Residence and lairs.** Move the ghoul and zombie walker packs to `Resides`; every other pack stays `Prefers`. When it lands, the undead live in graveyards and crypts.
   - Verify these sweep invariants:
     - every resident stands in its lair;
     - no other pack or nest shares a lair;
     - the gatekeeper and nests never replace a resident;
     - a `Resides` pack never spawns without a lair.
   - Verify: a top-down render of a graveyard floor.
4. **Content.** The Garrison, then each later realm, as above. It builds on the roster plan's first slice (the `stores` and `ruins` tags).
   - Verify: the pacing probe prints, per depth over 50 seeds, the share of floors each pack appears on. Each family's formations must arrive in their intended order.
   - Verify: play each realm.

## Open decisions

1. **The lairs' share of the budget.** Landed as half, then dropped with decision 3: residents now spend only what their weight draws.
2. **Who owns pacing.** The encounter audit holds each placement's weight, window and afterwards share exactly to the model's archetype pack. Staged windows, fades and new strays break that.
   - Recommended: the catalog owns weights, windows, fades and residence; the model keeps costs, budgets and XP. The audit then reports each floor's expected archetype mix against the model's instead of exact fields.
   - This is the world placement plan's pending step of reading pack windows from the catalog.
3. **The end of the budget.** `Pick` draws only among packs the rest of the budget affords, so cheap packs fill each floor's end more often than their weight says, tails included.
   - Keep it: old swarms return mostly as filler.
   - Or end a floor's draw at the first unaffordable pick, and accept some unspent budget.
   - Decided 2026-12-09: the floor draws its packs by weight first, then places them most expensive first, so large packs come by their weight and cheap ones fill only the rest. The escorted skeleton warband went from 2% to 42% of Garrison floor-4 floors.
4. **Closed lairs.** Recommended as specified: a room holding residents takes no other pack. The alternative lets roaming packs wander in, which blurs "the graveyard is the undead's".
5. **Always-filled lairs.** Landed as specified, then replaced with decision 3: residents come by weight, so a graveyard without undead is possible again.

## Related work

- The [world placement plan](world-placement-plan.md#types) proposed a `DebutRule` (None, Boost, Staggered) for placements.
  - Gear got its own debut deal instead.
  - For packs, the window and the fade give "common at first, then rarer" without a boost. A staggered debut (the run deals each pack's first floor) can come later.
- The [roster plan](realm-monster-roster-plan.md#slices)'s first slice adds the room tags (`stores`, `ruins`, `water`, `shrine`), spawn profiles for rats, snakes, bats and Medusa, and motif preferences. The content slice builds on it.
- [Realm transitions](realm-transitions-plan.md#open-decisions): borrowed rooms keep their room type's tags, so a borrowed room hosts residents whenever a suitable pack is live. Fade curves answer its open decision 4, the monster taper.
- The escort and alert work from the monster-groups session was never committed. Its diff sits in a local worktree on `claude/monster-groups-84df5b`, which is about 460 commits behind `main`. Slice 2 ports it.
