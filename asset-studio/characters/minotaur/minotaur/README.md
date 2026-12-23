# Minotaur

The Prison's gatekeeper in iron shackles, on KayKit's large rig, about 3.9 m to the horn tips. Edit it by the [character workflow](../../../character-workflow.md).

- The face is hand-built (`"face": "minotaur"`): [`minotaur.py`](../../../prefabs/creatures/minotaur.py) holds the muzzle and brass ring, and the [fitting pass](../../../blender/reconstruction/minotaur.py) trims the old snout behind them and seats the eyes under the brows.
- Tripo fused head, mane and upper chest, so that part is split between chest and head bones at the neck.
- An inner chest volume and two shoulder volumes (`supports`) close the gap under the strap; `contacts` checks them in all clips.
- The hoof color is a height `band`, so shadows on the thighs cannot pick it.
- `drop_islands` leaves out the broken chain links, which would swing stiffly without bones of their own.
- `ChargeWindup` and `Charge` offset the unarmed idle and the run, pitched forward so the horns lead.
