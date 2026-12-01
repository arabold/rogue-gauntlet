# Realm transitions

Status: slices 1 (descent rooms in the next realm's look) and 2 (floor gradients for the Sewer → Mines border) implemented, as [level design](../level-design.md#current-generation) and [realm content](../realm-content.md#motif-driven-set-dressing) describe. Slice 2 landed on the [world atlas](world-placement-plan.md): motifs are world tags, the rule is `WorldTag.Suits`, and the descent room's motifs come from `FloorPlace.DescentMotifs` rather than a `RealmFloor.MotifsOf`. Slice 3 (borrowed rooms) is next; it becomes placements of rooms built in a neighbour's look. Before slice 1, three of the four realm borders changed the whole look at once, on the stairs. This plan spreads each change over the floors around the border: a realm's look builds up over its floors instead of arriving whole, and rooms built in a neighbouring realm's look mark the hand-off. The Sewer → Mines border comes first. The borders follow the [realm arc](../realms-and-monster-design.md#the-realm-arc), and [floor progression](floor-progression-plan.md) places each floor's debuts around them. Slices 2 and 3 are built on the [world atlas and content placement](world-placement-plan.md) model: motif-gated surfaces are placements that require a motif tag, and borrowed rooms are placements with a build look. [Level design](../level-design.md#current-generation) describes themes, realm schedules, motifs and floor preparation; [realm content](../realm-content.md) lists each realm's floors. This plan resolves open decision 3 (bridging rooms) of the [realm content pacing plan](realm-content-pacing-plan.md#open-decisions).

## Today

A floor builds every room, wall, floor, furnishing and corridor in its realm's theme, so the look changes completely between the last floor of one realm and the first floor of the next:

| Border | Theme | What already bridges it |
| --- | --- | --- |
| Garrison → Prison (5 → 6) | garrison → garrison | One look; prison rooms on the Garrison's floors 4–5 |
| Prison → Sewer (10 → 11) | garrison → sewer | The prison lock-up on the Sewer's first floor (in the sewer look); some wall styles are shared |
| Sewer → Mines (15 → 16) | sewer → jungle | The descent room (slice 1); nothing else |
| Mines → Cathedral (20 → 21) | jungle → garrison | The descent room (slice 1); loosely, the ruined shrine and temple hall on the Mines' floors 4–5 (in the jungle look) |

Monsters already carry over: from the next realm on, earlier packs come back at a third of their weight.

The Sewer → Mines border breaks hardest, and on more than the look:

- **Layout.** The Sewer builds packed floors of about 28 rooms. The Mines' first floor is three times in four a sparse floor of 8 rooms joined by long tunnels.
- **Walls.** Every Mines room and corridor uses `cave_walls`, from the first floor on.
- **Crystals.** The `crystals` motif starts on the Mines' floor 3, and it already gates the crystal props in rooms. But `cave_walls` carries crystal accents (about one straight wall in fifteen), and the corridors' hallway decor places crystal veins, on every Mines floor. So the realm's signature shows on its first floor.
- **Unused growth.** The mossy and overgrown wall styles are tagged for the jungle theme, but only Cathedral rooms list them, and the Cathedral builds in the garrison theme. They never build. Nothing grows in the Sewer either: the ruins and the gatekeeper hall carry plant steps (ferns, broadleaf, roots, mushrooms) for the jungle look only, and the courtyard, whose plants suit every look, appears only on the Cathedral's cloister floors. All the plant props live in Mines rooms.

## Goal

When the look changes, the change takes several floors, with the stairs as the hand-off point:

1. **Gradients.** A realm's look builds up over its floors. Its first floors stay close to the realm above, and its signature (the Mines' crystals) peaks on its deepest floors. The realm above leans toward the next one on its last floors (the Sewer grows over before the Mines).
2. **Forward rooms.** The last floors of the old realm show a room or two in the new look.
3. **The gate.** On the old realm's last floor, the descent room, behind the gatekeeper where there is one, is built in the new look. The rooms at the top and bottom of the stairs match, so going back up arrives in a matching room too.
4. **Leftover rooms.** The new realm's first floor arrives in its own look and keeps a room or two in the old look.

Atmosphere and ambient light stay the floor's own, so each borrowed room reads as one place surrounded by the realm around it.

## Design

### A room's build theme

Room assembly already takes its theme per room (`RoomAssemblyOptions.Realm`, which selects `RoomType.WallsIn`, `FloorsIn` and `StepsIn`), but every layout passes the floor's theme. The change: the floor's room pool decides each definition's **build theme**, and layouts stop naming it.

- **Descent rooms (derived, no authoring).** On a realm's last depth, the definitions in the pool's `Exits` (whether `CreateExit` places them or a group's exit member, such as `boss_exit`'s) build in the theme of the realm below. Where the themes match (Garrison → Prison, and the Cathedral carrying on below depth 25), nothing changes. The rule follows the order of `MapGenerator.Realms`, so reordering realms needs no data edits.
- **Borrowed rooms (authored).** A realm schedule entry may name another theme (`RealmRoom.Theme`). The scheduled room is then built in that look over the entry's window, as an ordinary room or a headline candidate. Validation checks the room against the entry's theme instead of the realm's.
- **Reading in their own look (both kinds, landed with slice 1).** Many styles suit several themes: the exit room's stone walls and flagstones suit both the garrison and the sewer. So a room built in another look prefers the wall and floor styles its floor's theme does not use (`RoomAssemblyOptions.Contrast`), and falls back to all of them when every style is shared. The floor's wall pass used to rebuild every room corner, and the half walls beside it, from the corridor family, which swamped a small room in another family. It now keeps the room's own family (`Room.Walls`) wherever only that room's tiles need the wall (`BoundaryWallBuilder.Build`'s `familyOf`). Where corridor walls meet the room, the corridor family still stands. Rooms in the floor's own look are untouched.

Theme resolution draws no randomness and uses no new stream. Floors without descent or borrowed rooms build the same floors as before, and every layout attempt of a floor agrees on the themes.

### Floor gradients: motif-gated surfaces

Motifs already put rooms (`RealmRoom.Motif`) and furnishing steps (`FurnishingStep.Motifs`) on some floors of a realm. Slice 2 extends the same rule to the surfaces, so walls, floors and corridors can change from floor to floor within a realm:

- **Wall and floor styles** get `Motifs`: a style that names motifs builds only on floors carrying one of them; a style without motifs builds everywhere, as today. `RoomType.WallsIn` and `FloorsIn` filter by the floor's motifs (`RoomAssemblyOptions.Motifs`, which `RoomPool.CreateFrom` already fills from the floor), before `Contrast` narrows them.
- **Corridors** keep one family per floor, so the boundary wall pass is unchanged. `DungeonTileFactory` gets an ordered `MotifWalls` list: the first style whose motif the floor carries replaces `Walls` on that floor. Order decides overlaps, and no randomness is drawn.
- **Corridor steps** get `Motifs` too, so a step such as crystal veins in hallways runs only on floors carrying its motif.
- One rule for all four: `RealmMotif.Suits(string[] required, IReadOnlySet<string> motifs)`. Previews without motifs (null) take everything, as furnishing steps do today.

Motifs, not floor numbers, gate the styles, because styles are shared between realms while floor numbers count within one realm. A motif's window and per-run count already let a gradient start on floor 2 in some runs and floor 3 in others. Two entries of one motif add up: one covering floors 3–5, one covering floor 2 with a count of 0–1.

A room built in another look takes the motifs that look carries across the border (`RealmFloor.MotifsOf`): a descent or forward room takes the realm below's first-floor motifs, and a leftover room the realm above's last-floor motifs. So the depth-15 descent room builds in the timbered `mine_walls` of the floor below it, and the Mines' leftover drain tunnel in the mossy, rooted sewer of the floor above. Motifs are drawn per realm from the run seed, so both sides of the stairs agree. A borrowed entry's theme names its neighbour: the realm below's when it matches, otherwise the realm above's.

### Types and signatures

```csharp
public partial class RealmRoom : RealmContent
{
	/// <summary>The theme the room is built in on this realm's floors; empty builds it in the realm's own.</summary>
	[Export] public string Theme { get; set; } = "";
}

public partial class RealmMotif : RealmContent
{
	/// <summary>Whether content needing <paramref name="required"/> (any one of them; none means every floor) appears on a
	/// floor carrying <paramref name="motifs"/>; null (previews) takes everything.</summary>
	public static bool Suits(string[] required, IReadOnlySet<string> motifs);
}

public partial class WallStyle : Resource   // FloorStyle and CorridorStep alike
{
	/// <summary>Floor motifs this style needs, any one of them; none means every floor.</summary>
	[Export] public string[] Motifs { get; set; } = [];
}

public partial class RoomType : RoomDefinition
{
	public WallStyle[] WallsIn(string realm, IReadOnlySet<string> motifs = null);
	public FloorStyle[] FloorsIn(string realm, IReadOnlySet<string> motifs = null);
}

public partial class DungeonTileFactory : Resource
{
	/// <summary>Corridor walls for floors carrying a motif: the first whose motif the floor carries replaces Walls.</summary>
	[Export] public WallStyle[] MotifWalls { get; set; } = [];
	public WallStyle WallsFor(IReadOnlySet<string> motifs);
}

public sealed class RealmFloor
{
	/// <summary>The theme this floor's descent room is built in: the next realm's on a realm's last depth when it
	/// differs from this realm's, otherwise null.</summary>
	public string DescentTheme { get; }
	/// <summary>The theme <paramref name="definition"/> is built in when this floor's schedule draws it: its entry's
	/// <see cref="RealmRoom.Theme"/>, or the realm's.</summary>
	public string ThemeOf(RoomDefinition definition);
	/// <summary>The motifs <paramref name="definition"/> is built with: the realm below's first-floor motifs for a
	/// descent or forward room, the realm above's last-floor motifs for a leftover room, otherwise this floor's.</summary>
	public IReadOnlySet<string> MotifsOf(RoomDefinition definition);
	/// <summary>Slice 1 takes the descent theme; slice 2 replaces it with the neighbouring realms, which give both the
	/// descent theme and the motifs across each border.</summary>
	public static RealmFloor Create(Realm realm, uint depth, ulong runSeed, Func<int, bool> reserved, Realm above = null, Realm below = null);
}

public partial class RoomPool : Resource
{
	/// <summary>The theme <paramref name="definition"/> is built in on this view: an exit on a descent floor takes the
	/// floor's descent theme, a scheduled room its entry's, and anything else this view's (null on the authored pool).</summary>
	public string ThemeOf(RoomDefinition definition);
	/// <summary>This view's theme when the definition builds in another look; null otherwise.</summary>
	public string ContrastOf(RoomDefinition definition);
}

public partial class Room : Node3D
{
	[Export] public string Theme { get; set; }     // the look that built the room
	[Export] public WallStyle Walls { get; set; }  // the wall family that built it
}
```

`RealmFloor.ThemeOf` lands with slice 3; until then a scheduled room builds in the realm's theme.

Contracts:

- `RoomPool.Offers` and the group candidate filter (`RoomAssembler.CandidateDefinitions`) check each definition against its own build theme.
- `RoomPool.CreateFrom` fills `RoomAssemblyOptions.Realm` with `ThemeOf(definition)` and `Motifs` with `Floor.MotifsOf(definition)` when the caller names none. Group members take `pool.ThemeOf(selected)` and the selected member's motifs, and fall back to the group's options without a pool.
- `FloorProfile.CreateRoomOptions` and `RoomLayoutStrategy.CreateRoomOptions` drop their `realm` argument. Previews (the room harness, `RoomAssembler.Assemble`) keep naming their own theme.
- `RoomPool.ForFloor` narrows `Exits` to those supporting the floor's descent theme. If none do, it throws `InvalidOperationException` naming the realm and the theme, the same generation failure as other broken authoring. It never quietly falls back to the old look.
- `Realm.ValidateRooms` checks `entry.Room.SupportsRealm(entry.Theme or Theme)`. A typo on an untagged room passes, because untagged rooms suit every theme.
- `RoomType.Validate`: every theme a room type names keeps at least one wall and one floor style without motifs, so no floor runs out of styles. `DungeonTileFactory.Validate`: `Walls` names no motif, and every `MotifWalls` entry names one. `Realm.Validate`: every motif its corridor factory names (walls and steps) is one the realm schedules.
- The floor's corridor family is `Corridors.WallsFor(CurrentRealmFloor.Motifs)` everywhere the generator reads `Corridors.Walls`: corridor walls, the boundary wall pass and `CorridorBlueprint.Walls`.

### Floor preparation

```text
MapGenerator.PrepareFloor
├─ CurrentRealm = RealmAt(depth)
├─ CurrentRealmFloor = RealmFloor.Create(realm, depth, runSeed, reserved, above, below)
│    ├─ above = RealmAt(realm.FirstDepth - 1), below = RealmAt(realm.LastDepth + 1)
│    └─ DescentTheme = below.Theme on the last depth, when it differs from realm.Theme
├─ corridor family = Corridors.WallsFor(CurrentRealmFloor.Motifs); steps that suit the motifs
└─ _realmRooms = Rooms.ForRealm(realm.Theme).ForFloor(CurrentRealmFloor, gauntlet)
     └─ Exits narrowed to the descent theme; none → InvalidOperationException
layout → RoomPool.CreateEntrance / CreateExit / CreateStandardRoom / CreateFrom(definition)
└─ options.Realm ??= ThemeOf(definition); options.Motifs ??= Floor.MotifsOf(definition)   // once per definition, before assembly
     └─ RoomAssembler.AssembleCluster
          └─ group member: candidates filtered by pool.ThemeOf(candidate); member options take pool.ThemeOf(selected)
               └─ RoomType.WallsIn / FloorsIn(options.Realm, options.Motifs), StepsIn(options.Realm)
```

`ForFloor` already takes a scheduled floor's ordinary rooms from the schedule rather than the theme-narrowed pool, so borrowed rooms reach the layouts without further changes.

### What stays floor-wide

- **Corridors** keep one family per floor, the realm's own or a motif's. Where a corridor wall meets a room built in another look, the corridor family's junction stands, so the two families meet at those points (see "Reading in their own look" above).
- **Atmosphere and ambient light** follow the floor's realm.
- **Encounters** are unchanged. A borrowed room with water opens it to returning water packs as any pool does.

## Content per border

A starting point to tune in the map harness. Borrowed rooms stay accents, not a share of the floor.

### Sewer → Mines (first)

The look runs from slimy stone through mossy and rooted stone to a worked mine, then to caves, and crystals come last:

| Floor | Motifs | Walls and corridors | Layout and rooms |
| --- | --- | --- | --- |
| Sewer 1–2 | — | slimy stone, as today | as today |
| Sewer 3 (half the runs), 4–5 | `moss` | rooms add `mossy_sewer_walls` (the sewer's stone with mossy accents among the slimy ones); corridors switch to a mossy corridor style | mushrooms, ferns and broadleaf in sewer rooms' corners and corridor dead ends |
| Sewer 5 | `moss`, `roots` | rooms add `overgrown_sewer_walls` | roots breaking through floors, the gatekeeper hall included; forward room: root passage in the jungle look (slice 3) |
| Sewer 5, descent room | the Mines' floor-1 motifs (`worked`) | jungle look in `mine_walls`, behind the gelatinous cube, matching the floor below | slice 1 |
| Mines 1 (shop floor) | `worked` | rooms and corridors in `mine_walls`: cave walls with heavy timber shoring and ore | more rooms: the packed plan (about 28 rooms) at weight 3 to the sparse plan's 1; leftover room: drain tunnel in the sewer look, mossy and rooted as on the floor above (slice 3) |
| Mines 2 | `worked` in about half the runs; `crystals` in half the runs | timbered walls when `worked` lands, otherwise plain cave; light crystal veins when `crystals` lands | today's plan weights |
| Mines 3 | `crystals` | `veined_cave_walls` in rooms and corridors; crystal veins in hallways | crystal cavern headline may land (as today) |
| Mines 4–5 | `crystals`; `crystal_depths` on one or both | more crystal accents; caverns add `crystal_cave_walls`; crystal clusters in corridor dead ends | sparse plan only (as today) |

Wall styles behind it:

- `cave_walls` loses its crystal accents and stays the plain cave look (crumbled, ore and some timbered accents), with no motif.
- `mine_walls` (new, `worked`): cave straights, timbered accents at a high chance, ore. The Mines' corridor factory lists it first in `MotifWalls`.
- `veined_cave_walls` (new, `crystals`): today's `cave_walls`, crystal accents included. A heavier corridor variant takes `crystal_depths`.
- `mossy_sewer_walls` and the mossy corridor style (new, `moss`): the sewer's straights with mossy accents beside the slimy ones. The mossy and overgrown wall meshes share the dressed-stone family's structural pieces with the sewer walls, so corridor joins stay seamless.
- `overgrown_sewer_walls` (new, `roots`): the overgrown accents over the sewer's straights.
- The jungle-tagged `mossy_walls` and `overgrown_walls` that Cathedral rooms list stay as they are. Styles and steps are shared, and a motif gates them in every theme that lists them, so the Sewer gets its own sewer-tagged styles and steps instead of retagging the jungle ones.

The corridor factory's crystal veins move from `hallway_decor` into a step of their own with the `crystals` motif. The growth reuses the Mines' plant props in new sewer-tagged steps gated by `moss` and `roots`. The sewer rooms that take it are drain tunnel, junction, cistern hall, outfall chamber, rat warren, sunken shrine, ruins and gatekeeper hall; the vault and storage rooms stay dry stone.

### Other borders

| Border | Forward room (old realm, floors 4–5) | Descent room (old realm, last floor) | Leftover room (new realm, floor 1) |
| --- | --- | --- | --- |
| Garrison → Prison | prison (exists, one look) | — | — |
| Prison → Sewer | drain tunnel in the sewer look: the jail's drains | sewer look, behind the Minotaur | guardroom in the garrison look: the jail's last guard post above the drains |
| Mines → Cathedral | temple hall in the Cathedral's look on floors 4–5: the temple's outer precinct the miners broke into | the Cathedral's look, behind the Mines' gatekeeper (none yet) | timbered mine in the jungle look, crystal-lit: the miners' gallery into the temple |

Borrowed rooms take a run chance below one (`RealmRoom.RunChance`, [floor progression](floor-progression-plan.md#rooms-by-chance)), so some runs meet them and others do not, and a realm may offer another realm's rooms away from its borders too. The descent room is derived and appears in every run. Each room is scheduled once per realm, so the Sewer's prison lock-up keeps its sewer look and the garrison-look guardroom joins it. The Mines already schedule a temple hall in their own look, so the temple hall in the Cathedral's look needs its own entry or a second room type. The Cathedral's own walls (`temple` styles, [floor progression](floor-progression-plan.md#open-decisions)) reach its borrowed and descent rooms through the motifs above. In `realm-content.md`, borrowed rows get their own legend symbol, each realm's last floor notes its descent look, and the Sewer and Mines list their surface motifs.

## Affected files

```text
Slice 1: build theme per room, descent rooms (implemented)
~ scenes/levels/generators/RealmFloor.cs              DescentTheme
~ scenes/levels/generators/MapGenerator.cs            PrepareFloor passes the next realm's theme on a realm's last depth; the wall pass passes borrowed rooms' families
~ scenes/levels/generators/assembly/RoomPool.cs       ThemeOf, ContrastOf; Offers, CreateFrom and ForFloor resolve per definition
~ scenes/levels/generators/assembly/RoomAssembler.cs  Contrast option; rooms record Theme and Walls
~ scenes/levels/generators/assembly/RoomAssembler.Cluster.cs   candidates and members resolve their own theme
~ scenes/levels/generators/BoundaryWallBuilder.cs     familyOf: another family's pieces where only its tiles need the wall
~ scenes/levels/Room.cs                               Theme, Walls
~ scenes/levels/generators/FloorProfile.cs            CreateRoomOptions drops its realm argument
~ scenes/levels/generators/layouts/*Layout.cs, RoomLayoutStrategy.cs   every CreateRoomOptions call stops naming the theme (Packed, Sparse, Hall, Hallway, Linear, Courtyard)
~ scenes/debug/maps/MapGenerationHarness.cs           a floor picker, so border floors preview (today: each realm's first depth)
~ scripts/saves/SaveGame.cs                           bump CurrentVersion (depths 10, 15 and 20 change)
~ tests/GeneratedFloorSweepTest.cs                    every realm's last floor: the descent room is built in the next realm's look, and the floor's contracts hold
~ docs/level-design.md                                build themes and descent rooms under Current generation

Slice 2: floor gradients (Sewer → Mines)
~ scenes/levels/generators/RealmMotif.cs              Suits, the shared motif rule
~ scenes/levels/generators/assembly/surfaces/WallStyle.cs, FloorStyle.cs   Motifs
~ scenes/levels/generators/assembly/steps/FurnishingStep.cs                SuitsMotifs uses RealmMotif.Suits
~ scenes/levels/generators/corridors/CorridorStep.cs  Motifs
~ scenes/levels/generators/assembly/RoomType.cs       WallsIn and FloorsIn filter by motifs; validation keeps a motif-free style per theme
~ scenes/levels/generators/assembly/RoomAssembler.cs  walls and floors filtered by options.Motifs
~ scenes/levels/dungeon/DungeonTileFactory.cs         MotifWalls, WallsFor, validation
~ scenes/levels/generators/RealmFloor.cs              MotifsOf; Create takes the neighbouring realms instead of the descent theme
~ scenes/levels/generators/assembly/RoomPool.cs       CreateFrom and group members fill motifs per definition
~ scenes/levels/generators/MapGenerator*.cs           PrepareFloor passes the neighbouring realms; the floor's corridor family and corridor steps follow its motifs
~ scenes/levels/generators/Realm.cs                   the corridor factory's motifs are scheduled
~ scenes/levels/rooms/styles/walls/                   cave_walls without crystals; mine_walls, veined_cave_walls (+ a corridor variant), mossy_sewer_walls, a mossy sewer corridor style, overgrown_sewer_walls
~ scenes/levels/realms/{sewer,mines}.tres             moss, roots, worked, crystals (floor 2 entry) and crystal_depths motifs; the Mines' plan weights on floor 1
~ scenes/levels/realms/{sewer,jungle}_corridors.tres  MotifWalls; crystal veins and growth as motif steps
~ scenes/levels/rooms/room_types/                     Mines rooms list mine_walls and veined_cave_walls; sewer rooms list the growth walls and plant steps
~ scripts/saves/SaveGame.cs                           bump CurrentVersion
~ tests/RoomAssemblyTest.cs, RealmScheduleTest.cs     a motif-gated style builds only on floors carrying its motif; corridors take the first matching motif walls; validation rejects a theme left without plain styles
~ docs/level-design.md, docs/realm-content.md, scenes/levels/generators/assembly/README.md

Slice 3: borrowed rooms
~ scenes/levels/generators/RealmRoom.cs               Theme
~ scenes/levels/generators/Realm.cs                   ValidateRooms against the entry's theme
~ scenes/levels/generators/RealmFloor.cs              ThemeOf reads the entry's theme
~ scenes/debug/rooms/RoomGenerationHarness.cs         lists a borrowed entry with its look and builds and styles it in that theme
~ scenes/levels/realms/{prison,sewer,mines,cathedral}.tres   the forward and leftover rooms above
~ scripts/saves/SaveGame.cs                           bump CurrentVersion
~ tests/RealmScheduleTest.cs                          a borrowed entry is offered on its window and builds in its theme; validation rejects a room its theme cannot build
~ docs/realm-content.md, docs/level-design.md
~ docs/specs/realm-content-pacing-plan.md             drop open decision 3
```

## Slices

1. **Build theme per room and descent rooms (implemented).** New wall-family joins and the theme plumbing through layouts and groups. Its only visible effect is the descent room on depths 10, 15 and 20.
2. **Floor gradients.** Motif-gated walls, floors, corridor walls and corridor steps, with the Sewer → Mines content above. When it lands, the Sewer grows over toward its last floor, the Mines open as a worked mine with more rooms, and crystals start on floor 2 or 3 and thicken below.
3. **Borrowed rooms.** The `RealmRoom.Theme` field, harness support and the forward and leftover rooms. When it lands, every changing border has its forward and leftover rooms.
4. **Seam rooms (optional, after playing 1–3).** One authored room type per changing border that shows both grounds through a split floor while built in one theme, so no code is needed. Example: a collapsed culvert in the Mines (cave walls, silted bricks giving way to cave floor). Collapsed rooms are where split floors are allowed. Each needs its borrowed ground tagged for the room's theme.

## Verification

- `dotnet build "Rogue Gauntlet.sln"` and `dotnet build "Rogue Gauntlet.csproj" -c ExportRelease`.
- Slice 1 must leave every other floor unchanged. Compare floor fingerprints of `main` and the branch for a few seeds at every depth outside 10, 15 and 20: they must match exactly. Slice 2 must leave the Garrison, Prison and Cathedral floors, and Sewer floors 1–2, unchanged.
- Top-down renders (`render_level_topdown.gd`, with depth) for several seeds: slice 1 at depths 10, 15 and 20, checking the descent room's joins against garrison, sewer and jungle corridors, doors included; slice 2 at depths 13–18, checking the mossy corridor joins, the timbered corridors on depth 16 and no crystal pieces before the motif lands; slice 3 at depths 9–11 and 14–16.
- Targeted suites: `GeneratedFloorSweepTest`, `RealmScheduleTest`, `RoomAssemblyTest`, `WallIntegrityTest`, `GenerationBaselineTest`. The full suite runs at the end of each slice.
- In game: jump to the floor before a border with the debug **Level** tool's **Change floor**, descend, climb back up, and save and load on both sides of the stairs.

## Open decisions

1. **Which side of the stairs changes.** Recommended: the descent room takes the new look, so the gatekeeper guards the way into the next realm and the stairs join two matching rooms. The alternative is an arrival room in the old look: a softer landing, but no preview. Doing both makes the look flip twice across one staircase.
2. **How far the worked mine reaches.** Recommended: `worked` on Mines floor 1, and on floor 2 in about half the runs, so the switch to caves moves between runs and sometimes overlaps the first crystals. Stopping it at floor 1 in every run makes floor 2 a fixed switch.
3. **A realm title on the loading card** ("Depth 11 · The Sewer") on each realm's first floor. It frames the change rather than smoothing it. `GameSession` covers the screen before the level loads and holds no realm list, so this needs `Realm.Title` and a way to reach the realms before loading, or a title shown by the level after arrival.
4. **Monster taper** (for the monster sessions, which own when monsters appear). The realm just left could return at more than a third of its weight on the new realm's first floor. Returning packs landed on 2026-11-29 and the balance model does not simulate them, so play them first.

Not planned: blending corridor families on one floor (the boundary pass would need two structural sets) and blending atmosphere or ambient across floors.
