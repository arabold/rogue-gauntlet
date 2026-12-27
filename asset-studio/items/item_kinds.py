"""What each face of an item is made of, baked into weapons, shields, armor and everything else a hero carries.

The kinds and the streams that carry them are the monsters' (`core.actor_kinds`); this names them for items, all in
`material_kinds.json`:

- `slots`, `families`, `items`: the kind of a recipe's palette slots, the most specific entry first: the item, its
  family (the folder under `objects/`), then every item. In each a slot is looked up by its full name, then by its
  first word, so `steel_dark` is steel and one item can still say what its `surface_ivory` is. Costume suits
  (`fittings.py`) are the family `suits`.
- `atlas`: models on the shared dungeon texture, the backpacks and the wearables from Blender, have no palette of their
  own; each names the kind of its texture cells, `"column,row"`, or of a whole material.

The ordinary armor looks (`costumes/looks.py`) are on that texture too, but name the kind of each cell where they pick
their colors, so they come with their own (`finish_look`).

A baked model with slots or cells of its own records them in its glTF `asset.extras`, so `studio.py item kinds` can bake
every shipped item again after the table changes, without rebuilding it. An export fails, naming the item, on a slot or
cell of no kind.
"""

import json
from pathlib import Path

from core import actor_kinds
from core.mesh import read_glb

REPO = Path(__file__).resolve().parents[2]
TABLE_PATH = Path(__file__).parent / "material_kinds.json"
TABLE = json.loads(TABLE_PATH.read_text())
ATLAS_GRID = (8, 4)
# A look splits each column in two, for a second material in the same color.
LOOK_GRID = (16, 4)
FOLDERS = ("assets/custom-items", "assets/custom-heroes/armor")
# Weapons only a monster holds are item recipes too, among the monsters' own models.
HELD = "assets/custom-monsters"
RECORD = "item_kinds"


def kind_of(key, slot):
    """The kind of `slot` on the item `key` (`family/name`), or None."""
    tables = (TABLE["items"].get(key, {}), TABLE["families"].get(key.split("/")[0], {}), TABLE["slots"])
    return next((table[name] for table in tables for name in (slot, slot.split("_")[0]) if name in table), None)


def finish(path, key, slots):
    """Bake the item `key` at `path`, whose palette columns are `slots` in order."""
    slots = list(slots)
    kinds = {slot: kind for slot in slots if (kind := kind_of(key, slot)) is not None}
    actor_kinds.bake(path, key, dict(enumerate(slots)), kinds, extras={RECORD: {"key": key, "slots": slots}})


def finish_atlas(path):
    """Bake a model on the dungeon texture at `path` by its file name."""
    path = Path(path)
    if path.stem not in TABLE["atlas"]:
        raise ValueError(f"{path.stem}: name the material kind of each texture cell under `atlas` in "
                         "items/material_kinds.json")
    kinds = TABLE["atlas"][path.stem]
    columns, cell_of = actor_kinds.grid(*ATLAS_GRID, kinds)
    actor_kinds.bake(path, path.stem, columns, kinds, cell_of)


def finish_look(path, kinds):
    """Bake a model on the dungeon texture that names the kind of each cell it draws, `{"column,row": kind}`."""
    path = Path(path)
    columns, cell_of = actor_kinds.grid(*LOOK_GRID, kinds)
    actor_kinds.bake(path, path.stem, columns, kinds, cell_of, extras={RECORD: {"cells": kinds}})


def _record(path):
    return read_glb(str(path))[0]["asset"].get("extras", {}).get(RECORD)


def shipped():
    """Every item model in the game that this module finishes."""
    models = [path for folder in FOLDERS for path in sorted((REPO / folder).rglob("*.glb"))]
    return models + [path for path in sorted((REPO / HELD).rglob("*.glb")) if _record(path)]


def refresh(path):
    """Bake the shipped model at `path` again from the table."""
    record = _record(path)
    if record and "cells" in record:
        finish_look(path, record["cells"])
    elif record:
        finish(path, record["key"], record["slots"])
    else:
        finish_atlas(path)
