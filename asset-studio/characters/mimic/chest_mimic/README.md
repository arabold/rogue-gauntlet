# Chest mimic

An ordinary chest prop stands in until the mimic wakes, so this model only has to read as that chest coming alive. Edit it by the [character workflow](../../../character-workflow.md).

- The rig is authored: root, body, a lid hinged on the back top edge, four tongue bones and two eyes. Every clip is keyed in `reconstruction.json`.
- Tripo fused wood, lining and straps across the lid and box, so their weights `split` at the hinge height.
- It exports at 1.9 times its source: as wide as the KayKit chest (1.7 m), 1.5 m tall closed and 1.9 m open.

| Clip | Motion |
| --- | --- |
| `Idle` | Breathing lid, wagging tongue |
| `Hop` | Its movement |
| `Bite` | Gapes, then slams the lid on the tongue |
| `Lash` | Curls the tongue back and whips it out |
| `Hit` | Recoils with the lid jolting |
| `Wake` | Starts as a closed chest, rattles, bursts open |
| `Death`, `Dead` | Convulses and tips onto its side; holds that pose |
