# Agent Skills & Customizations

Customizations in this repository are organized into two tiers:

- **Project skills (`.agents/skills/`)**: Rogue Gauntlet-specific workflows (auto-discovered directly by Antigravity, Claude Code, and compatible agents):
  - `assets` — 3D art authoring, fitting, preview, and export (Asset Studio).
  - `code-simplify` — Diff review for reuse, simplification, and efficiency.
  - `game-cutscenes` — Storybook chronicle plates, Gemini British VO synthesis, word-timestamp sync, and voiced Movie Maker capture.
  - `game-vfx` — Spell art direction and matched gameplay recording review.
  - `gameplay-video` — Shot recorder staging and trailer/teaser cutting.
  - `godot-csharp` — Godot 4.8 C# architecture, `[Export]` authoring, and Mobile renderer rules.
  - `godot-mcp` — Godot scenes, resources, UID checks, and headless CLI tooling.
  - `program-design` — Code shape and implementation plans for substantial changes.
- **Vendored generic skills (`.agents/vendor/blender-skills/`)**: Third-party Blender art direction and modeling skills (`SOURCE-blender-skills.txt`), registered for Antigravity discovery via `.agents/skills.json`.
