# Dungeon spider

The CC0 Quaternius spider with Studio surfaces: satin charcoal chitin and glossy red eyes. Shape, weights and clips are the original's; [provenance.json](provenance.json) records its source and `rigs/creatures/spider/LICENSE.txt` its license.

- `source.glb` is what the export reads. `source.blend` is an editable copy: after changing geometry or UVs there, export a new `source.glb` and refresh `surface.json`.
- Recolor through `shell` and `eyes` in `character.json`. The material kinds are in the same file.
- It has no run or hit clip.

```bash
./.venv/bin/python asset-studio/studio.py lineup beasts/spider
./.venv/bin/python asset-studio/studio.py export beasts/spider
```
