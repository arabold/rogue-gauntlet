"""Material kinds for KayKit's monsters and weapons: `studio.py kaykit` bakes them into the downloaded models in place.

KayKit's skeletons, weapons, shields and arrow ship finished, so they have no recipe, rig or export here. `characters/kaykit.json` names each
model and the kind of every cell of its texture, or of every plain material, that it uses, and `actor_kinds` writes them as it does for the Studio's
own monsters. Only vertex data changes: skins, clips, node names and textures stay KayKit's. Run it again after
replacing a model with a new download; baking a baked model changes nothing.

The glowing eyes take kind `none`: they are a white metal whose color is all emission, and any non-metal kind would
light them white.
"""

import json
from pathlib import Path

from core import actor_kinds

STUDIO = Path(__file__).resolve().parents[1]
TABLE = STUDIO / "characters/kaykit.json"


def packs():
    """`(model path, columns, kinds, cell_of)` for every model in the table, ready for `actor_kinds.bake`."""
    for pack in json.loads(TABLE.read_text()):
        columns, cell_of = actor_kinds.grid(*pack.get("grid", (1, 1)), pack.get("cells", {}))
        for model in pack["models"]:
            yield STUDIO.parent / pack["folder"] / model, columns, {**pack.get("cells", {}), **pack.get("materials", {})}, cell_of


def main():
    for path, columns, kinds, cell_of in packs():
        actor_kinds.bake(path, path.stem, columns, kinds, cell_of)
        print(f"baked {path.relative_to(STUDIO.parent)}")
