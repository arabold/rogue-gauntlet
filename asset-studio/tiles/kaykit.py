"""KayKit Dungeon Remastered tiles (CC0) as studio pieces, so derived tiles keep the original footprint.

Each face takes the slot of the texture swatch its UVs sample, and each corner keeps where it sits on
that swatch's vertical gradient (`uv_t`), so the studio palette reproduces KayKit's own shading:
light caps, the pale plinth band, darker bases. `gradients()` gives every swatch's exact gradient. Authored normals are kept. The readers are shared with the decor prefabs.
"""

from functools import lru_cache

from core import kit, material_kinds
from prefabs.decor import DUNGEON as SOURCE, gradients, swatch_piece  # noqa: F401

# What the tiles' swatches are made of (`core.material_kinds`): walls, pillars and floors are stone, and the black of
# grates and gated walls is their iron bars. A face on any other swatch fails, so a new source states its own.
MATERIAL_KINDS = {"kaykit_00": "stone", "kaykit_01": "stone", "kaykit_05": "stone", "kaykit_03": "iron_cast"}


@lru_cache(maxsize=None)
def load(name):
    """(piece, colors) for one KayKit dungeon tile, each face carrying its material kind in its slot; nodes must carry
    no transforms (true for the walls)."""
    piece, colors, _ = swatch_piece(SOURCE / f"{name}.gltf")
    unknown = sorted({str(s) for s in piece.slots} - set(MATERIAL_KINDS))
    if unknown:
        raise ValueError(f"KayKit tile {name}: no material kind for swatches {unknown}")
    slots = [material_kinds.tag(slot, MATERIAL_KINDS[slot]) for slot in piece.slots]
    return kit.Piece(piece.verts, piece.faces, slots, normals=piece.normals, uv_t=piece.uv_t), colors
