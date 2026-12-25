# Boss rooms

Status: the six rooms and the ranged answers are built; the [doors](#doors) are a task of their own, and a frame-rate check on the phone and playtests are open. [Realm content](../realm-content.md#gatekeepers-rooms) lists the rooms.

Goal: every gatekeeper gets a room that fits who it is and how it fights. The room gives the hero one clear way to turn the boss's strongest attack against it, and one thing to be careful about. Three bosses also gained an attack for heroes who keep their distance ([ranged weapons](#ranged-weapons)); boss stats stay as they were.

## What each boss asks of its room

| Boss | How it fights | The room helps the hero by | The room threatens by |
| --- | --- | --- | --- |
| The Forsaken Warden | Slow, guards, breaks guard; two minions; from 65% health drops rocks on a hero in sight within 16 m | four thick pillars: out of sight, no more rocks fall | the minions come round the pillars from both sides |
| The Minotaur | Charges up to 11.6 m in a line; from half health faster and more often | six stone posts: anything solid it runs into head-on stuns it for 1.4 to 1.8 s | long open lanes: standing between posts is standing in its path |
| The Gelatinous Cube | Slow and wide; its trail slows, its goo flies over cover; splits twice | a ring with two crossings: always another way round, and shots cross the water | slime fills the ring, so the free path shrinks as the fight goes on |
| The Stone Golem | Reaches 4 to 5.5 m, shock wave all around; twice the tempo from half health | five cut blocks: one in between stops both its blows and the shock wave | no safe corner: the blocks stand in the open, away from the walls |
| The Vampire Overlord | Drains along an 11 m beam; calls bats; winged, he swoops and steps through mist | two rows of columns: they cut the beam and stop the swoop | the carpet is the open lane, and the mist puts him behind the next column |
| The Horned Demon | Long burning cleave, imps, six meteors in a row that leave fire for 6 s | four obelisks: out of sight ends the meteors | a ring around the molten shaft: burning ground closes one way round |

## Ranged weapons

A crossbow reaches 22 m, a wand or staff 16 m, and the hero runs at 6 m/s where most bosses walk at 3.5 m/s. An arena without an answer to that is a shooting range.

| Boss | What reaches a hero who keeps away |
| --- | --- |
| The Forsaken Warden | **Jailer's Chain** (new, 6–13 m): a thrown chain that drags the hero 6 m toward his sword; rocks from 65% health; two minions |
| The Minotaur | his charge, from 14 m, 16 m from half health |
| The Gelatinous Cube | goo lobbed over cover, 13 m |
| The Stone Golem | **Hurl Boulder** (new, 6–18 m): a rock lobbed over cover onto a marked landing ring |
| The Vampire Overlord | life drain, 11 m; bats; mist step |
| The Horned Demon | **Hellfire Wave** (new, 6–17 m): three burning bolts in a fan off the greatsword; imps; meteors from half health |

1. **No shooting from outside.** The entrance shuts behind the hero ([doors](#doors)). Until then a hero can still shoot from the hallway.
2. **No spot out of reach.** Every boss sees across its whole room (40 m) and strikes a hero who stands still at the entrance, in the near corners and beside its seat within about nine seconds.
3. **Cover works both ways.** It breaks long lines of sight, so the hero has to come round it to shoot.

## Doors

*Not built yet.*

- **The entrance shuts** once the hero is well inside, never on top of them, and opens again when the boss dies, the hero dies or the hero leaves the room some other way (a teleport scroll). Monsters chasing the hero stay outside. No key or lockpick opens it.
- **The way out** is a second, larger door on the far side, shut from the start and visibly sealed. It swings open by itself as the boss dies. It replaces the invisible lock on the stairs and the label over them.
- **Seals are not saved.** Both doors follow from whether the boss is dead, so a reload in mid-fight can never lock the hero out or in.
- **Two-storey doors.** The way out is a double door about 8 m tall in the realm's masonry, on the same 4 m opening, with its frame rising above the wall. Its frame and leaves must come down with the wall cutaway when they hide the hero; today the cutaway takes walls to be 4 m tall and leaves door leaves whole.
- **Side of the room.** The way out goes on a wall that faces the camera where the room's turn allows it, so the door is seen from inside.

## Rules

- The entrance and the way out lie on opposite sides. The boss stands at its own place (seat, cradle, throne) facing the entrance, beside or before the way out, so its throne never blocks the door.
- Cover stands free, far enough from everything else for the widest boss (2.6 m) to pass, so nothing can trap it or the hero.
- Cover is solid and never breaks. Decoration stays on the walls or beyond the fighting floor.
- Basins and lava stop the hero and the boss without hurting either.
- No levers, faces or real lights beyond a few; the chain, chandeliers and cages fade when they hide the hero.
- The fight's layout is fixed; dressing, the side of the way out and the cover's exact spots vary from run to run.

## How it is built

[Level design](../level-design.md#floor-plans) describes the parts: a realm's `GatekeeperRoom`, the `Arena` doorway placement (way in at the near end, way out through a side wall, far end always away from the camera), `SpotsStep` for cover at named spots, fixed `PoolStep` areas, and the `GatekeeperSpawnMarker` in each landmark's scene.

## Still open

- The doors.
- Frame rate on the phone, above all in the Sanctum.
- Playtests: each room changes how hard its boss is, and so do the three new attacks.
