# Floor progression

Status: proposed. The run keeps a fixed rhythm: five realms of five floors, a gatekeeper on each fifth floor, a shop after it, and the [realm arc](../realms-and-monster-design.md#the-realm-arc) from the keep down to the Anchor. Within that rhythm, each run draws its own content by probability: plans, rooms, set dressing, special floors (the labyrinth, lake floors, dark floors) and the order in which gear turns up. The Cathedral turns hellish on its final floors, with lava lakes around the Anchor. So no two runs read alike, the way Rogue, Brogue, NetHack and Shattered Pixel Dungeon keep a fixed structure with drawn contents. Monsters are planned in their own sessions; this plan leaves them out. The mechanisms below are built on the [world atlas and content placement](world-placement-plan.md) model: rooms by chance and moving motifs on its slice 3, special floors and lighting on slice 6, the gear order on slice 5. [Realm content](../realm-content.md) is what each realm schedules today; [realm transitions](realm-transitions-plan.md) owns the borders and the surface motifs; [stats and itemization](../stats-and-itemization.md#loot-eligibility) owns tiers and loot.

## Principles

1. **Fixed rhythm, drawn content.** The realm order, the five-floor cadence, gatekeepers and shops are fixed. Everything inside a realm is drawn from the run seed.
2. **Probabilities, not guarantees.** A floor guarantees only its entrance, its descent and, on a gatekeeper floor, the gatekeeper's hall. Every other room is a chance: one that does not fit is dropped, as headlines already are, so a floor always builds. Special floors fall back to an ordinary plan rather than fail.
3. **Not every run sees everything.** Rooms, headlines, motifs and special floors each appear in some runs and not others.
4. **Weights follow the place.** A realm's weights keep the arc readable in every run (tombs below the keep, crystals thickening toward the Anchor), but a realm's schedule is a weighted list, not a whitelist: it may offer another realm's rooms, built in their own look.
5. **Something new on most floors.** Weights and the gear deal make it likely that each floor shows the hero something unseen this run. The monster sessions own the monster track.
6. **Never stranded.** A draw never takes away what the hero needs to go on: a light before the dark, a route to the stairs.

## Today

- **Drawn per run:** each floor's plan (by weight among the realm's plans), each floor's headline (one candidate per floor, each at most once a run), the floors of a few motifs (`undead` on one or two of Garrison 3–4), the labyrinth's floor and the trap gauntlets (two or three a run, one per equal band of the floors that can hold one, `GauntletProfile`).
- **The same every run:**
  - Every ordinary room is on offer on every floor of its window, and packed floors (about 28 rooms) usually build all of them.
  - Most motifs cover fixed floors (`decay` Garrison 4–5, `warband` Prison 3–5, `flooded` Sewer 4–5, `crystals` Mines 3–5, `vampire` Cathedral 4–5).
  - A tier's gear all enters on its realm's first floor.
- **The labyrinth** claims one random ordinary floor between depths 7 and 19 (`MapGenerator.UniqueFloorPlans`), so it can lie below the Minotaur.
- **Dark floors** exist only as the debug **Dark level** switch; the [game design](../game-design.md#dark-floors-and-portable-lighting-planned) proposes a 20% chance per floor from depth 4, which can give none or far too many. The off-hand lights (wooden and iron torches, a brass lantern, candles, lamp oil) exist but neither drop nor sell.
- **Lakes** exist only inside rooms: pools and channels (`PoolStep`), natural lake and lava shore tiles, a lava shader and a lake cavern in the Mines ([PR #176](https://github.com/arabold/rogue-gauntlet/pull/176)). No floor is built around a lake, and the [floor-plan props](floor-plan-props.md#chasm-and-lake-plan) for one (bridges, edges) are not built.
- **For the monster sessions:** the Garrison adds packs on every floor, but the Prison opens 10 of its 11 packs at depth 6, the Sewer 7 of 9 at depth 11 and the Mines 6 of 7 at depth 16.

## Mechanisms

### Rooms by chance

Implemented with room placements ([world placement slice 3](world-placement-plan.md#slices)): a room's placement (`PlacementProfile`) has a run chance, the chance a run includes it at all, drawn once per run from the run seed. It applies to ordinary rooms and headline candidates alike, and no room is certain.

- `RealmFloor.Create` leaves out placements the run excluded, before ordinary rooms and headlines are drawn. Each placement draws from its own stream (`GenerationRandom.RealmContent`, keyed by room and placement), so adding a room does not reshuffle the others.
- **No empty floors.** If a run leaves a floor without an ordinary room, the floor offers every room of its look. Nothing fails.
- **Across realms.** A placement may later name another look (borrowed rooms, [transitions slice 3](realm-transitions-plan.md#slices)) and so offer another realm's room in its own look, at a border or anywhere a low weight makes sense: a stray smugglers' den in the Prison, a collapsed mine gallery in the Sewer.
- First values: each realm's staples at 1, its flavour rooms (kitchens, root cellar, walkways, partitioned stores, ruins, vaults, the foreman's hut, the lake cavern) at 0.6–0.8. Headline candidates stay at 1, since candidates already outnumber floors.

### Motifs that move

Implemented for `decay`, `warband`, `flooded`, `crystals` and `vampire` as below, and for `moss`, `roots`, `worked` and `crystal_depths` with their walls and growth ([level design](../level-design.md#current-generation)); the other new motifs come with their content. Gradients come from these overlapping motifs; a strength curve only if they prove too coarse.

Motifs already take a window and a per-run count, and several entries of one ID add up. Most fixed motifs become counts, so their floors move from run to run and some runs skip them. Rooms and headlines that need a motif (the graveyard, the fighting pit, the banquet hall) move with it.

| Motif | Today | Proposed |
| --- | --- | --- |
| `undead` (Garrison) | one or two of 3–4, and always 5 | as today |
| `decay` (Garrison) | 4–5 | one or two of 3–5 |
| `warband` (Prison) | 3–5 | two or three of 2–5 |
| `plunder` (Prison, new) | — | none or one of 3–4 |
| `flooded` (Sewer) | 4–5 | one or two of 3–5 |
| `moss`, `roots` (Sewer, new) | — | from floor 3 or 4; `roots` on 5 ([transitions](realm-transitions-plan.md#sewer--mines-first)) |
| `worked` (Mines, new) | — | floor 1, and floor 2 in some runs |
| `crystals` (Mines) | 3–5 | from floor 2 or 3 |
| `crystal_depths` (Mines, new) | — | one or two of 4–5 |
| `temple` (Cathedral, new) | — | every floor (the realm's own walls) |
| `vampire` (Cathedral) | 4–5 | one or two of 3–5 |
| `hellfire` (Cathedral, new) | — | one or two of 3–4, and always 5 ([the hellish depths](#the-hellish-depths)) |

### One schedule for special floors

Trap gauntlets already place themselves the way every special floor should: the run draws how many it gets, then spreads them one per equal band of the floors that may hold them (`GauntletProfile.Schedule`). The labyrinth, lake floors and dark floors use the same rule, so the shared part moves into one helper and each feature keeps only its count, its band and what it does to a floor.

```csharp
/// <summary>The depths a run gives a special floor: a count drawn per run, spread one per equal band of the eligible depths.</summary>
public static class RunSchedule
{
	public static List<uint> Spread(RandomNumberGenerator rng, int minPerRun, int maxPerRun, IReadOnlyList<uint> eligible);
}
```

- Each feature draws from its own stream, so retuning one never moves another.
- Claims go in order, each on the floors left to it: gatekeeper and shop floors are fixed; then unique plans (the labyrinth, lake floors), which never share a floor; then gauntlets, which keep off unique floors as today; then dark floors, which may fall on any ordinary floor.

### The labyrinth: at or above the Minotaur

The labyrinth keeps the Minotaur from coming up, so it never lies below him. It claims one floor of depths 7–10 (the Prison's floors 2–5) in about half the runs. When it lands on depth 10, it is the Minotaur's own floor: his hall stands at the heart of the maze with the descent behind it.

```csharp
public partial class UniqueFloorPlan : Resource
{
	/// <summary>How many floors a run gives this plan, spread over its band by <see cref="RunSchedule"/>.</summary>
	[Export(PropertyHint.Range, "0,10")] public int MinPerRun { get; set; } = 1;
	[Export(PropertyHint.Range, "0,10")] public int MaxPerRun { get; set; } = 1;
	/// <summary>The plan's form on a gatekeeper floor; null keeps the plan off gatekeeper floors.</summary>
	[Export] public FloorProfile GatekeeperProfile { get; set; }
}
```

- The labyrinth's entry: depths 7–10, none or one per run, and `GatekeeperProfile = labyrinth_boss`: the labyrinth's maze (`SparseRoomLayout`, `MazeCorridorConnector`) with the boss plan's goal (`GoalOverride = boss_exit`). `SparseRoomLayout` already places the goal through `CreateGoal` far from the entrance, so the hall lands deep in the maze. Depths 7, 8, 9 and 10 are equally likely.
- `UniqueFloorPlan.Schedule` spreads each plan's count over its band with `RunSchedule`. A gatekeeper floor is eligible only for plans with a `GatekeeperProfile`, and `MapGenerator` builds that profile there in place of the realm's `BossProfile`.
- **Fallback.** Like a gauntlet floor, a labyrinth floor builds its maze for a bounded number of layout attempts and then the realm's ordinary plan (or `BossProfile` on depth 10), so it never fails the floor.
- To check while building: the boss group's must-traverse rooms inside a maze, and the labyrinth's trap density (`TrapDensityScale` 1.8) and lock chains on a boss floor. Whether the Minotaur waits in his hall or hunts the maze is the monster sessions' call.

### Dark floors

Dark floors use the same schedule: the run draws how many it has, between one and four, and spreads them down the descent, one in each equal band of the floors that may be dark. So every run has some, never too many, and they fall in different places each run.

```csharp
/// <summary>Which floors of a run are dark: a count per run, spread one per equal band of the eligible floors.</summary>
[Tool, GlobalClass]
public partial class DarkFloorProfile : Resource
{
	[Export(PropertyHint.Range, "0,10")] public int MinPerRun { get; set; } = 1;
	[Export(PropertyHint.Range, "0,10")] public int MaxPerRun { get; set; } = 4;
	[Export(PropertyHint.Range, "1,100")] public uint FirstDepth { get; set; } = 4;
	[Export(PropertyHint.Range, "1,100")] public uint LastDepth { get; set; } = 24;
	/// <summary>The run's dark depths, from the run seed alone, among the depths <paramref name="eligible"/> accepts.</summary>
	public IReadOnlySet<uint> Schedule(ulong runSeed, Func<uint, bool> eligible);
}
```

- `MapGenerator.DarkFloors` holds the profile, and its schedule draws from its own stream (`GenerationRandom.DarkFloors`). Eligible floors are ordinary ones: shops and gatekeeper floors stay lit.
- `Level` sets `Lighting.IsDark` once the floor is generated, before the hero arrives. The debug switch still overrides it. Saves need nothing, since the schedule regenerates from the run seed.
- **Never stranded.** The off-hand lights join the loot at every depth (tier 0, low weight) and every shop stocks lights and lamp oil. The run's first dark floor, which the schedule knows, leaves a torch in its arrival room when one fits, so a hero who found no light can still go on, and the player still cannot tell which floor will go dark.
- One to four dark floors a run brackets the game design's 3–5 from below; tune the counts in play. Its open questions (light radius, fuel pacing, enemies responding to light) stay open.

### Lake floors (concept)

Like Brogue's lake levels, a lake floor is built around one or two large bodies of liquid, with rooms on their shores and the route running along the shore and over bridges. It is not designed yet; this records what it needs.

| Realm | Liquid | Per run |
| --- | --- | --- |
| Mines | water: underground lakes under the crystal light | one or two of floors 2–4 |
| Cathedral | lava: the Anchor's melted bedrock | one or two of floors 3–4; the Anchor Sanctum always stands over lava |

- **A lake plan.** A floor profile (a lake layout, name to settle) that carves its lakes first, as smooth blobs in the tile grid, then places rooms around the shores and lets the connector run corridors along them. Where a corridor has to cross, it becomes a bridge. Lake floors are unique plans with a count, so they never share a floor with the labyrinth.
- **Never cut off.** After carving, the walkability check must reach every room and the descent without crossing liquid except by bridges. Cells that would cut the route turn back into shore or bridge; a floor that still fails drops its lake rather than failing (principle 2).
- **Pieces.** The shore tiles for water and lava exist ([PR #176](https://github.com/arabold/rogue-gauntlet/pull/176)). Whole-floor lakes also need plank and stone bridges and chasm-style edges ([floor-plan props](floor-plan-props.md#chasm-and-lake-plan)).
- **Play.** Long sightlines and ranged duels across the water, bridges as choke points, islands for loot, and water sites for water monsters (the monster sessions). Open liquid stops walkers, as pool water does today, and flyers cross it on the air grid. Lava burns what touches it and lights the floor around it, so a dark lava floor still reads.
- **Open:** whether deep water can be waded or swum, lava's damage and burning, and loot islands that only flight or a spell reaches.

### The hellish depths

The Cathedral turns hellish on its final floors. The Anchor's pull has melted the bedrock under the temple, so the priest's halls stand among lava, fire and brimstone, dim and red. Floor 5, the Anchor Sanctum, is where the chain plunges into a lava lake.

- **`hellfire`** on one or two of floors 3–4, and always on 5, switches on scorched and lava-veined walls and obsidian floors (motif-gated surfaces), lava channels and falls from the lava tiles, and brimstone and bone. Lava lake floors fall among these floors.
- **Atmosphere by motif (concept).** Atmosphere and ambient light are per realm today (`Realm.Atmosphere`, `AmbientScale`, `AmbientTint`). Hellfire floors need their own: a dim red ambient, embers and smoke. Proposed: `RealmMotif` gains optional `Atmosphere`, `AmbientScale` and `AmbientTint`, used on floors carrying it.
- **The upper floors stay the faithful's temple** (`temple` styles, candlelight and crystal), so the realm goes from candlelight to hellfire, and the Mines → Cathedral border is unchanged.

### Gear: a different order every run

Each tiered pool deals its tier's entries across its realm's floors 1–4 in an order drawn from the run seed: the deal sets each entry's debut depth for the run, so debuts spread over the floors instead of all landing on the first. Each entry drops from its debut depth to the end of its tier's band. On its debut depth and the next, its weight is multiplied by the pool's `DebutWeight`, so the newest gear turns up early instead of drowning among older pieces. An entry with an authored `MinDepth` keeps it as an anchor (the mining pick in the worked mine); validation keeps anchors inside the band.

```csharp
public partial class LootPool : Resource
{
	/// <summary>Weight multiplier for an equipment entry on its debut depth and the next; 1 turns debuts off.</summary>
	[Export] public float DebutWeight { get; set; } = 3f;
	/// <summary>Whether <paramref name="entry"/> drops at <paramref name="depth"/> in the run of <paramref name="runSeed"/>.</summary>
	public bool IsEligibleAt(LootTableItem entry, uint depth, ulong runSeed);
}
```

The deal draws from a new stream (`GenerationRandom.LootDebuts`, keyed by pool), so every source of a run agrees on it. Loot rolls already know their depth; they now also take the run seed from `RunState`. The class kits are unaffected.

All four mechanisms change seeded generation or loot, so each slice bumps `SaveGame.CurrentVersion`.

## Realm by realm

What builds up over each realm holds in every run; where and whether is drawn. The set-dressing motifs use the motif-gated surfaces of [realm transitions slice 2](realm-transitions-plan.md#floor-gradients-motif-gated-surfaces).

| Realm | Builds up over its floors | Drawn per run | New content |
| --- | --- | --- | --- |
| Garrison (tier 1) | the living keep, then its tombs and decay | rooms, headlines, `undead` and `decay` floors | lights in loot |
| Prison (tier 2) | the jail, the warband, its plunder | rooms, headlines, `warband` and `plunder` floors, the labyrinth on one of floors 2–5 in most runs | `plunder`, the labyrinth boss plan, tier-2 suits and helmets |
| Sewer (tier 3) | slime, then moss, flood and roots toward the Mines | rooms, headlines, where the moss starts, `flooded` floors | `moss`, `roots`, tier-3 helmets |
| Mines (tier 4) | the worked mine, then crystal caves, lakes and ruins | rooms, headlines, how far the worked mine reaches, where the crystals start, one or two lake floors | `worked`, `crystal_depths`, water lake floors, a mining pick, tier-4 suits and helmets |
| Cathedral (tier 5) | the faithful's temple, then hellfire and lava around the Anchor | rooms, headlines, `vampire` and `hellfire` floors, one or two lava lake floors | `temple` and `hellfire` styles, atmosphere by motif, lava lake floors, the Anchor Sanctum over lava, the World-Anchor, tier-5 weapons and helmets |

Dark floors and trap gauntlets fall anywhere along the descent. Gear art fills the empty tiers: body armor exists at tiers 1, 3 and 5 only, helmets are the four tier-1 class hats, and tier 5 has two weapons. Each new piece joins its tier's deal as it lands.

## Affected files

```text
Rooms and motifs
~ scenes/levels/generators/RealmRoom.cs               RunChance
~ scenes/levels/generators/RealmFloor.cs              drops left-out entries; an empty floor offers its whole theme
~ scenes/levels/realms/*.tres                         run chances, motif counts

Special floors
+ scenes/levels/generators/RunSchedule.cs             count per run, spread one per equal band
~ scenes/levels/generators/GauntletProfile.cs         schedules through RunSchedule
~ scenes/levels/generators/UniqueFloorPlan.cs         MinPerRun, MaxPerRun, GatekeeperProfile
+ scenes/levels/generators/DarkFloorProfile.cs        the run's dark floors
~ scenes/levels/generators/GenerationRandom.cs        DarkFloors stream
~ scenes/levels/generators/MapGenerator*.cs           gatekeeper floors take a unique plan's GatekeeperProfile; bounded maze attempts; DarkFloors; the first dark floor's torch
+ scenes/levels/generators/floor_profiles/labyrinth_boss.tres   the maze with the boss_exit goal
+ scenes/levels/generators/dark_floors.tres           one to four from depth 4
~ scenes/levels/level.tscn                            the labyrinth entry (depths 7–10, none or one, gatekeeper form); DarkFloors
~ scenes/levels/Level.cs                              applies the floor's darkness after generation
~ scenes/items/loot/pools/, scenes/shops/             lights at every depth and in every shop

Lake floors and the hellish depths (after a design pass)
+ scenes/levels/generators/layouts/                   the lake layout: lakes first, rooms on the shores, bridges where corridors cross
~ scenes/levels/generators/RealmMotif.cs              Atmosphere, AmbientScale, AmbientTint
~ scenes/levels/Level.cs, lighting/WorldLighting.cs   the floor's motif atmosphere
+ scenes/levels/rooms/props/                          bridges and edges (floor-plan props), hellfire walls, floors and lava pieces
~ scenes/levels/level.tscn, realms/cathedral.tres     lake floor entries, hellfire motif, the sanctum over lava

Gear order
~ scenes/components/LootPool.cs                       the run's deal, DebutWeight, IsEligibleAt with the run seed
~ scenes/levels/generators/GenerationRandom.cs        LootDebuts stream
~ loot roll callers                                   pass the run seed from RunState

Every slice
~ scripts/saves/SaveGame.cs                           bump CurrentVersion
~ tests/                                              a left-out room never appears and an emptied floor still builds; special floors spread their counts over their bands and never share a floor; the labyrinth never lies below depth 10, builds its gatekeeper form there and falls back when the maze fails; dark floors number one to four, spread, never on shops or gatekeeper floors; the first dark floor holds a torch; a tier's deal spreads debuts and differs between runs
~ docs/level-design.md, docs/realm-content.md, docs/game-design.md, docs/stats-and-itemization.md
```

## Slices

1. **Rooms by chance and motifs that move.** `RunChance`, the empty-floor fallback and the motif counts above. Data plus one field; the quickest gain in replay value.
2. **Special floors.** `RunSchedule` under gauntlets, unique plans and dark floors; the unique plan's counts, gatekeeper form and fallback; the labyrinth boss plan, the dark-floor schedule and the light supply.
3. **Gear order.** The run's deal and debut weighting for existing gear.
4. **Surfaces and set dressing.** [Realm transitions slice 2](realm-transitions-plan.md#slices), then `plunder` and `temple`.
5. **Lake floors.** A design pass first (the lake layout, bridges, liquid rules), then water lakes in the Mines.
6. **The Cathedral's floors.** The `temple` and `hellfire` styles, atmosphere by motif, lava lake floors, the Anchor Sanctum over lava and the victory; its gatekeeper and cast come from the monster sessions.
7. **Gear art.** Tier-2 and tier-4 suits, helmets per tier and weight, tier-5 weapons and the mining pick, through the [assets](../../.agents/skills/assets/SKILL.md) workflow, each verified on the rig.

## Verification

- `dotnet build "Rogue Gauntlet.sln"` and `dotnet build "Rogue Gauntlet.csproj" -c ExportRelease`.
- Targeted suites while building, then `GeneratedFloorSweepTest`, `RealmScheduleTest` and the loot suites; the full suite at the end of each slice.
- A sweep over many run seeds and all 25 depths that tallies the rooms and headlines that appeared, the motifs, the labyrinth's depth, the dark floors and each floor's gear debuts. It should show variety between runs, every floor building, the labyrinth spread over 7–10 and never below, lake floors where their bands allow, and one to four dark floors a run.
- In game: several runs through the Garrison and Prison with the debug **Level** tool's **Change floor**.

## Open decisions

1. **How often the labyrinth appears.** Proposed: none or one per run, on one of depths 7–10. One in every run makes it a fixture.
2. **Dark special floors.** Whether a labyrinth or lake floor may also be dark. A dark lava floor lit only by its lava is a strong image; a dark maze may be too much at once.
3. **Where darkness leans.** Even bands spread dark floors over the whole descent. Realm weights could lean them toward the Sewer and the Mines, at the cost of a second rule.
4. **The Cathedral's look.** Recommended: keep the garrison theme, so its rooms stay shared, and give the Cathedral its own walls and floors under a `temple` motif on all five floors: hewn rock, gilt trim and crystal light. The alternative is a new `temple` theme with its own wall family, which means retagging every Cathedral room type and building a structural set.
5. **The Cathedral's gatekeeper** (for the monster sessions). The arc makes the temple's undying priest the Anchor's guardian; the existing Vampire Overlord fits, in place of the [roster plan's](realm-monster-roster-plan.md#open-decisions) lich.
6. **Armor scope.** Body armor was cut to ten suits. Filling tiers 2 and 4 adds six suits, and helmets for tiers 2–5 add twelve pieces. Helmets alone (cheaper, one mount) would still give every realm new armor.
