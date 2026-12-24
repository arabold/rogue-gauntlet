# Snake

Edited by the [character workflow](../../../character-workflow.md), on a rig authored for it: the root at the neck's base, six body bones back to the tail, three neck bones and the head. The head stays steady while the body swings behind it. It exports at 1.3 times its source, 1.4 m tall and 2.6 m long.

- The turnaround lays the concept's curved body straight, since an image model cannot draw the curve from four sides and the rig bends it anyway. The front view's stray crossbar was cleared by hand, and the back view, drawn from above, is left out (`omit_views`).
- `undersides` paints the belly, which shows when it lies on its side in death.

| Clip | Motion |
| --- | --- |
| `Idle` | Loose S with slow sways |
| `Slither` | Its movement, a sine down the spine (`waves`) |
| `Strike` | Coils the neck back, holds, strikes forward and down |
| `Hit` | Jerks the head back |
| `Death`, `Dead` | Rears, thrashes and rolls onto its side; holds that pose |
| `Coiled`, `Uncoil` | Its ambush rest in a tight ring; from there into the idle |
