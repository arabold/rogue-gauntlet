# Evil Sorceress (`mage/evil_sorceress`)

Late-game Cathedral / Hell enemy built in KayKit hero proportions via scripted Blender reconstruction from Tripo H3.1 (`model_version: v3.1-20260211`), using `part_scales` (1.24× on the head, crown and crystal) to align head proportions directly with the game's heroes.

- **Rig:** `skeleton` (KayKit humanoid template clips, `scale: 1.1`)
- **Output:** `res://assets/custom-monsters/mage/evil_sorceress.glb`
- **Build & Export:**
  ```bash
  ./.venv/bin/python asset-studio/studio.py reconstruct build mage/evil_sorceress
  ./.venv/bin/python asset-studio/studio.py export mage/evil_sorceress
  ```
