# Boss rooms

Status: proposed. Today five of the six gatekeepers stand in the same `gatekeeper_hall`, an empty hall in the realm's walls; only the Vampire Overlord has a room of his own ([realm content](../realm-content.md)).

Goal: every gatekeeper gets a room that fits who it is and how it fights. The room gives the hero one clear way to turn the boss's strongest attack against it, and one thing to be careful about. Boss stats and attacks stay as they are.

## What each boss asks of its room

| Boss | How it fights | The room helps the hero by | The room threatens by |
| --- | --- | --- | --- |
| The Forsaken Warden | Slow, guards, breaks guard; two minions; from 65% health drops rocks on a hero in sight within 16 m | four thick pillars: out of sight, no more rocks fall | the minions come round the pillars from both sides |
| The Minotaur | Charges up to 11.6 m in a line; from half health faster and more often | six stone posts: anything solid it runs into head-on stuns it for 1.4 to 1.8 s | long open lanes: standing between posts is standing in its path |
| The Gelatinous Cube | Slow and wide; its trail slows, its goo flies over cover; splits twice | a ring with two crossings: always another way round, and shots cross the water | slime fills the ring, so the free path shrinks as the fight goes on |
| The Stone Golem | Reaches 4 to 5.5 m, shock wave all around; twice the tempo from half health | five cut blocks: one in between stops both its blows and the shock wave | no safe corner: the blocks stand in the open, away from the walls |
| The Vampire Overlord | Drains along an 11 m beam; calls bats; winged, he swoops and steps through mist | two rows of columns: they cut the beam and stop the swoop | the carpet is the open lane, and the mist puts him behind the next column |
| The Horned Demon | Long burning cleave, imps, six meteors in a row that leave fire for 6 s | four obelisks: out of sight ends the meteors | a ring around the molten shaft: burning ground closes one way round |

## The rooms

**The Warden's court** (Garrison 5). The last hall of the keep and the gate to the prison below: an iron-bound judge's seat with giant keys on a stepped dais before a portcullis, pillars hung with chains and shackles, open cells along the walls, ceiling cages. His minions start in the cells.

**The bull ring** (Prison 10). Pale sand scored by hoofs, stands with orc banners and a war drum, posts with horn tips stuck in them, and at the far end a labyrinth gate crowned with two horns taller than the walls.

**The great cistern** (Sewer 15). A basin crossed by two broad bridges, a colossal drain column where they meet, slime pouring from the outfalls, and half-digested things in lumps of jelly along the walls.

**The golem quarry** (Mines 20). The hollow in the cliff the golem stepped out of, edged with glowing crystal, between unfinished stone giants, scaffolds and hoists.

**The Overlord's throne room** (Cathedral 23). The room he has, rebuilt: a wide dais, a throne with folded stone wings under three crimson windows, blood channels, open coffins, an organ. He waits on the throne.

**The Anchor Sanctum** (Sanctum 25). A round island in a lava lake. The Anchor's chain rises out of the molten shaft in its middle, links three times the hero's height, out of sight above. Lava falls, chains to the walls, sunken spires, and two horns arching over the way out.

## Rules

- The boss stands at its own place (seat, cradle, throne) facing the entrance, and the way out lies behind it.
- Cover stands free with at least two tiles between pieces and to every wall. The widest boss needs 2.6 m to pass, so nothing can trap it or the hero.
- Cover is solid and never breaks. Decoration stays on the walls or beyond the fighting floor.
- Basins and lava stop the hero and the boss without hurting either.
- No levers, faces or real lights beyond a few; the chain, chandeliers and cages fade when they hide the hero.
- The fight's layout is fixed. Size, dressing and the cover's exact spots vary from run to run.

## Technical changes

- **A boss room per realm.** `Realm` names its gatekeeper's room, and the boss slot of the `boss_exit` group takes it. Prison and Garrison share a look, so the realm decides, not the look. `overlord_exit` and `gatekeeper_hall` go once all six rooms exist.
- **The boss's place.** The seat, cradle or gate prop carries the existing `GatekeeperSpawnMarker`. The Warden's escort needs marked places in the cells as well.
- **Pools.** `PoolStep` gains a crossed basin (cistern) and an island ring (Sanctum), built from the existing pool tiles; the round edge is a new kerb.
- **Space.** The boss plans' maps grow where a 7×9 room does not fit; the Sanctum's room needs about 9×9.

## Checks

- Each room assembles for 150 seeds, and every boss floor generates with its descent sealed behind the boss.
- In the harness: the Minotaur stuns itself on a post, the pillars and obelisks stop the rocks and meteors, the columns cut the beam, and every boss can reach the hero from anywhere in its room.
- Frame rate on the phone, above all in the Sanctum. The boss fights are then played, since a room changes how hard its boss is.

## Order of work

Each step is playable and bumps the save version.

1. The boss room per realm, the boss's place, the Warden's court and the bull ring.
2. The great cistern and the golem quarry.
3. The Overlord's throne room and the Anchor Sanctum.
