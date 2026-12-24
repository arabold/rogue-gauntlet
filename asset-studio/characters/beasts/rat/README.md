# Dungeon rat

A CC0 Quaternius animal with reworked proportions and Studio surfaces; [provenance.json](provenance.json) records its source.

- `source.glb` is what the export reads. `source.blend` is an editable copy: after changing geometry there, export a new `source.glb` with the same skeleton, clips and palette UVs, and refresh `surface.json`.
- Recolor through `colors` in `character.json`. The material kinds are in the same file.
- The chosen size is baked in, so `scale` stays 1.0.

```bash
./.venv/bin/python asset-studio/studio.py lineup beasts/rat
./.venv/bin/python asset-studio/studio.py export beasts/rat
```
