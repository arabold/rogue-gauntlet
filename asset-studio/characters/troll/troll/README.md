# Troll

The [approved concept](reference.png) supplies the broad slate-blue body, moss-covered shoulders and asymmetric cuffs. The [four-view turnaround](turnaround.png) keeps the hands empty and the iron shackle on the right.

[Tripo H3.1](provenance.json) reconstructed the turnaround in twelve parts. [The reconstruction recipe](reconstruction.json) reduces the parts to 9,616 triangles, maps them to the palette atlas and binds them to the large KayKit rig at 3.9 m. The [Blender source](troll_rigged.blend) uses the existing idle, walk, run, one-handed slash, hit, death and dead-pose clips, plus the rig's two-handed slam, baked on afterwards as the wind-up of the troll's rockfall cast.

The [2.50 m wooden club](../../../objects/weapons/club_troll/item.json) is a separate asset. Its origin sits at the grip, with the striking end along +Y. The mount in [provenance.json](provenance.json) is local to `handslot.r` in Godot/glTF coordinates, with translation in metres and rotation as an XYZW quaternion. It seats the shaft through the closed right fist and clears the shackle through the slash and death drop. The stock KayKit body tracks drive the fall. The hand slot's translation settles the club at the end of `Death_A` and keeps it there in `Death_A_Pose`.
