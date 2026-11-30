# Realm transitions

Status: slice 1 implemented: descent rooms in the next realm's look ([level design](../level-design.md#current-generation) describes them). Slices 2 and 3 remain. Before slice 1, three of the four realm borders changed the whole look at once, on the stairs. This plan spreads each change over the floors around the border, using rooms built in a neighbouring realm's look. [Level design](../level-design.md#current-generation) describes themes, realm schedules and floor preparation; [realm content](../realm-content.md) lists each realm's floors. This plan resolves open decision 3 (bridging rooms) of the [realm content pacing plan](realm-content-pacing-plan.md#open-decisions).

## Today

A floor builds every room, wall, floor, furnishing and corridor in its realm's theme, so the look changes completely between the last floor of one realm and the first floor of the next:

| Border | Theme | What already bridges it |
| --- | --- | --- |
| Garrison → Prison (5 → 6) | garrison → garrison | One look; prison rooms on the Garrison's floors 4–5 |
| Prison → Sewer (10 → 11) | garrison → sewer | The prison lock-up on the Sewer's first floor (in the sewer look); some wall styles are shared |
| Sewer → Mines (15 → 16) | sewer → jungle | Nothing |
| Mines → Cathedral (20 → 21) | jungle → garrison | Loosely, the ruined shrine and temple hall on the Mines' floors 4–5 (in the jungle look) |

Monsters already carry over: from the next realm on, earlier packs come back at a third of their weight.

## Goal

When the look changes, the change takes three floors, with the stairs as the hand-off point:

1. **Forward rooms.** The last floors of the old realm show a room or two in the new look.
2. **The gate.** On the old realm's last floor, the descent room, behind the gatekeeper where there is one, is built in the new look. The rooms at the top and bottom of the stairs match, so going back up arrives in a matching room too.
3. **Leftover rooms.** The new realm's first floor arrives in its own look and keeps a room or two in the old look.

The corridors, atmosphere and ambient light stay the floor's own, so each borrowed room reads as one place surrounded by the realm around it.

## Design

### A room's build theme

Room assembly already takes its theme per room (`RoomAssemblyOptions.Realm`, which selects `RoomType.WallsIn`, `FloorsIn` and `StepsIn`), but every layout passes the floor's theme. The change: the floor's room pool decides each definition's **build theme**, and layouts stop naming it.

- **Descent rooms (derived, no authoring).** On a realm's last depth, the definitions in the pool's `Exits` (whether `CreateExit` places them or a group's exit member, such as `boss_exit`'s) build in the theme of the realm below. Where the themes match (Garrison → Prison, and the Cathedral carrying on below depth 25), nothing changes. The rule follows the order of `MapGenerator.Realms`, so reordering realms needs no data edits.
- **Borrowed rooms (authored).** A realm schedule entry may name another theme (`RealmRoom.Theme`). The scheduled room is then built in that look over the entry's window, as an ordinary room or a headline candidate. Validation checks the room against the entry's theme instead of the realm's.
- **Reading in their own look (both kinds, landed with slice 1).** Many styles suit several themes: the exit room's stone walls and flagstones suit both the garrison and the sewer. So a room built in another look prefers the wall and floor styles its floor's theme does not use (`RoomAssemblyOptions.Contrast`), and falls back to all of them when every style is shared. The floor's wall pass used to rebuild every room corner, and the half walls beside it, from the corridor family, which swamped a small room in another family. It now keeps the room's own family (`Room.Walls`) wherever only that room's tiles need the wall (`BoundaryWallBuilder.Build`'s `familyOf`). Where corridor walls meet the room, the corridor family still stands. Rooms in the floor's own look are untouched.

Theme resolution draws no randomness and uses no new stream. Floors without descent or borrowed rooms build the same floors as before, and every layout attempt of a floor agrees on the themes.

### Types and signatures

```csharp
public partial class RealmRoom : RealmContent
{
	/// <summary>The theme the room is built in on this realm's floors; empty builds it in the realm's own.</summary>
	[Export] public string Theme { get; set; } = "";
}

public sealed class RealmFloor
{
	/// <summary>The theme this floor's descent room is built in: the next realm's on a realm's last depth when it
	/// differs from this realm's, otherwise null.</summary>
	public string DescentTheme { get; }
	/// <summary>The theme <paramref name="definition"/> is built in when this floor's schedule draws it: its entry's
	/// <see cref="RealmRoom.Theme"/>, or the realm's.</summary>
	public string ThemeOf(RoomDefinition definition);
	public static RealmFloor Create(Realm realm, uint depth, ulong runSeed, Func<int, bool> reserved, string descentTheme = null);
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

`RealmFloor.ThemeOf` lands with slice 2; until then a scheduled room builds in the realm's theme.

Contracts:

- `RoomPool.Offers` and the group candidate filter (`RoomAssembler.CandidateDefinitions`) check each definition against its own build theme.
- `RoomPool.CreateFrom` fills `RoomAssemblyOptions.Realm` with `ThemeOf(definition)` when the caller names none. Group members take `pool.ThemeOf(selected)` and fall back to the group's options without a pool.
- `FloorProfile.CreateRoomOptions` and `RoomLayoutStrategy.CreateRoomOptions` drop their `realm` argument. Previews (the room harness, `RoomAssembler.Assemble`) keep naming their own theme.
- `RoomPool.ForFloor` narrows `Exits` to those supporting the floor's descent theme. If none do, it throws `InvalidOperationException` naming the realm and the theme, the same generation failure as other broken authoring. It never quietly falls back to the old look.
- `Realm.ValidateRooms` checks `entry.Room.SupportsRealm(entry.Theme or Theme)`. A typo on an untagged room passes, because untagged rooms suit every theme.

### Floor preparation

```text
MapGenerator.PrepareFloor
├─ CurrentRealm = RealmAt(depth)
├─ descent = depth == realm.LastDepth ? RealmAt(depth + 1).Theme : null   // null when it equals realm.Theme
├─ CurrentRealmFloor = RealmFloor.Create(realm, depth, runSeed, reserved, descent)
└─ _realmRooms = Rooms.ForRealm(realm.Theme).ForFloor(CurrentRealmFloor, gauntlet)
     └─ Exits narrowed to the descent theme; none → InvalidOperationException
layout → RoomPool.CreateEntrance / CreateExit / CreateStandardRoom / CreateFrom(definition)
└─ options.Realm ??= ThemeOf(definition)              // once per definition, before assembly
     └─ RoomAssembler.AssembleCluster
          └─ group member: candidates filtered by pool.ThemeOf(candidate); member options take pool.ThemeOf(selected)
               └─ RoomType.WallsIn / FloorsIn / StepsIn(options.Realm)
```

`ForFloor` already takes a scheduled floor's ordinary rooms from the schedule rather than the theme-narrowed pool, so borrowed rooms reach the layouts without further changes.

### What stays floor-wide

- **Corridors** keep the realm's `DungeonTileFactory`. Where a corridor wall meets a room built in another look, the corridor family's junction stands, so the two families meet at those points (see "Reading in their own look" above).
- **Atmosphere and ambient light** follow the floor's realm. A borrowed cave room under the garrison's ambient (the Cathedral's first floor) may look murky, because the Mines raise their ambient to 1.3. If it does, choose a leftover room with fixtures, or none.
- **Encounters** are unchanged. A borrowed room with water opens it to returning water packs as any pool does.

## Content per border

A starting point to tune in the map harness. The weights stay low enough that a borrowed room is an accent, not a share of the floor.

| Border | Forward room (old realm, floors 4–5) | Descent room (old realm, last floor) | Leftover room (new realm, floor 1) |
| --- | --- | --- | --- |
| Garrison → Prison | prison (exists, one look) | — | — |
| Prison → Sewer | drain tunnel in the sewer look: the jail's drains | sewer look, behind the Minotaur | guardroom in the garrison look: the jail's last guard post above the drains |
| Sewer → Mines | cavern in the jungle look: the deep cisterns break into caves | jungle look, behind the gelatinous cube | drain tunnel in the sewer look: the sewer's outfall |
| Mines → Cathedral | monk cell in the garrison look: a cloister cellar the miners broke into | garrison look (no gatekeeper yet) | timbered mine in the jungle look: the miners' tunnel |

Each room is scheduled once per realm, so the Sewer's prison lock-up keeps its sewer look and the garrison-look guardroom joins it. In `realm-content.md`, borrowed rows get their own legend symbol, and each realm's last floor notes its descent look.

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

Slice 2: borrowed rooms
~ scenes/levels/generators/RealmRoom.cs               Theme
~ scenes/levels/generators/Realm.cs                   ValidateRooms against the entry's theme
~ scenes/levels/generators/RealmFloor.cs              ThemeOf reads the entry's theme
~ scenes/debug/rooms/RoomGenerationHarness.cs         lists a borrowed entry with its look and builds and styles it in that theme
~ scenes/levels/realms/{prison,sewer,mines,cathedral}.tres     the content table
~ scripts/saves/SaveGame.cs                           bump CurrentVersion
~ tests/RealmScheduleTest.cs                          a borrowed entry is offered on its window and builds in its theme; validation rejects a room its theme cannot build
~ docs/realm-content.md, docs/level-design.md
~ docs/specs/realm-content-pacing-plan.md             drop open decision 3
```

## Slices

1. **Build theme per room and descent rooms.** This slice carries the risk: new wall-family joins, and the theme plumbing through layouts and groups. Its only visible effect is the descent room on depths 10, 15 and 20, so it can be judged on three floors. When it lands, the stairs at each changing border open into the new look.
2. **Borrowed rooms.** The `RealmRoom.Theme` field, harness support and the content table. When it lands, each changing border has its forward and leftover rooms.
3. **Seam rooms (optional, after playing 1–2).** One authored room type per changing border that shows both grounds through a split floor while built in one theme, so no code is needed. Examples: a collapsed culvert in the Mines (cave walls, silted bricks giving way to cave floor) and a breached undercroft at the Mines–Cathedral border (crypt walls, checker floor giving way to earth). Collapsed rooms are where split floors are allowed. Each needs its borrowed ground tagged for the room's theme.

## Verification

- `dotnet build "Rogue Gauntlet.sln"` and `dotnet build "Rogue Gauntlet.csproj" -c ExportRelease`.
- Slice 1 must leave every other floor unchanged. Compare floor fingerprints of `main` and the branch for a few seeds at every depth outside 10, 15 and 20: they must match exactly.
- Top-down renders (`render_level_topdown.gd`, with depth) of depths 10, 15 and 20 for several seeds, checking the descent room's joins against garrison, sewer and jungle corridors, doors included. Slice 2 adds depths 9–11, 14–16 and 19–21.
- Targeted suites: `GeneratedFloorSweepTest`, `RealmScheduleTest`, `WallIntegrityTest`, `GenerationBaselineTest`. The full suite runs at the end of each slice.
- In game: jump to the floor before a border with the debug **Level** tool's **Change floor**, descend, climb back up, and save and load on both sides of the stairs.

## Open decisions

1. **Which side of the stairs changes.** Recommended: the descent room takes the new look, so the gatekeeper guards the way into the next realm and the stairs join two matching rooms. The alternative is an arrival room in the old look: a softer landing, but no preview. Doing both makes the look flip twice across one staircase.
2. **A realm title on the loading card** ("Depth 11 · The Sewer") on each realm's first floor. It frames the change rather than smoothing it. `GameSession` covers the screen before the level loads and holds no realm list, so this needs `Realm.Title` and a way to reach the realms before loading, or a title shown by the level after arrival.
3. **Monster taper.** The realm just left could return at more than a third of its weight on the new realm's first floor. Returning packs landed on 2026-11-29 and the balance model does not simulate them, so play them first.

Not planned: blending corridor families on one floor (the boundary pass would need two structural sets) and blending atmosphere or ambient across floors.
