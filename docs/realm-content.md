# Realm content

Each realm stages its rooms, floor plans and set dressing across its floors instead of offering all of them on every floor: content is introduced, peaks and retires, and walking down a realm reads as a progression. Every floor has one **headline**, a special room, the realm's shop or its gatekeeper, and runs rotate which special room lands where. Two floors of a run also hold a [rare room](#rare-rooms), which most runs never see. Themed floors (an undead floor, a crystal floor) bring their rooms and props together. Realms that share a look still read differently: the Garrison is a keep sinking into its tombs, the Prison an orc warband's jail, the Cathedral an elegant, clerical house that a vampire has made its seat and the Sanctum the lava depths around the World-Anchor.

[Level design](level-design.md#current-generation) describes the mechanism: room and plan windows, headlines, motifs and the run-seeded draws. Room placements (`RoomDefinition.Placements` in `scenes/levels/rooms/room_types/`), the realm resources (`scenes/levels/realms/*.tres`, for motifs and plans) and encounter resources (`scenes/levels/encounters/`) are the source of truth for the tables below; the map harness's **World report** lists them per floor, and the [room generation harness](../scenes/debug/README.md#room-generation) previews any room with a realm's motifs. Shops are in [shops](shops.md); proposed monster casts are in the [realm monster roster](specs/realm-monster-roster-plan.md).

## Realm by realm

The legend for the tables below:

| Symbol | Meaning |
| --- | --- |
| ● | On every floor of the window |
| ◆ | Only on floors carrying the realm's motif |
| *plan* | Comes with a floor plan: a plan's center room, or a side room only its plan places |
| *den* | One of the two or three nest rooms a run draws, one a realm at most (`RoomRole.Den`) |
| — | Absent |

Flavour rooms appear only in some runs (a placement's run chance below 1, shown in the world report), so a ● room is on offer on every floor of its window in the runs that include it. A realm's `MinimumRoomTypes` (7 in the Sewer, 6 in the Mines) brings back the ones a run came closest to having when its chances leave a floor fewer kinds.

Monster rows restate the current encounter windows (what each floor adds), so the rooms can be read against them. They name what each realm introduces; a stray or a small formation fades over the next floors as its larger one arrives ([fade curves](level-design.md#current-generation)), and from the next realm on, a realm's packs keep returning at a third of their weight, as far down as the creature would go, together at most a quarter of a floor's draws (the Prison's floors also meet rats, skeletons and spiders of both sizes, and so on down). A pack that lives in a lair appears only where its room is built: undead in graveyards and crypts, spiderling swarms and giant spiders in ruins. Others gather where their legend puts them: rats in warrens and stores, ghosts among graves, crypts and cells, nymphs at the water, kobolds and leprechauns in the mine workings, trolls and bats in caverns, Medusa, the Vigil Eye and the cultists in chapels and shrines. The [encounter pacing probe](../scenes/debug/README.md#debug-harnesses) prints the share of floors each pack appears on. Headline candidates list their windows; each run places one per open floor.

### Garrison, depths 1–5: from the keep down into its tombs

| | 1 | 2 | 3 | 4 | 5 |
| --- | --- | --- | --- | --- | --- |
| *Monsters* | lone rats, rat packs, skeleton pairs and warriors | + rat hordes, patrols, crossbow sentries, lone spiderlings, bone nests | + spiderling broods, egg clutches, zombies and ghouls in graveyards and crypts | + warbands, spiderling swarms in ruins | + giant spiders in ruins, alone or with a brood, the Warden |
| *Headline* | room | room | room | room | the Warden |
| *Plans* | cluster, hallway | cluster, hallway | cluster, hallway | cluster, hallway | boss |
| *Motifs* | | | `undead` on 1–2 of 3–4, and always on 5; `decay` on 1–2 of 3–5 | | |
| passage | ● | ● | ● | ● | ● |
| storage, kitchen, mess hall | ● | ● | ● | — | — |
| barracks | ● | ● | ● | ● | ● |
| root cellar | ● | ● | — | — | — |
| partitioned storage | ● | ● | ● | — | — |
| fenced walkway | ● | ● | ● | ● | ● |
| guardroom, armoury | — | ● | ● | ● | ● |
| crypt, ossuary | — | — | ◆ | ◆ | ● |
| ruins | — | — | ● | ● | ● |
| prison | — | — | — | — | ● |

Headline candidates:

| Room | Window |
| --- | --- |
| great hall | 1–2 |
| training yard | 1–2 |
| library | 2–3 |
| alchemist | 2–3 |
| chapel | 2–4 |
| graveyard (◆ `undead`, weighted high) | 3–4 |
| treasury | 4 |

The Garrison is the graveyard's only realm. Its upper floors are the living garrison, where lone rats and rat packs give way to hordes, mostly in the stores. The tombs open from floor 3, where the undead rise: the graveyard needs `undead`, so it headlines one of those floors with the crypts and bone piles around it, and its ghouls keep to it and the crypts while packs of three to five zombies dig themselves out together beside the graves a hero passes. The skeleton warbands march from floor 4, their mage with two minions. Spiders grow with the depth: a lone spiderling on floor 2, broods that favor the ruins on 3–4, and swarms and the giant spider living in them on 4–5, so a run without ruins (one in five) meets those two only in later realms' ruins. Storerooms end with floor 3, so the lower floors belong to the guards and the dead: armouries with suits of armor on parade, and ossuaries walled with stacked skulls and bones. In the graveyard an iron fence can close off a family plot, and a mausoleum can tower over the graves. The prison block on floor 5 foreshadows the next realm. Its headline rooms are staged around oversized pieces: the great hall's high seat, kegs and chandelier, the guardroom's ballista behind sandbags, the treasury's scales and gold racks, and the alchemist's glowing still under a stuffed crocodile.

### Prison, depths 6–10: the orc warband's jail

| | 1 | 2 | 3 | 4 | 5 |
| --- | --- | --- | --- | --- | --- |
| *Monsters* | bat swarms, bat roosts, lone orc grunts, spearman sentries | + guard posts, ghost pairs | + warbands, vanguards, grunt pairs and trios, bat flocks, a rare leprechaun | | + the Minotaur |
| *Headline* | shop | room | room | room | the Minotaur |
| *Plans* | hallway | hallway, cluster | hallway, cluster | hallway, cluster | boss |
| *Motifs* | | `warband` on 2–3 of 2–5 | | | |
| prison block, guardroom, contraband room, cage cell | ● | ● | ● | ● | ● |
| cells | ● | ● | ● | ● | — |
| solitary cell, collapsed cell block | — | ● | ● | ● | ● |
| orc quarters | — | — | ◆ | ◆ | ◆ |
| flooded cell | — | — | — | ● | ● |
| spider den (nest room) | — | — | *den* | *den* | — |

Headline candidates:

| Room | Window |
| --- | --- |
| warden's office | 2–3 |
| interrogation, rack chamber, branding forge, pendulum chamber (each at half weight) | 2–4 |
| execution yard | 3–4 |
| fighting pit, war camp (◆ `warband`) | 3–4 |

In the war camp the orcs sit around a fire before their chief's throne, a stolen chair on a heap of loot; it can also preside over the fighting pit. The Prison shares the garrison's walls, but of its rooms only the guardroom and the prison block. Cells make up almost half of it, in several kinds: plain ones, solitary cells around a grated pit, cells with a hanging cage and, on the lower floors, cells whose floor has caved in and flooded. Collapsed cell blocks house its spiders, and the contraband room holds what was taken from the prisoners, often behind a secret door. Torture has four chambers, each staged around one oversized machine, so a run rarely sees the same one twice: the interrogation room's iron maidens, the rack chamber's stretching rack and treadwheel, the branding forge's fire pit and furnace, and the pendulum over its stone table. No scenery carries a lever, crank or hand wheel, since a handle promises the player something to pull. The execution yard, fighting pit and warden's office each have their own centerpiece (gallows, ring, desk under a chandelier), and cages hang from the cell block's ceiling. They are headlines, and the orcs camp on the warband floors in quarters of their own, with hammocks and bedrolls around a fire. The labyrinth, once a run, lies on one of floors 2–4, above the Minotaur it holds.

### Sewer, depths 11–15: from the prison's drains into the deep cisterns

| | 1 | 2 | 3 | 4 | 5 |
| --- | --- | --- | --- | --- | --- |
| *Monsters* | sewer rat packs, lone blobs, snakes, nymphs, tentacles in pools, bone nests, slime vats | + sewer rat hordes, blob pairs, blob sentries | + blob trios, snake pairs | | + the gelatinous cube |
| *Headline* | shop | room | room | room | the gelatinous cube |
| *Plans* | large cluster, cluster | large cluster, cluster | large cluster, cluster | large cluster | boss |
| *Motifs* | | | `flooded` on 1–2 of 3–5; `moss` on 4–5, and on 3 in half the runs; `roots` on 5, and on 4 in half the runs | | |
| drain tunnel, junction | ● | ● | ● | ● | ● |
| sewer vault | ● | ● | ● | ● | — |
| pump room, settling basin, smugglers' cache | ● | ● | ● | ● | ● |
| prison lock-up | ● | — | — | — | — |
| slime pit, rat warren | — | ● | ● | ● | ● |
| sunken colonnade | — | — | ● | ● | ● |
| root-choked chamber | — | — | — | ● | ● |
| rat den, slime den (nest rooms) | — | — | *den* | *den* | — |

Headline candidates:

| Room | Window |
| --- | --- |
| smugglers' den | 2–3 |
| cistern hall | 2–4 |
| outfall chamber | 3–5 |
| rat king's nest | 3–5 |
| sunken shrine | 4–5 |

The headline rooms tell who lives in the drains: smugglers with a cargo barge, a dock crane and a market stall; a rat king whose stolen throne stands on a heap of loot; and the shrine of a drowned fish god whose eyes still glow. The common rooms tell what the place was: pumps, settling basins and slime pits of the waterworks, smugglers' caches (the realm's secret rooms), the columns of the older city it is built from, and, near the Mines, roots breaking in from above. On the last floor miners have broken through the brickwork: a timber-framed breach with rails, pit props and an ore cart.

### Mines, depths 16–20: a working mine giving way to crystal caves and ruins

| | 1 | 2 | 3 | 4 | 5 |
| --- | --- | --- | --- | --- | --- |
| *Monsters* | bat swarms, snakes, nymphs, leprechauns, soldier ant pairs, kobold pairs, bat roosts | + lone trolls, kobold bands, bat flocks | + kobold foremen, trolls with bats | + troll pairs | + the Stone Golem |
| *Headline* | shop | room | room | room | the Stone Golem |
| *Plans* | large cluster, mines, underground lake | mines, large cluster, underground lake | mines, large cluster, underground lake | mines, underground lake | boss |
| *Motifs* | `worked` on 1, and on 2 in half the runs | `crystals` on 3–5, and on 2 in half the runs | | `crystal_depths` on 1–2 of 4–5 | |
| timbered mine | ● | ● | ● | ● | ● |
| ore chamber | ● | ● | ● | ● | — |
| kobold camp, fungus grotto | ● | ● | ● | ● | ● |
| rail junction | ● | ● | ● | ● | — |
| foreman's hut | ● | ● | ● | — | — |
| root passage | ● | ● | ● | ● | ● |
| cavern | — | ● | ● | ● | ● |
| ruined shrine | — | — | — | ● | ● |
| bat den (nest room) | — | — | *den* | *den* | — |

Headline candidates:

| Room | Window |
| --- | --- |
| mine shaft | 2–3 |
| smelter | 2–3 |
| crystal cavern | 3–5 |
| temple hall | 4–5 |

The crystal cavern is a deep-mine sight from floor 3 on. `crystals` also switches the caverns' and ore chambers' crystal steps on, so floors 1–2 show ore and timber and floors 3–5 glow whether or not the crystal cavern headlines.

### Cathedral, depths 21–23: the vampire's seat

The Cathedral is the oldest temple of the run ([realm arc](realms-and-monster-design.md#the-realm-arc)). Its first floor is still the clergy's: candlelit chapels, carpets and gilt, around a cloister or in a cluster of rooms. Floors 2–3 are the vampire's: blood-red hangings, coffins and banquets, crypts among the chapels, and blood running from gargoyle fountains through channels in the floor. The last floor is the Overlord's own seat: a hall with side arms, lined with the vampire's rooms, ends in the throne room where the Vampire Overlord guards the descent. Its rooms and corridors stand in black gothic walls of their own look (`gothic_walls`, `gothic_plain_walls`, `gothic_corridor_walls`): blind arcades under iron cresting, buttresses, ruby windows and candle niches. Black slabs lie underfoot (`gothic_floor`, cracked in crypts, stores and passages as `gothic_worn_floor`), pale tracery with crimson foils is inlaid in the naves and chapels (`tracery_floor`), and plain crimson rugs run down the aisles. Floor 2 is its only open floor, so every headline candidate lands there. The Cathedral has no graveyards; those belong to the Garrison.

| | 1 | 2 | 3 |
| --- | --- | --- | --- |
| *Monsters* | Medusa, Vigil Eyes, wraiths, with the stronger packs of earlier realms returning to fill the rest; [proposed cast](specs/realm-monster-roster-plan.md#where-they-appear) | + wraith pairs, the Evil Sorceress's court, Gargoyles | + the Vampire Overlord |
| *Headline* | shop | room | the Vampire Overlord |
| *Plans* | cloister, cluster | cloister, cathedral | vampire halls |
| *Motifs* | | `vampire` on 2–3 | + `molten` |
| monk cell, scriptorium, mess hall, storage | ● | — | — |
| courtyard (cloister) | *plan* | *plan* | — |
| chapel, side chapel | ● | ● | ● |
| nave (cathedral) | — | *plan* | — |
| crypt | — | ◆ | ◆ |
| blood hall, gargoyle fountain, banquet hall, the vampire's crypt (◆ `vampire`) | — | ◆ | ◆ |
| the Overlord's throne room | — | — | *plan* |

Chandeliers light most of the big rooms: black gothic coronas with a crown of candles, or gilded ones hung with rubies, and the Overlord's throne room always has a gilded row either side of its carpet, leaving the fight between them in view. Earlier realms hang plain timber wheels, and their halls, offices and orc rooms also antlers.

Decorative Gargoyle statues can appear alongside knights and mages and always stay stone. From Cathedral floor 2 through the Sanctum, the monster budget also draws live Gargoyles, which all start disguised as those statues. A lone one stands beside an entrance and pairs flank it, including on gatekeeper floors. Four can face each other across an aisle on depths 22 and 24, where the full floor budget covers them. Both realms use the same depth-22 Standard stats. When one sees the hero within 5.5 metres or takes a hit, its whole group sheds its stone and gives chase. Where no room holds a formation, as on the lava islands, it lines a path between the rooms.

On floor 1 the cloister lines its walkway mostly with monk cells. On floor 2 it and the cathedral are lined with side chapels and the vampire's rooms; on other plans those rooms are drawn like any other.

Headline candidates:

| Room | Window |
| --- | --- |
| baptistry | 2 |
| bell tower | 2 |
| reliquary | 2 |
| bishop's throne room | 2 |

### Sanctum, depths 24–25: the lava around the Anchor

Below the temple, where the Anchor has melted the bedrock, lie the lava depths around the World-Anchor ([realm arc](realms-and-monster-design.md#the-realm-arc)). The Sanctum wears the Cathedral's look and corridors, black gothic walls and floors, above the glow of the lava. Its first floor opens with the quartermaster, on lava islands (rooms perched on ruined flagstone islands linked by stone bridges) in two runs of three, else in a ruined nave. On the second, the Anchor Sanctum, the Horned Demon guards a gatekeeper hall standing on the lava. With a shop and a gatekeeper on its only two floors, it has no headline candidates. Its own rooms show what the Anchor does: a chain hall where the Anchor's chain rises from the molten rock and out of sight above, a summoning circle ringed by rune stones, cages hanging over a lava pit, and a chapel melting into the floor. The gargoyle fountain and the courtyard return with lava, and the nave and a few side chapels are all that is left of the Cathedral; its landmarks, crypts and the vampire's rooms stay above.

| | 1 | 2 |
| --- | --- | --- |
| *Monsters* | Gargoyles, imp flocks, a lone succubus, with the stronger packs of earlier realms returning to fill the rest | + the Horned Demon |
| *Headline* | shop | the Horned Demon |
| *Plans* | lava islands, cathedral | lava islands (the Anchor Sanctum) |
| *Motifs* | `molten` | `molten` |
| chain hall, summoning circle, hanging cages, melted chapel, side chapel | ● | ● |
| nave (cathedral) | *plan* | — |
| gargoyle fountain, of lava (◆ `molten`) | ◆ | ◆ |
| courtyard with a lava pool (◆ `molten`) | ◆ | ◆ |

### Rare rooms

A run draws two of these, in two different realms, each beside the headline of an ordinary floor (no shop, gatekeeper or one-off plan). They are scenery: a sight to come across, with no better loot than other rooms.

| Room | Realm | Window | What stands there |
| --- | --- | --- | --- |
| royal tomb | Garrison | 2–5 | a stone king in a gold crown on his tomb, his knights' sarcophagi, royal banners, crossed swords |
| walled rose garden | Prison | 1–5 | a rose tree in a stone ring, a rose arch, trellises, planters and benches |
| hidden distillery | Sewer | 2–5 | a great copper still, column stills, racked glass jars and casks, in the brew's light |
| drowned forum | Sewer | 3–5 | a broken marble colossus, its fallen hand, columns and pediments between clear pools |
| giant geode | Mines | 3–5 | a split geode full of violet crystal, smaller ones and crates of gems |
| lost caravan | Mines | 1–5 | a covered wagon, spilled handcarts, carpets and luggage, a sun sail and the beast's bones |
| hall of hours | Cathedral | 1–3 | a great hourglass on a clock face in the floor, tower clocks, a giant gear |
| trophy hall | Cathedral | 2–3 | the Overlord's prizes on plinths behind ropes: a helm, a lock, a cut of the Gelatinous Cube, a crystal and a rose, one from each realm above |

### Gatekeepers' rooms

Each realm ends in a room built around how its gatekeeper fights: solid cover blunts its strongest attack, and the way out lies in a side wall beside its landmark.

| Room | Realm | Landmark | The fight |
| --- | --- | --- | --- |
| the Warden's court | Garrison | his seat with a ring of giant keys, cells, ceiling cages | four chained pillars block the Warden's chain |
| the bull ring | Prison | a walled-up labyrinth gate with colossal horns, spectators' stands | six stone posts on the sand; a charge into one stuns the Minotaur |
| the great cistern | Sewer | an iron main welling with slime, half-digested leftovers | a ring and a cross of walkways between four basins, always another way round |
| the golem quarry | Mines | the hollow it stepped out of, unfinished stone giants, a hoist | five cut blocks stop its blows and shock wave, not its boulders |
| the Overlord's throne room | Cathedral | his winged throne under a rose window, coffins, an organ | eight columns cut his life drain and stop his swoop |
| the Anchor Sanctum | Sanctum | the World-Anchor's chain over the molten shaft, the Demon's horned gate | four ward stones stop bolts and meteors; burning ground closes a way round |

Nothing else of the floor's draw enters these rooms: a gatekeeper has only its own company, and a chest may be a mimic. Behind the shut door the Forsaken Warden rises from his seat and shakes off the dust, the Minotaur tears himself out of the chains of his gate, the Vampire Overlord gathers out of red mist, the Gelatinous Cube and its blobs pull themselves together from puddles, the Stone Golem bursts out of a stretch of raw rock in the room's wall, which leaves the hollow, and the Horned Demon steps out of a wall of flames between the horns of his gate. Their company arrives with them; those that lurk are there from the start ([entrances](specs/boss-rooms-plan.md#entrances)).

| Gatekeeper | Company | Lurking |
| --- | --- | --- |
| The Forsaken Warden | three Skeleton Minions | |
| The Minotaur | two Orc Warriors | |
| The Gelatinous Cube | two Acid Blobs | two Sewer Tentacles in the basins |
| The Stone Golem | two Kobolds | |
| Vampire Overlord | three Giant Bats | a pair of gargoyle statues |
| Horned Demon | two Imps | a pair of gargoyle statues |

### Between realms

The stairs rooms at a border keep their own realm's walls and floor. The flight is the lower realm's at both ends, and two or three pieces come from across it:

| Border | Stairs | On the way down | At the arrival below |
| --- | --- | --- | --- |
| Garrison → Prison | plain stone | ball and chain, shackles, stocks or a spiked barrel | weapon rack or armor stand, blue tapestry or shield |
| Prison → Sewer | mossy blocks, iron pipe rail | broken pipe, leaning grate, green goo | ball and chain, shackles |
| Sewer → Mines | rough rock and timber | shoring, pit props or an ore pile, a pickaxe | broken pipe, fallen brick, leaning grate |
| Mines → Cathedral | black gothic stone | leaning pinnacle, pilgrims' packs or staffs, candles | crystal cluster, pit props, a pickaxe |
| Cathedral → Sanctum | black gothic stone, lava light from below | broken link or chain coil, a wall chain | leaning pinnacle, candles |

### Motif-driven set dressing

Furnishing steps, wall and floor styles and corridor steps with `Motifs` let one room type, and the corridors, change with the floor:

| Motif | Realm | What it switches on |
| --- | --- | --- |
| `undead` | Garrison | ossuaries, and bone piles, open sarcophagi, grave pedestals and skull candles in crypts, guardrooms, passages and ruins |
| `decay` | Garrison | rubble, webs and broken furniture instead of whole pieces in guardrooms, passages and storerooms |
| `infested` | Prison, spider den floors | webs in corners, along walls and over floors, bones, and funnel lairs in the ordinary rooms, hanging cocoons in any room, stairs and cells included; torn webs strung across the corridors |
| `roost` | Mines, bat den floors | guano heaps, skulls and bones in rooms and corridor dead ends |
| `ooze` | Sewer, slime den floors | goo curtains, drifts, spatter and slime eggs in rooms and corridors |
| `vermin` | Sewer, rat den floors | rat holes, litters, bone drifts and gnawed bones in rooms and corridors |
| `warband` | Prison | orc quarters, and weapon racks, war maps and training dummies in guardrooms |
| `flooded` | Sewer | pools in junctions and vaults |
| `moss` | Sewer | mossy waterworks walls in drain tunnels, junctions, cisterns, outfalls, warrens, shrines, colonnades and the great cistern; mossy corridors; mushrooms, ferns and broadleaf by the walls and in corridor dead ends |
| `roots` | Sewer | overgrown waterworks walls and corridors; roots through the floors of the same rooms and in corridor dead ends |
| `worked` | Mines | timbered mine walls in the mining rooms, entrances, exits and gauntlets, and in the corridors |
| `crystals` | Mines | crystal clusters and veins in caverns and ore chambers; veined cave walls in rooms and corridors; crystal veins along hallways |
| `crystal_depths` | Mines | heavy crystal walls in caverns and corridors; crystal clusters in corridor dead ends |
| `vampire` | Cathedral | red hangings and carpets, coffins, goblets and candelabras in chapels, side chapels and crypts; gargoyle fountains of blood and their floor channels in the nave, chapels, crypts, banquet and blood halls and both throne rooms; a pool of blood in the courtyard and a moat of it before the throne |
| `molten` | Cathedral, Sanctum | lava breaking through the corners of chapels, crypts, halls and the gatekeeper's room; in the Sanctum also gargoyle fountains and channels of lava, and a lava pool in the courtyard |

`infested`, `roost`, `ooze` and `vermin` come from a den, not from the realm (`RoomDefinition.FloorMotif`): only the floor that holds the den carries its motif, so heavy webbing, goo or bones always mean a den is near. Plain stray webs promise nothing and turn up in old rooms of every realm from floor 1 to the Sanctum (`steps/stray_webs.tres`), more often in the Prison's cells.

The plain `cave_walls` carry no crystals, so the first crystal walls show where the motif lands, and the Mines' first floor reads as a worked mine with more rooms (the large cluster plan leads there three to one).
