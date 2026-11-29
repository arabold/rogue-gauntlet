# Vampire Overlord

| Form | Blender source | Approved turnaround | Triangles |
| --- | --- | --- | ---: |
| Human | [vampire_overlord.blend](vampire_overlord.blend) | [Aligned views](turnaround.png) | 21,190 |
| Transformed | [vampire_overlord_transformed.blend](../vampire_overlord_transformed/vampire_overlord_transformed.blend) | [Aligned views](turnaround_transformed.png) | 21,208 |

Both forms use one packed matte palette and KayKit's large body rig fitted to their existing silhouettes. Idle, Walk, Hit and Death use the pack's large body clips. Cast layers a spell gesture over a large-rig pose. The winged form adds animated membranes and jaw motion for SwoopBite and SwoopRetreat. The [human provenance](provenance.json) and [transformed provenance](../vampire_overlord_transformed/provenance.json) record the reconstruction and animation sources.

In Pose Mode, use the large-rig body joints to pose the torso and limbs. The human form has cape controls. The transformed form has jaw controls, five claw controls per hand, and a shoulder-blade hinge, upper spar and three distal ribs for each wing. The membranes deform with the ribs. The wings span 8.34 m in the neutral pose.

The game moves the swoop and backward dash through its collision and navigation systems. The clips supply visual lift, the wing strokes, the bite and the landing.
