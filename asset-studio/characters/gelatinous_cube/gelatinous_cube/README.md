# Gelatinous Cube

The Sewer's gatekeeper has no skeleton and is not reconstructed. The [concept](reference.png) guides two procedural objects in [`items/creatures.py`](../../../items/creatures.py), built and exported by the [item workflow](../../../README.md#standalone-item-workflow):

- [`gelatinous_cube_shell`](../../../objects/creatures/gelatinous_cube_shell/item.json): a beveled block, 2.2 m wide and 2.3 m tall, in a foot of ooze about 3.4 m across. The game draws it with its own [jelly shader](../../../../scenes/enemies/gelatinous_cube/jelly.gdshader), so its palette slot is only a placeholder.
- [`gelatinous_cube_contents`](../../../objects/creatures/gelatinous_cube_contents/item.json): a skull, bones, a sword, coins and bubbles, all clear of the walls.

The scene shows both at 1.3 times and animates them by transform.
