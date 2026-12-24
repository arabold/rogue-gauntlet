# The Forsaken Warden

The Garrison's gatekeeper, on KayKit's large rig with brute proportions: the greathelm is a quarter of his height, sunk between huge pauldrons, with a barrel chest, fists at his thighs and short legs set wide. Edit him by the [character workflow](../../../character-workflow.md).

- The concept was drawn from renders of KayKit's Orc Brute, for proportions, and the Orc Warrior, for finish.
- Breastplate and helmet are rigid. Each pauldron keeps 40% on the chest and follows the arm for the rest, so it rides the shoulder without swinging into the helmet.
- The sword and shield are Studio props ([`items/executioner.py`](../../../items/executioner.py)) mounted on the rig's hand slots through `props` and exported as their own meshes. The war horn is part of the belt.
- He exports at 1.15, about 4.6 m tall. The scene's `TrailBase` and `TrailTip` markers make the slash trail follow the blade.
