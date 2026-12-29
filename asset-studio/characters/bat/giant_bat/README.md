# Giant bat

Built on the Quaternius [bat rig](../../../rigs/creatures/README.md), edited by the [character workflow](../../../character-workflow.md).

- The rig rests with its wings raised; the mesh has them spread. `rig.chains` refits each wing along its leading edge, bends it onto the mesh to weight it, and returns it to the rest pose, so the rig's own flap drives the new wings.
- Both of the rig's attacks whirl the whole body, which read as the bat spinning in place, so neither is exported. `Bite` keeps `Attack`'s wing beat and kick, and lunges with the head instead of turning. `Dead` holds the last frame of `Death`.
- The palette is about 1.25 times the turnaround's tones, or the dark fur would read as black.
- It exports at 0.4 of the rig, a 2.2 m wingspan. The rig keeps its root on the floor with the bat hovering above, so the monster scene lifts the model by 1.05 m.
