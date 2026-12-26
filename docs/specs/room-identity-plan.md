# Room and realm identity

Status: all five steps are built; the frame rate on the phone is still to be checked. [Realm content](../realm-content.md) describes today's rooms and [level design](../level-design.md#current-generation) how floors draw them.

Goal: every realm looks distinct, neighbouring realms hand over to each other, and runs differ. Some rooms are common (a prison full of cells), some appear once in a run, and some only in a few runs.

## What a player met before step 1

Measured on 16 generated runs (all 25 floors each). Decoration counts are estimates from rooms assembled on their own. "Runs" out of 16 are a small sample, so read them as rough shares.

| Realm | Rooms a floor | What dominates | Problem |
| --- | --- | --- | --- |
| Garrison | 14 | four kinds of storeroom, 30% of rooms | Reads as a warehouse more than a keep |
| Prison | 14 | cells and cell blocks 40%, storerooms 26% | 16 of its 26 room types and 114 of its 143 decoration pieces also stand in the Garrison |
| Sewer | 21 | drain tunnel, junction and vault, 64% | Only 5 room types on a floor, up to 12 copies of one |
| Mines | 9 | timbered mine, ore chamber and cavern, 65% | Only 5 room types on a floor, up to 15 copies of one |
| Cathedral | 12 | monk cells and side chapels, 34% | The most varied realm, but its bell tower, library and reliquary each show in at most 3 of 16 runs |
| Sanctum | 6 | side chapels, 21% | 14 of its 16 room types come from the Cathedral; only the lava fountain room was its own |

Further findings:

- **The Sanctum spoils the Cathedral.** The Cathedral's special rooms (library, baptistry, bell tower, reliquary) are ordinary rooms one floor deeper. (The nave plan also brought blood and banquet halls there, although the vampire is dead by then; floors now offer only the rooms placed on them.)
- **One border had no hand-over.** The Mines and the Cathedral shared only the merchant's shop.
- **Ruins stand in four realms** and look much the same in each.
- **Some pieces are everywhere.** Bone piles can stand in 28 of 68 room types, statues in 21.
- **Handles and unused pieces.** Pipes, sluice gates and winches promised something to turn, and the mausoleum and graveyard fences stood nowhere. Step 1 settled both.

## Four kinds of rooms

| Kind | How often | Examples |
| --- | --- | --- |
| **Signature** | Every floor of its realm, several copies | cells, drain tunnels, timbered mine, side chapels |
| **Flavour** | Some runs, one or two a floor | kitchen, foreman's hut, scriptorium |
| **Landmark** | One a floor, never twice in a run (today's headline rooms) | great hall, fighting pit, rat king's nest, bell tower |
| **Rare** | Two in a whole run, drawn from a list of eight | see [rare rooms](#rare-rooms) |

Rules:

1. A room type belongs to one realm. Exceptions are the shop, gatekeeper halls, trap gauntlets, stairs, and rooms that mark a border.
2. A landmark's centrepiece stands in that room only.
3. Each realm has its own filler. Barrels and crates stay in the Garrison, Prison and smugglers' rooms; the Sewer has pipes, slime and grates; the Mines ore, carts and tools; the Cathedral candles, books and urns; the Sanctum chains, cages and scorched stone.
4. Light changes with depth: torches, then lanterns, then candles, then lava.

## Realm by realm

### Garrison: a lived-in keep above its tombs

*Built in step 1.*

- **Merge** the two partitioned storerooms into one. Storerooms end after floor 3.
- **Add** an *armoury* (racks, armour stands, the plinth knights) and, on undead floors, an *ossuary* (walls of bones) beside the crypts.
- **Improve** the graveyard with the unused mausoleum, fences and gate.
- **Keep** the library, chapel and treasury as its landmarks. The library and treasury become Garrison-only.
- Cells appear on floor 5 only, as the lead-in to the Prison.

### Prison: rows of cells, run by orcs

*Built in step 1.*

- **Keep** cells as the mass of the realm, about 45% of its rooms, in more variants: solitary with an oubliette, a cage cell, a flooded cell on floors 4–5.
- **Remove** the kitchen, partitioned stores, fenced walkway, treasury, crypt and ruins.
- **Replace** them with a *collapsed cell block* (takes over the ruins' spiders), a *contraband room* (confiscated goods instead of plain stores) and *orc quarters* (hammocks, fire, trophies, replacing the Garrison's barracks and mess hall).
- **Keep** the four torture chambers, execution yard, fighting pit, war camp and warden's office as landmarks.

### Sewer: water, slime and old waterworks

*Built in step 2.*

- **Limit** drain tunnels, junctions and vaults to 5, 4 and 3 a floor.
- **Add** four common rooms: *pump room* (pipes and gears), *settling basin* (walkways around a pool), *slime pit*, and *root-choked chamber* on floors 4–5.
- **Replace** plain storerooms with a *smugglers' cache*. Ruins become a *sunken colonnade*, the older city the realm is built from.

### Mines: a working mine, then crystal, then a lost temple

*Built in step 2.*

- **Limit** timbered mines, ore chambers and caverns to 3 a floor, except on floors made of a single kind.
- **Add** three common rooms: *kobold camp*, *fungus grotto* and *rail junction*.
- **Remove** the generic ruins. The ruined shrine and temple hall already tell that story and can house the same monsters.

### Cathedral: the clergy above, the vampire below

*Built in step 1; its landmarks left the Sanctum in step 3.*

- **Floor 21** belongs to the clergy: monk cells, scriptorium, refectory, chapels. **Floors 22–23** belong to the vampire: blood, coffins, banquets, crystal chandeliers. Monk cells and the refectory end with floor 21.
- **Remove** the kitchen and the library (the scriptorium is its book room).
- **Keep** baptistry, bell tower, reliquary and bishop's throne room as its landmarks, found nowhere else.

### Sanctum: where the Anchor melts the world

*Built in step 3.*

It needs the most new work: only two floors, but the end of the run.

- **Add** four rooms: *chain hall* (links of the Anchor's chain, taller than the walls, through floor and ceiling), *summoning circle*, *hanging cages* over lava, and *melted chapel*, a Cathedral chapel sinking into lava.
- **Keep** the gargoyle fountain (one room type that runs with blood in the Cathedral and lava here), the lava courtyard, the nave and a few side chapels.
- **Remove** the Cathedral's landmarks, its crypts and the vampire's rooms.

## Hand-over between realms

*Built in step 4.* The stairs rooms are the hand-over: they keep their own realm's walls and floor, the staircase is the lower realm's at both ends, and two or three pieces come from across the border ([realm content](../realm-content.md#between-realms)). Separate hand-over rooms scattered over the border floors were tried and dropped, since a room in the next realm's look means little away from the way there.

## Rare rooms

*Built in step 5.* Two a run, in different realms, beside that floor's landmark rather than instead of it, so each shows in about one run in four. Every room has a centrepiece found nowhere else.

| Room | Realm | Idea |
| --- | --- | --- |
| Royal tomb | Garrison | a crowned king on his tomb, among banners and crossed swords |
| Walled rose garden | Prison | a rose tree, arch and trellises blooming where nothing should |
| Hidden distillery | Sewer | a great copper still among the pipes, its brew aglow |
| Drowned forum | Sewer | a broken colossus and fallen columns between pools of clear water |
| Giant geode | Mines | a split geode twice the hero's height, violet inside |
| Lost caravan | Mines | a covered wagon, its goods and its beast's bones, long abandoned |
| Hall of hours | Cathedral | an hourglass on a clock face, among tower clocks and spilled blood-red sand |
| Trophy hall | Cathedral | the Overlord's collection: one roped-off prize from every realm above |

They are decoration first. Whether they also hold better loot is a later balance decision.

## Technical changes

Placements, run chances and `MaxPerFloor` already cover signature, flavour and landmark rooms. Rare rooms added a role and a draw of their own ([level design](../level-design.md#current-generation)).

Three constraints:

- `MaxPerFloor` is a soft limit: once every room on offer has reached it, the generator evens the rest out over them, except rooms limited to one, which never repeat while another room fits. That only works when every ordinary room of the realm has a limit; one without any takes the whole overflow (up to 14 rat warrens on a floor). The realm's `MinimumRoomTypes` guarantees enough kinds to spread over.
- Monsters that live in ruins or crypts need a room with that tag. Every removed ruin or crypt needs a tagged replacement in the same step, which the world audit checks.
- Secret doors come only with rooms that set `SecretDoorChance`: storage, treasury, ore chamber, monk cell, side chapel, armoury, contraband room, sewer vault and smugglers' cache. A step that removes one of them from a realm needs another there; the world audit lists floors without any.

## Order of work

Each step can be played on its own and bumps the save version.

1. **Clean up with existing pieces** (built). Merge, remove and limit rooms in the Garrison, Prison and Cathedral; add the armoury, ossuary, collapsed cell block, contraband room and orc quarters; use the unused pieces; remove the hand wheels and the crank. Closes the gap between Garrison and Prison.
2. **Sewer and Mines** (built). Nine new common rooms, then the limits.
3. **Sanctum** (built; its frame rate on the phone is still to be checked). Its four rooms, then the Cathedral's landmarks left it.
4. **Hand-over** (built) in the stairs rooms at each border, with stairs in each realm's masonry.
5. **Rare rooms** (built). Eight rooms and the draw.

New art goes through concept images first, in KayKit proportions, without handles or faces on scenery and with few real lights.

## How we know it worked

The same measurement after every step, on at least 16 runs, kept as a debug probe:

| Measure | Before | Target |
| --- | --- | --- |
| Largest share of one room type | 32% (Prison cells) | 25%, Prison cells up to 45% |
| Room types on a large Sewer / Mines floor (now 10 / 9) | 5 / 5 | 8 / 6 |
| Most copies of one type on a floor (now 5 in the Sewer and Mines) | 15 | 5, cells 8 |
| Prison room types shared with the Garrison | 16 of 26 | at most 7 |
| Sanctum room types shared with the Cathedral (now 4) | 14 of 16 | at most 5 |
| A landmark's chance to show in a run | 6–94% | 20–60% |
| A rare room's chance to show in a run | none existed | about 25% |

Also checked at each step: no room fails to assemble, the world audit and full tests pass, photos of every changed room, and a frame-rate check on the phone before the steps land.
