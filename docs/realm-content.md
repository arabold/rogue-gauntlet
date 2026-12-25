# Realm content

Each realm stages its rooms, floor plans and set dressing across its floors instead of offering all of them on every floor: content is introduced, peaks and retires, and walking down a realm reads as a progression. Every floor has one **headline**, a special room, the realm's shop or its gatekeeper, and runs rotate which special room lands where. Themed floors (an undead floor, a crystal floor) bring their rooms and props together. Realms that share a look still read differently: the Garrison is a keep sinking into its tombs, the Prison an orc warband's jail, the Cathedral an elegant, clerical house that a vampire has made its seat and the Sanctum the lava depths around the World-Anchor.

[Level design](level-design.md#current-generation) describes the mechanism: room and plan windows, headlines, motifs and the run-seeded draws. Room placements (`RoomDefinition.Placements` in `scenes/levels/rooms/room_types/`), the realm resources (`scenes/levels/realms/*.tres`, for motifs and plans) and encounter resources (`scenes/levels/encounters/`) are the source of truth for the tables below; the map harness's **World report** lists them per floor, and the [room generation harness](../scenes/debug/README.md#room-generation) previews any room with a realm's motifs. Shops are in [shops](shops.md); proposed monster casts are in the [realm monster roster](specs/realm-monster-roster-plan.md).

## Realm by realm

The legend for the tables below:

| Symbol | Meaning |
| --- | --- |
| ● | On every floor of the window |
| ◆ | Only on floors carrying the realm's motif |
| *plan* | Comes with a floor plan: a plan's center room, or a side room only its plan places |
| — | Absent |

Flavour rooms appear only in some runs (a placement's run chance below 1, shown in the world report), so a ● room is on offer on every floor of its window in the runs that include it.

Monster rows restate the current encounter windows (what each floor adds), so the rooms can be read against them. They name what each realm introduces; a stray or a small formation fades over the next floors as its larger one arrives ([fade curves](level-design.md#current-generation)), and from the next realm on, a realm's packs keep returning at a third of their weight, as far down as the creature would go, together at most a quarter of a floor's draws (the Prison's floors also meet rats, skeletons and spiders of both sizes, and so on down). A pack that lives in a lair appears only where its room is built: undead in graveyards and crypts, spiderling swarms and giant spiders in ruins. Others gather where their legend puts them: rats in warrens and stores, ghosts among graves, crypts and cells, nymphs at the water, kobolds and leprechauns in the mine workings, trolls and bats in caverns, Medusa, the Vigil Eye and the cultists in chapels and shrines. The [encounter pacing probe](../scenes/debug/README.md#debug-harnesses) prints the share of floors each pack appears on. Headline candidates list their windows; each run places one per open floor.

### Garrison, depths 1–5: from the keep down into its tombs

| | 1 | 2 | 3 | 4 | 5 |
| --- | --- | --- | --- | --- | --- |
| *Monsters* | lone rats, rat packs, skeleton pairs and warriors | + rat hordes, patrols, crossbow sentries, lone spiderlings, bone nests | + spiderling broods, zombies and ghouls in graveyards and crypts | + warbands, spiderling swarms in ruins | + giant spiders in ruins, alone or with a brood, the Warden |
| *Headline* | room | room | room | room | the Warden |
| *Plans* | cluster, hallway | cluster, hallway | cluster, hallway | cluster, hallway | boss |
| *Motifs* | | | `undead` on 1–2 of 3–4, and always on 5; `decay` on 1–2 of 3–5 | | |
| passage | ● | ● | ● | ● | ● |
| storage | ● | ● | ● | ● | — |
| barracks, kitchen | ● | ● | ● | — | — |
| mess hall, root cellar | ● | ● | — | — | — |
| fenced walkway, partitioned storage | ● | ● | ● | — | — |
| guardroom | — | ● | ● | ● | ● |
| crypt | — | — | ◆ | ◆ | ● |
| ruins | — | — | ● | ● | ● |
| prison | — | — | — | ● | ● |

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

The Garrison is the graveyard's only realm. Its upper floors are the living garrison, where lone rats and rat packs give way to hordes, mostly in the stores. The tombs open from floor 3, where the undead rise: the graveyard needs `undead`, so it headlines one of those floors with the crypts and bone piles around it, and its ghouls keep to it and the crypts while packs of three to five zombies dig themselves out together beside the graves a hero passes. The skeleton warbands march from floor 4, their mage with two minions. Spiders grow with the depth: a lone spiderling on floor 2, broods that favor the ruins on 3–4, and swarms and the giant spider living in them on 4–5, so a run without ruins (one in five) meets those two only in later realms' ruins. The prison rooms on floors 4–5 foreshadow the next realm.

### Prison, depths 6–10: the orc warband's jail

| | 1 | 2 | 3 | 4 | 5 |
| --- | --- | --- | --- | --- | --- |
| *Monsters* | bat swarms, lone orc grunts, spearman sentries | + guard posts, ghost pairs, bat roosts | + warbands, vanguards, grunt pairs and trios, bat flocks, a rare leprechaun | | + the Minotaur |
| *Headline* | shop | room | room | room | the Minotaur |
| *Plans* | hallway | hallway, cluster | hallway, cluster | hallway, cluster | boss |
| *Motifs* | | `warband` on 2–3 of 2–5 | | | |
| prison block, guardroom, storage | ● | ● | ● | ● | ● |
| cells | ● | ● | ● | ● | — |
| partitioned storage | ● | ● | ● | ● | — |
| kitchen | ● | ● | — | — | — |
| fenced walkway | — | ● | ● | ● | — |
| barracks, mess hall | — | — | ◆ | ◆ | ◆ |
| ruins | — | — | ● | ● | ● |
| crypt | — | — | — | ● | ● |

Headline candidates:

| Room | Window |
| --- | --- |
| warden's office | 2–3 |
| interrogation | 2–4 |
| execution yard | 3–4 |
| fighting pit (◆ `warband`) | 3–4 |
| treasury | 4 |

The Prison shares the garrison's walls but none of its great halls, libraries, chapels or graveyards. Half the runs find a crypt on its lower floors, where the Garrison's returning undead live. The interrogation room becomes a headline, and the warband floors bring back barracks and the mess hall, with weapon racks and war maps. The labyrinth, once a run, lies on one of floors 2–4, above the Minotaur it holds.

### Sewer, depths 11–15: from the prison's drains into the deep cisterns

| | 1 | 2 | 3 | 4 | 5 |
| --- | --- | --- | --- | --- | --- |
| *Monsters* | sewer rat packs, lone blobs, snakes, nymphs, tentacles in pools | + sewer rat hordes, blob pairs, blob sentries, slime vats | + blob trios, snake pairs | | + the gelatinous cube |
| *Headline* | shop | room | room | room | the gelatinous cube |
| *Plans* | large cluster, cluster | large cluster, cluster | large cluster, cluster | large cluster | boss |
| *Motifs* | | | `flooded` on 1–2 of 3–5; `moss` on 4–5, and on 3 in half the runs; `roots` on 5, and on 4 in half the runs | | |
| drain tunnel, junction | ● | ● | ● | ● | ● |
| sewer vault | ● | ● | ● | ● | — |
| prison lock-up | ● | — | — | — | — |
| storage, partitioned storage | ● | ● | — | — | — |
| rat warren | — | ● | ● | ● | ● |
| ruins | — | — | ● | ● | ● |

Headline candidates:

| Room | Window |
| --- | --- |
| smugglers' den | 2–3 |
| cistern hall | 2–4 |
| outfall chamber | 3–5 |
| rat king's nest | 3–5 |
| sunken shrine | 4–5 |

### Mines, depths 16–20: a working mine giving way to crystal caves and ruins

| | 1 | 2 | 3 | 4 | 5 |
| --- | --- | --- | --- | --- | --- |
| *Monsters* | bat swarms, snakes, nymphs, leprechauns, soldier ant pairs, kobold pairs | + lone trolls, kobold bands, bat flocks, bat roosts | + kobold foremen, trolls with bats | + troll pairs | + the Stone Golem |
| *Headline* | shop | room | room | room | the Stone Golem |
| *Plans* | large cluster, mines, underground lake | mines, large cluster, underground lake | mines, large cluster, underground lake | mines, underground lake | boss |
| *Motifs* | `worked` on 1, and on 2 in half the runs | `crystals` on 3–5, and on 2 in half the runs | | `crystal_depths` on 1–2 of 4–5 | |
| timbered mine | ● | ● | ● | ● | ● |
| ore chamber | ● | ● | ● | ● | — |
| foreman's hut | ● | ● | ● | — | — |
| root passage | ● | ● | ● | ● | ● |
| cavern | — | ● | ● | ● | ● |
| ruins, ruined shrine | — | — | — | ● | ● |

Headline candidates:

| Room | Window |
| --- | --- |
| mine shaft | 2–3 |
| smelter | 2–3 |
| crystal cavern | 3–5 |
| temple hall | 4–5 |

The crystal cavern is a deep-mine sight from floor 3 on. `crystals` also switches the caverns' and ore chambers' crystal steps on, so floors 1–2 show ore and timber and floors 3–5 glow whether or not the crystal cavern headlines.

### Cathedral, depths 21–23: the vampire's seat

The Cathedral is the oldest temple of the run ([realm arc](realms-and-monster-design.md#the-realm-arc)). Its first floor is still the clergy's: candlelit chapels, carpets and gilt, around a cloister or in a cluster of rooms. Floors 2–3 are the vampire's: blood-red hangings, coffins and banquets, crypts among the chapels, and the Vampire Overlord guarding the descent. Floor 2 is its only open floor, so every headline candidate lands there. The Cathedral has no graveyards; those belong to the Garrison.

| | 1 | 2 | 3 |
| --- | --- | --- | --- |
| *Monsters* | Medusa, Vigil Eyes, wraiths, with the stronger packs of earlier realms returning to fill the rest; [proposed cast](specs/realm-monster-roster-plan.md#where-they-appear) | + wraith pairs, Evil Sorceresses, Gargoyles | + the Vampire Overlord |
| *Headline* | shop | room | the Vampire Overlord |
| *Plans* | cloister, cluster | cloister, cathedral | boss |
| *Motifs* | | `vampire` on 2–3 | |
| storage | ● | ● | — |
| monk cell, scriptorium, mess hall, kitchen | ● | ● | ● |
| courtyard (cloister) | *plan* | *plan* | — |
| chapel | ● | ● | ● |
| side chapel | — | ● | ● |
| nave (cathedral) | — | *plan* | — |
| crypt | — | ◆ | ◆ |

Decorative Gargoyle statues can appear alongside knights and mages and always stay stone. From Cathedral floor 2 through the Sanctum, the monster budget also draws live Gargoyles, which all start disguised as those statues. A lone one stands beside an entrance and pairs flank it, including on gatekeeper floors. Four can face each other across an aisle on depths 22 and 24, where the full floor budget covers them. Both realms use the same depth-22 Standard stats. When one sees the hero within 5.5 metres or takes a hit, its whole group wakes and gives chase. Where no room holds a formation, as on the lava islands, it lines a path between the rooms.

The cloister lines its walkway mostly with monk cells, the cathedral with side chapels; on other plans those rooms are drawn like any other.

Headline candidates:

| Room | Window |
| --- | --- |
| library | 2 |
| baptistry | 2 |
| bell tower | 2 |
| reliquary | 2 |
| bishop's throne room | 2 |
| banquet hall (◆ `vampire`) | 2 |
| the vampire's crypt (◆ `vampire`) | 2 |

### Sanctum, depths 24–25: the lava around the Anchor

Below the temple, where the Anchor has melted the bedrock, lie the lava depths around the World-Anchor ([realm arc](realms-and-monster-design.md#the-realm-arc)). The Sanctum keeps the garrison look, corridors and atmosphere. Its first floor opens with the quartermaster, on lava islands (rooms perched on ruined flagstone islands linked by stone bridges) in two runs of three, else in a ruined nave. On the second, the Anchor Sanctum, the Horned Demon guards a gatekeeper hall standing on the lava. With a shop and a gatekeeper on its only two floors, it has no headline candidates.

| | 1 | 2 |
| --- | --- | --- |
| *Monsters* | Gargoyles, imp flocks, a lone succubus, with the stronger packs of earlier realms returning to fill the rest | + the Horned Demon |
| *Headline* | shop | the Horned Demon |
| *Plans* | lava islands, cathedral | lava islands (gatekeeper hall) |
| chapel, side chapel, crypt | ● | ● |
| nave (cathedral) | *plan* | — |

### Motif-driven set dressing

Furnishing steps, wall and floor styles and corridor steps with `Motifs` let one room type, and the corridors, change with the floor:

| Motif | Realm | What it switches on |
| --- | --- | --- |
| `undead` | Garrison | bone piles, open sarcophagi, grave pedestals and skull candles in crypts, guardrooms, passages and ruins |
| `decay` | Garrison | rubble, webs and broken furniture instead of whole pieces in guardrooms, passages and storerooms |
| `warband` | Prison | weapon racks, war maps and training dummies in guardrooms and barracks |
| `flooded` | Sewer | pools in junctions and vaults |
| `moss` | Sewer | mossy walls in drain tunnels, junctions, cisterns, outfalls, warrens, shrines, ruins and the gatekeeper hall; mossy corridors; mushrooms, ferns and broadleaf by the walls and in corridor dead ends |
| `roots` | Sewer | overgrown walls and corridors; roots through the floors of the same rooms and in corridor dead ends |
| `worked` | Mines | timbered mine walls in the mining rooms, entrances, exits and gauntlets, and in the corridors |
| `crystals` | Mines | crystal clusters and veins in caverns and ore chambers; veined cave walls in rooms and corridors; crystal veins along hallways |
| `crystal_depths` | Mines | heavy crystal walls in caverns and corridors; crystal clusters in corridor dead ends |
| `vampire` | Cathedral | red hangings and carpets, coffins, goblets and candelabras in chapels, side chapels and crypts |

The plain `cave_walls` carry no crystals, so the first crystal walls show where the motif lands, and the Mines' first floor reads as a worked mine with more rooms (the large cluster plan leads there three to one).
