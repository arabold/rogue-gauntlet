# World atlas and content placement

Status: slices 1 (the atlas, look and motif tags, the floor's place) and 2 (the audit and the world report) implemented; slice 3 implemented (room placements, run chances, moving motifs, and motif-gated walls, floors and corridors); slice 4 implemented for packs (one catalog, placements with an afterwards share, room tags); slice 5a (gear bands from the atlas, gear coverage in the audit) 5b (loot rolls on the floor's place, loot entries as placements) and 5c (the gear deal, item-roll placements, gear bands read by the balance tools) implemented; reading pack windows from the catalog and slice 6 proposed. The game world is described once, and every piece of content says where it belongs in that one vocabulary. Every system that draws content asks the same question: how likely is this content on this floor? This plan is the foundation the [realm transitions](realm-transitions-plan.md), [floor progression](floor-progression-plan.md) and [realm monster roster](realm-monster-roster-plan.md) plans build on. It covers rooms, styles, props, plans, special floors, monsters, items, affixes and traps. The [realm arc](../realms-and-monster-design.md#the-realm-arc) is the world it describes.

## The problem

Where and when content appears is written in six vocabularies, each owned by a different system, and kept consistent by hand:

| Vocabulary | Written as | Used by |
| --- | --- | --- |
| Look (theme) | strings in fields named `Realms` | `RoomDefinition`, `WallStyle`, `FloorStyle`, `FurnishingStep` |
| Realm-relative floor windows | `FirstFloor`–`LastFloor` | `RealmRoom`, `RealmMotif`, `FloorPlanChoice`, `ShopPlacementProfile.Floor` |
| Absolute depths | `MinimumDepth`, `MinDepth`, `FirstDepth`… | `MobSpawnEntry`, `LootTableItem`, `Affix`, `QualityLevel`, `TriggeredTrapProfile`, `UniqueFloorPlan`, `GauntletProfile`, `FountainProfile`, `ThreatProfile`, `Realm` |
| Tier → depth bands | `TierDepthBands`, written by `simulate.py derive` from `tier_intro` | weapons, armor, jewelry |
| Motifs | strings | `RealmMotif`, `RealmRoom.Motif`, `FurnishingStep.Motifs` |
| Per-run counts | `MinPerRun`/`MaxPerRun`, `MinimumFloors`/`MaximumFloors` | gauntlets, fountains, motifs |

On top of these, content points at other content to say where it goes. A realm lists its rooms and its packs. A monster's spawn profile (`MonsterSpawnProfile`) lists room types. The balance model copies every pack's depth window into `params.py`, and `realm-content.md` copies the realm schedules into tables.

So a small change ripples:

- **Adding a monster** touches its definition, every realm factory that should field it, `params.py`, a spawn profile naming room types, and the docs.
- **Adding a room** touches its type, each realm schedule, the spawn profiles that should prefer it, and the docs.
- **Lengthening or reordering a realm** breaks every absolute depth in encounters, loot, traps and special floors.

Nothing reports content that can never appear, which is how the mossy and overgrown walls stayed dead. Nothing shows where content does land either, which is how the crystal wall accents reached the Mines' first floor unnoticed.

## The model

Three ideas describe the whole world:

1. **The atlas** says what the places are. One resource lists the realms in order and the run's features. For any floor of a run it answers where we are: the tier (the realm's position in the descent), the floor within the realm, the look, and the floor's tags.
2. **Placements** say where content belongs. Every piece of content carries one profile that answers four questions:
   - **Where:** which tags it needs, likes or avoids.
   - **When in the realm:** a floor window.
   - **How deep:** a tier band.
   - **How often:** weight, run chance and debut.
3. **Features** say what varies from run to run. A feature puts a tag on some floors of a run, by count and spread: motifs, dark floors, the labyrinth, lakes, hellfire, gauntlets.

Everything else stays where it is. Room assembly, encounter budgets, loot quantities, item numbers and the balance model keep their mechanics; only "where and how often" moves into the shared model.

Five rules keep it consistent:

1. **Content never names other content to say where it goes.** No realm lists of rooms or packs, and no monster profiles naming room types. Content names tags and coordinates; rooms carry tags of their own.
2. **Nothing authors a raw depth.** Content speaks in tiers and realm floors, and depths derive from the atlas.
3. **How often is always a probability:** weight × run chance × tag preferences × debut. Only roles are guaranteed: the entrance, the descent and the gatekeeper's hall.
4. **Derived data is generated, never mirrored.** Gear bands, balance-model inputs and the per-realm tables are computed from placements.
5. **The audit runs in the tests.** A change that leaves a floor without wall styles, packs or loot fails fast. So does content that can never appear.

### Places at two scales: floors and rooms

A floor is a place with tags, and so is a room. Rooms carry tags of their own (`graves`, `cavern`, `barracks`, `water`), and the same placement questions work at both scales:

- **Which content a floor draws** is decided against the floor's place: its tier, realm floor, look, motifs and features.
- **Where on the floor it stands** is decided against the rooms the floor actually built. Content that prefers room tags goes to rooms carrying them; when the floor built none, its weight drops by the content's own share.

This is how monsters stay free of realms. A monster group is never tied to a realm unless its placement requires one:
- Its tier band says how deep it is fair, and `AfterwardsWeight` lets it keep turning up below its band.
- Its preferred tags say where it feels at home: a realm (`prison`), a motif (`undead`), a feature (`lake`), rooms (`graves`).

Skeletons favour graves wherever graves are built, bats favour caverns in any realm, and a new room with the `graves` tag draws the undead without any monster changing. The spawn profiles (`MonsterSpawnProfile`) already do the room half with room types; moving them to room tags is the only change they need.

### One-off content

Content can belong to a single kind of floor by requiring its feature: an amulet that only the labyrinth holds requires `labyrinth`. Guaranteed content stays limited to roles. A later side quest (fetch an item, slay a monster) would be a feature that adds a role to its floor: an objective item or monster the floor must place, as it must place the gatekeeper's hall.

## Types

Proposed names, under `scenes/world/`. Every resource is `[Tool, GlobalClass]`, because tool scripts such as `RoomType` export them. The atlas is a resource the `MapGenerator` and the harnesses export, not an autoload or registry.

```csharp
public enum WorldTagKind { Look, Realm, Motif, Feature, Room }
public enum DebutRule { None, Boost, Staggered }
public enum FloorRole { Ordinary, Shop, Gatekeeper }

/// <summary>One word of the world's vocabulary: a look (garrison), a realm (prison), a motif (undead), a feature
/// (dark, lake, labyrinth) or a room character (graves, cavern). Content refers to the resource, so a renamed or
/// mistyped tag cannot exist.</summary>
public partial class WorldTag : Resource
{
	[Export] public string Id { get; set; } = "";
	[Export] public WorldTagKind Kind { get; set; }
}

/// <summary>Where one piece of content belongs and how often. Every question it does not set is open: no tags means
/// any place, no window means any floor, no band means any depth.</summary>
public partial class PlacementProfile : Resource
{
	[ExportGroup("Where")]
	[Export] public WorldTag[] Requires { get; set; } = [];   // all must be on the floor
	[Export] public WorldTag[] Prefers { get; set; } = [];    // each present multiplies by PreferWeight
	[Export] public WorldTag[] Avoids { get; set; } = [];     // any present rules it out
	[Export] public float PreferWeight { get; set; } = 3f;
	[ExportGroup("When in the realm")]
	[Export] public int FirstFloor { get; set; } = 1;         // realm floor window
	[Export] public int LastFloor { get; set; } = 0;          // 0 = the realm's last
	[ExportGroup("How deep")]
	[Export] public int FromTier { get; set; } = 0;           // 0 = no band
	[Export] public int FromFloor { get; set; } = 1;
	[Export] public int UntilTier { get; set; } = 0;          // 0 = open-ended
	[Export] public int UntilFloor { get; set; } = 0;
	[Export] public float AfterwardsWeight { get; set; } = 0; // share beyond the band: returning monsters, lingering gear
	[ExportGroup("How often")]
	[Export] public float Weight { get; set; } = 1f;
	[Export] public float RunChance { get; set; } = 1f;       // drawn once per run and content
	[Export] public DebutRule Debut { get; set; }             // None, Boost (first floors of the band weigh up), Staggered (the run deals the first floor)
	[Export] public WorldTag BuildLook { get; set; }          // borrowed content: built in this look instead of the floor's

	/// <summary>The content's weight on <paramref name="place"/>; 0 rules it out. Draws (run chance, staggered debut)
	/// come from the run seed keyed by <paramref name="contentKey"/>, so every floor of a run agrees.</summary>
	public float WeightAt(FloorPlace place, string contentKey);
	public string[] Validate(WorldAtlas atlas);
}

/// <summary>A run-varying tag: the run draws how many floors carry it and spreads them over the floors it may hold.</summary>
public partial class FloorFeature : Resource
{
	[Export] public WorldTag Tag { get; set; }
	[Export] public PlacementProfile Eligible { get; set; }   // where it may land (tags, window, band); weight unused
	[Export] public int MinPerRun { get; set; } = 1;
	[Export] public int MaxPerRun { get; set; } = 1;
	[Export] public bool PerRealm { get; set; }               // counts per realm (motifs) or per run (dark floors)
	[Export] public bool Exclusive { get; set; }              // never shares a floor with another exclusive feature
	[Export] public FloorProfile Plan { get; set; }           // replaces the floor's plan (labyrinth, lake)
	[Export] public FloorProfile GatekeeperPlan { get; set; } // its form on a gatekeeper floor; null keeps it off them
	[Export] public FloorLighting Lighting { get; set; }      // dark, or an atmosphere and ambient (hellfire)
}

/// <summary>How a floor is lit: the realm's atmosphere and ambient, or a feature's override.</summary>
public partial class FloorLighting : Resource
{
	[Export] public bool Dark { get; set; }
	[Export] public AtmosphereProfile Atmosphere { get; set; } // null keeps the realm's
	[Export] public float AmbientScale { get; set; } = 1f;
	[Export] public Color AmbientTint { get; set; } = Colors.White;
}

/// <summary>The world: realms in descent order, the run's features and the gear rule. Depths derive from the order.</summary>
public partial class WorldAtlas : Resource
{
	[Export] public Realm[] Realms { get; set; } = [];
	[Export] public FloorFeature[] Features { get; set; } = [];
	/// <summary>Floors a gear tier keeps dropping into the next realm (today's eight-depth bands: three).</summary>
	[Export] public int GearOverlapFloors { get; set; } = 3;

	public FloorPlace Place(uint depth, ulong runSeed);
	public WorldRun Plan(ulong runSeed);                      // every floor's place for the run, computed once
	public string[] Validate();
}

/// <summary>Every floor's place for one run, from the run seed alone.</summary>
public sealed class WorldRun
{
	public FloorPlace PlaceAt(uint depth);
	public IReadOnlyList<uint> DepthsWith(WorldTag tag);       // e.g. the run's first dark floor
}

/// <summary>The one runtime answer to "where are we": built once per floor, read by every system.</summary>
public sealed class FloorPlace
{
	public uint Depth { get; }
	public int Tier { get; }                                  // the realm's position in the descent, from 1
	public int Floor { get; }                                 // the floor within the realm, from 1
	public Realm Realm { get; }
	public WorldTag Look { get; }
	public IReadOnlySet<WorldTag> Tags { get; }               // look, realm, motifs and features on this floor
	public FloorRole Role { get; }                            // Ordinary, Shop, Gatekeeper
	public FloorProfile PlanOverride { get; }                 // from an exclusive feature
	public FloorLighting Lighting { get; }                    // the realm's, overridden by features
	public ulong RunSeed { get; }
	public bool Has(WorldTag tag);
}
```

What changes on existing types:

| Type | Today | With placements |
| --- | --- | --- |
| `Realm` | `FirstDepth`/`LastDepth`, `Theme` string, `Rooms`, `Motifs`, `FloorPlans` | `FloorCount`, `Look` and `Tags`, its corridors, atmosphere, shops, gatekeeper and boss plan; motif features. Depths are computed. |
| `RoomDefinition` | `Realms` strings; realm schedules place it | `Placements` (one or more; the highest weight counts), `Tags` (room character: graves, cavern, barracks), `Role` (ordinary or headline) |
| `WallStyle`, `FloorStyle`, `FurnishingStep`, `CorridorStep`, `Placeable` | `Realms`, `Motifs` strings, `Weight` | `Placement` |
| `FloorPlanChoice` | window and weight on the realm | `Placement` on the plan entry |
| `MobSpawnEntry` | absolute depths, per-realm factory, `ReturningWeight` | `Placement` with a tier band and `AfterwardsWeight`; one pack catalog |
| `MonsterSpawnProfile` | room types in order | room tags in order (`graves` before `crypt`), so new rooms with the tag attract the monster |
| `LootTableItem`, `Affix`, `QualityLevel`, `TriggeredTrapProfile` | absolute depths, `TierDepthBands` | `Placement`; an equipment entry's band defaults to its item tier plus `GearOverlapFloors` |
| `UniqueFloorPlan`, `GauntletProfile`, `FountainProfile`, `RealmMotif` | separate schedulers | `FloorFeature` through one `RunSchedule` (gauntlets keep their room deal) |

Contracts:

- A placement is optional everywhere: null means open, so a prop that its step already chooses needs none.
- `WeightAt` returns 0 when a required tag is missing, an avoided tag is present, the floor is outside the window, or the depth is past the band with no `AfterwardsWeight`. It also returns 0 when the run left the content out. Otherwise it returns the weight times the preferences, debut and afterwards shares. It never throws and draws only from the content's own stream.
- Content keys are stable IDs (`RoomDefinition.Id`, monster IDs, item type IDs), falling back to the resource path. Renaming a file therefore changes that content's draws; the save version is bumped anyway.
- A preview without a run (the room and map harnesses) builds a `FloorPlace` from the realm, floor and tags its pickers select, so previews and floors evaluate identically.
- Saves store nothing new: places and feature schedules regenerate from the run seed.
- Validation: tags are resource references, bands and windows must lie inside the atlas, features need a tag, and an exclusive feature with a plan must name a valid one. A category no floor can fill is an audit error, not a crash: the floor falls back as each system does today (an empty room offer takes the look's whole pool, and a step with nothing to place places nothing).

## Call order

```text
MapGenerator.PrepareFloor(depth)
├─ run = Atlas.Plan(runSeed)                       // once per run; every floor of the run agrees
│    ├─ realms in order → tier, floor and depth spans (no authored depths)
│    └─ RunSchedule, each feature from its own stream, in claim order:
│         exclusive features with plans (labyrinth, lakes) → gauntlets → per-realm motifs → dark and lighting features
├─ place = run.PlaceAt(depth)                      // tags, role, plan override, lighting
├─ plan = place.PlanOverride ?? weighted(realm plans by Placement.WeightAt(place))
├─ rooms = catalog narrowed once per floor by WeightAt(place) > 0     // RoomPool.ForFloor
│    └─ each room's build look: Placement.BuildLook ?? place.Look      // borrowed and descent rooms
├─ assembly: styles, steps and props filtered and weighted by WeightAt(place)
├─ encounters: packs weighted by WeightAt(place); in-floor placement by room tags
└─ loot: entries weighted by WeightAt(place)
Level, after generation: Lighting from place.Lighting (dark, atmosphere, ambient)
```

Invariant: a floor reads its place only from `Atlas.Plan`. No system computes its own realm, floor number or motifs.

## Derived instead of mirrored

- **Depths** come from the realm order and `Realm.FloorCount`.
- **Gear bands** come from an item's tier and `GearOverlapFloors`; `TierDepthBands` goes away.
- **Balance inputs.** The balance tools read the atlas's `.tres` files directly ([`world.py`](../../scripts/balance/world.py)), so no headless export is needed: the gear bands come from there in place of the hand-kept `tier_intro` (5c). The pack windows are still the model's (`params.PACKS`, written into the catalog by `derive`); reading them from the catalog instead would change the model's floor costs, since the catalog no longer follows the model's archetype packs one for one. The model keeps deriving numbers (stats, damage, budgets) and writing them back as today.
- **The world report.** A generated page lists, per realm and floor, the tags a floor can carry and the rooms, styles, plans, packs and gear that can appear there, with their weights. `realm-content.md` keeps the intent and links the report instead of hand tables.

## The audit

One sweep over the atlas, run by a test and printable from the map harness:

- **Coverage:** every floor coordinate, under every feature combination it can carry, has at least one eligible wall style, floor style, room, plan, pack and loot entry per category, in its look.
- **Dead content:** placeable content no floor can draw. The mossy walls would have been listed.
- **Novelty:** over many run seeds, what each floor shows for the first time in the run, for the [floor progression](floor-progression-plan.md) rule.

## Affected files

```text
Slice 1: the atlas, tags and the floor's place (behavior-neutral; implemented)
+ scenes/world/WorldTag.cs                            looks and motifs, equal by ID
+ scenes/world/tags/{looks,motifs}/*.tres             garrison, sewer, jungle; undead, decay, warband, flooded, crystals, vampire
+ scenes/world/WorldAtlas.cs, world_atlas.tres        the realms in order with the labyrinth, gauntlets and fountains; depths computed
+ scenes/world/FloorPlace.cs                          depth, realm floor, motifs and the descent room's look and motifs
~ scenes/levels/generators/Realm.cs                   FloorCount and Look; motif draws per floor (MotifsByFloor)
~ scenes/levels/generators/MapGenerator*.cs           Atlas replaces Realms, UniqueFloorPlans, Gauntlets and Fountains; CurrentPlace
~ scenes/levels/generators/RealmFloor.cs              built from the floor's place
~ RoomDefinition, WallStyle, FloorStyle, FurnishingStep, RealmRoom, RealmMotif, Room, RoomPool, RoomAssemblyOptions
                                                      `Realms`/`Theme`/`Motifs` strings become `Looks`/`Look`/`Motifs` tags (120 resources migrated, no aliases)
~ scenes/levels/level.tscn, harnesses, menu stage, tests

Left for later slices: realm, feature and room tags, `WorldRun` and `RunSchedule` (slice 6), and the place's role, plan
override and lighting (slices 3 and 6).

Slice 2: the report and the audit (behavior-neutral; implemented)
+ scenes/world/WorldAudit.cs                          surveys every realm floor; gaps, dead content, stand-ins; Report()
~ scenes/debug/maps/MapGenerationHarness.cs           World report button: writes user://world_report.md
+ tests/WorldAuditTest.cs                             the shipped world has no gaps; a planted gap and dead look are found

The audit fails tests on gaps only. Dead content and stand-ins are printed until slice 3 resolves today's list (the
mossy and overgrown walls, unused look variants of seven rooms, the gatekeeper hall's Mines variant, the Cathedral's
stand-in encounters); then dead content fails too.

Slice 3: placements on rooms, then motif-gated styles (implemented)
+ scenes/world/PlacementProfile.cs                    required tags, realm floor window, weight, run chance, headline
+ scenes/world/tags/realms/*.tres, Realm.Tag          tags compare by kind and ID, so the Garrison realm is not the garrison look
~ RoomDefinition.Placements; RealmFloor               floors draw placed rooms from the room pool's catalog
- RealmRoom, Realm.Rooms                              75 schedule entries moved onto 53 rooms; 20 rooms joined the pool
~ scenes/levels/realms/*.tres                         motif counts move (decay, warband, flooded, crystals, vampire)
~ scenes/levels/rooms/room_types/*.tres               placements, run chances for flavour rooms
~ WallStyle, FloorStyle, CorridorStep                 Motifs, one rule (WorldTag.Suits); rooms keep a motif-free style per look
~ DungeonTileFactory                                  MotifWalls: the first family the floor's motifs pick replaces Walls
~ FloorPlace                                          DescentMotifs: the descent room builds with the floor below's motifs
~ scenes/levels/realms/{sewer,mines}*.tres            moss, roots, worked, crystal_depths; motif corridors, crystal and growth steps
Styles, steps and plans keep their looks, motifs and windows as their placement: a full PlacementProfile on them would
add no capability yet. Room tags come with slice 4.

Slice 4: placements on packs (implemented)
+ EncounterCatalog, MonsterPack                       one catalog; each pack owns a placement per realm it belongs to
- RealmEncounterFactory, MobSpawnEntry                no realm lists packs; the fallback chain is gone
+ RealmEncounterProfile, Realm.Encounters             nest, gatekeeper and mimic stay with the realm
~ PlacementProfile                                    AfterwardsWeight: returning packs, at a third today
~ EncounterCatalog.ReturningShare                     returning packs hold at most a quarter of a floor's draw weight
~ MobFactory                                          plans and draws for a FloorPlace, which carries its atlas
~ MonsterSpawnProfile, RoomDefinition.Tags            room tags (graves, crypt) instead of room types
~ scripts/balance/content.py                          audits the placements against params.PACKS
The move left floors unchanged (fingerprints of every depth matched main, monster scenes included); the returning share
then took earlier realms' monsters from 40% to 19% of the Sewer's and from 51% to 24% of the Mines' spawns. The balance model still owns the
pack windows (params.PACKS, written by derive); reading them from an export instead moves to slice 5 with the gear bands.

Slice 5a: gear bands from the atlas and gear coverage (implemented)
+ WorldAtlas.GearOverlapFloors, GearBand              a tier drops through its realm and three floors of the next
~ scripts/balance/content.py                          derive writes tier_depth_bands.tres from the atlas; reports tier_intro drift
~ WorldAudit                                          bands that drift from the atlas are a gap; a "Gear by depth" table and
                                                      Coverage findings for gear slots some depths cannot fill
Pools cannot reference the atlas: atlas → realm → shop keeper → shop stock pools → atlas is a resource cycle. The
mirror went in 5b, once loot rolls received the floor's place and pools read the bands through it.

Slice 5b: loot rolls know their floor (implemented)
~ LootTable, LootPool, LootTableComponent, ShopComponent, MapGenerator.Loot   roll with the floor's FloorPlace (Level.Place)
- scenes/items/quality/TierDepthBands.cs, tier_depth_bands.tres       pools that drop by tier read WorldAtlas.GearBand
~ PlacementProfile                                    a band across realms: from a realm's floor to a realm's floor
~ LootTableItem                                       its depth window becomes a Placement (band, tags, run chance)
~ scripts/balance/content.py                          derive writes potion bands as placements; loot only reports drift
Every loot pool and table offered the same entries, weights and quantities at depths 1–30 before and after.

Slice 5c: the gear deal (floor progression plan, "Gear order"), affix and quality windows in tier terms, and gear bands
read by the balance tools (implemented); pack windows from the catalog (open)
~ LootPool                                            deals each tier's pieces of one kind over the realm's first floors
~ WorldAtlas.GearDebutFloors, GearDebut               four floors; the first piece of every kind on the first
~ SaveGame.CurrentVersion                             136: debuts change which gear drops
~ Affix, QualityLevel                                 depth windows become placements in tier terms (behavior-neutral)
~ ItemFactory, LootRoller, EquipmentRollTable, QualityLadder   roll equipment for the floor's FloorPlace
~ IDebugWorld.Place, DebugArena.Atlas                 the debug spawner rolls on a floor of the world
~ scripts/balance/content.py                          derive writes curse bands as placements
+ scripts/balance/world.py                            the atlas for the balance tools; the model's tier depths read it
~ scripts/balance/params.py                           tier_intro and tier_band go: the atlas sets them

Slice 6: features
~ UniqueFloorPlan, GauntletProfile, FountainProfile, RealmMotif → FloorFeature
~ scenes/levels/Level.cs, lighting/WorldLighting.cs   place.Lighting: dark floors, hellfire atmosphere

Every slice that changes draws
~ scripts/saves/SaveGame.cs                           bump CurrentVersion
~ docs/level-design.md, docs/realm-content.md, ARCHITECTURE.md (once the model lands)
```

## Slices

1. **The atlas, tags and the floor's place.** Neutral. Proven by fingerprinting floors on `main` and the branch: every floor must match. From here on, no system computes where it is by itself.
2. **The report and the audit.** Neutral. They show today's gaps and dead content before anything moves.
3. **Rooms, styles, steps and plans.** The first behavior change. It carries the floor-progression rooms by chance and moving motifs, and the transitions plan's motif-gated surfaces.
4. **Packs**, together with the monster sessions. It folds in the returning packs and the spawn profiles' room preferences, and gives the balance model its export.
5. **Loot.** Gear bands (5a), loot rolls on the floor's place with placements (5b), debuts from the run's deal, affix and quality bands and the balance export (5c). Tag preferences such as lamp oil on dark floors come with dark floors in slice 6.
6. **Features.** The labyrinth, lakes, dark floors, hellfire and gauntlets on one schedule, with lighting overrides.

Slices 3–6 each move one family, so a mistake stays local. Each runs the audit and the generation sweeps before it lands. The plans that depend on this one name the slice they need: floor progression and transitions need 3 and 6, the roster plan 4, and gear debuts 5.

## Verification

- `dotnet build "Rogue Gauntlet.sln"` and `dotnet build "Rogue Gauntlet.csproj" -c ExportRelease`.
- Slices 1–2: floor fingerprints of `main` and the branch match for several seeds at every depth.
- Every slice: `WorldAuditTest`, `GeneratedFloorSweepTest`, `RealmScheduleTest` and the suite of the family it moves; the full suite at the end.
- Slices 4–5: `simulate.py audit` clean from the export, with the same targets as before the move.
- Unit tests of `PlacementProfile.WeightAt` and `RunSchedule` (plain C#, no engine): each question rules content out on its own, run chance and debuts agree across floors of a run, and schedules keep counts and spread.

## Decided

1. **Rooms own their placements** (2026-11-30). Adding a room is one file, and the generated report replaces the realm schedules as the per-realm overview.
2. **Tags are resources** (2026-11-30), like `StatusCondition`: no typos, safe renames, pickable in the Inspector, and room for more information later.
3. **The atlas owns where gear appears** (2026-11-30): gear bands come from `GearOverlapFloors` and item placements, and the balance model reads them through the export. Gear can also belong to one kind of floor (one-off content above).
4. **The world report is generated on demand** for now, from the map harness's **World report** button, so no committed copy goes stale. A committed copy with a test that fails when it is stale can follow if the report should show up in reviews.
5. **One catalog of monster packs** (2026-11-30). Each pack owns its placements like a room; gatekeepers, nests and mimics stay with their realms. Monsters are never locked to one realm: a placement's afterwards share keeps them returning below it.

## Open decisions

None for slices 1–4. Floor-scale preferences for packs (a motif or feature weighing a pack up rather than requiring it) wait until the monster sessions need them; requiring a motif already binds a pack to it.
