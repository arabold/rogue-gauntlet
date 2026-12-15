# Ironward Sallet

This pilot follows the [selected Sallet crop](reference.png) from the [Ironward concept sheet](../ironward.reference.jpg). The bowl continues into a turned tail, with a broad raised crown joint and a separate curved visor. The raised visor frame has a modeled sight opening with a recessed liner. Flush pins attach the visor and tail liner.

The Blender profile follows the concept's silhouette and placement of the visor lip, hinge, and tail pins. The four adventurer heads establish clearance and keep the existing attachment frame. The editable [Blender source](ironward_sallet.blend) exports with the shared dungeon atlas.

Local TRELLIS.2 was tested offline with a traced alpha mask, the 512 pipeline, and seed 42. It recovered the long tail and crown ridge. The comparison mesh had 199,999 triangles and open and nonmanifold edges, and its surface needed substantial cleanup. The game recipe uses the traced Blender model. The dense reconstruction was staged separately.

```bash
./.venv/bin/python asset-studio/costumes/helmet_lineups/export.py ironward_sallet /tmp/sallet-preview
```
