# Stone golem

Procedural rigid rocks on the large rig, about 3.9 m tall. [`golems.py`](../../../prefabs/creatures/golems.py) holds the geometry; `character.json` sets palette, surfaces and material kinds.

- Moss is clipped into the stone surface with matching normals, not laid over it.
- Each rock follows one joint. The export bakes the two half-rotation shoulder helpers into ordinary tracks.

```bash
./.venv/bin/python asset-studio/studio.py lineup golem/stone_golem
./.venv/bin/python asset-studio/studio.py export golem/stone_golem
```
