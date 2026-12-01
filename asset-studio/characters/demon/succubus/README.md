# Succubus (`demon/succubus`)

Late-game Cathedral / Hell enemy built in KayKit hero proportions via scripted Blender reconstruction from Tripo H3.1 (`model_version: v3.1-20260211`).

- **Rig:** `skeleton` (KayKit humanoid template clips, `scale: 1.12`)
- **Output:** `res://assets/custom-monsters/demon/succubus.glb`
- **Build & Export:**
  ```bash
  ./.venv/bin/python asset-studio/studio.py reconstruct build demon/succubus
  ./.venv/bin/python asset-studio/studio.py export demon/succubus
  ```
