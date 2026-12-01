"""Export Studio pieces onto the dungeon pack's own texture and material, so props share the world's palette.

The pack's dungeon props are UV-mapped onto one 8x4 grid of vertical gradient swatches
(`assets/kaykit-dungeon-remastered/dungeon_texture.png`, byte-identical to the Studio's
`rigs/item_palette.png`) with a single plain material, matte as the project imports it (metallic 0, roughness 0.85). The
pack paints all its props with a handful of those swatches (`PACK`), and every Studio material slot maps onto one of them
(`SWATCHES`), so props never invent a shade of their own. The shade inside a swatch is the characters' ramp
(`core.export.gradient_coordinates`: height, darker on faces turned down) over the v range measured on the pack's
tables, barrels, crates and beds, from about 0.1 at a model's top to 0.86 at its foot. Flames and glowing brews alone get
an emissive copy of the material.
"""

from pathlib import Path

from core.export import DUNGEON_SWATCHES, DUNGEON_TEXTURE, KAYKIT_SAMPLER, MATTE_ROUGHNESS, dungeon_atlas, export_static

TEXTURE = Path(DUNGEON_TEXTURE)
PACK = DUNGEON_SWATCHES
_SLOT_TO_PACK = {
    'wood': 'wood', 'wood_dark': 'wood_dark', 'bark': 'wood_dark', 'wood_light': 'wood_light', 'endgrain': 'wood_light',
    'stone': 'stone', 'stone_dark': 'stone_dark', 'stone_light': 'stone_light', 'marble': 'stone', 'marble_dark': 'stone_dark',
    'rock': 'wood_dark', 'rock_dark': 'stone_dark',
    'iron': 'stone', 'iron_dark': 'stone_dark', 'steel': 'silver', 'pot': 'stone_dark', 'pot_inner': 'black',
    'copper': 'wood_light', 'gold': 'gold', 'trim': 'gold', 'silver': 'silver',
    'wax': 'cream', 'wick': 'wood_dark', 'flame': 'gold', 'coal': 'black',
    'cloth_red': 'red', 'cloth_blue': 'blue', 'cloth_green': 'green', 'linen': 'tan', 'leather': 'wood_dark',
    'parchment': 'cream', 'parchment_dark': 'tan', 'ink': 'wood_dark',
    'straw': 'yellow', 'straw_dark': 'rust', 'hay': 'yellow', 'soil': 'wood_dark', 'sand': 'tan', 'rope': 'tan',
    'bone': 'cream', 'web': 'cream', 'socket': 'black',
    'clay': 'wood_light', 'clay_worn': 'wood_light', 'clay_dark': 'wood', 'glaze': 'blue', 'glaze_light': 'tan',
    'liquid': 'teal', 'ocean': 'blue', 'land': 'tan',
    'crust': 'wood_light', 'crumb': 'tan', 'cheese': 'yellow', 'rind': 'gold', 'herb': 'green', 'lavender': 'lavender',
    'leaf': 'green',
    # Sewer fixtures: the slimy wall's drain pipe and slime.
    'pipe': 'wood_dark', 'slime': 'green',
    # Mines: pyrite, crystals and the lantern's warm core.
    'ore_gold': 'gold', 'ore_crystal': 'crystal', 'ore_crystal_blue': 'blue', 'lantern_glow': 'gold',
}
SWATCHES = {slot: PACK[swatch] for slot, swatch in _SLOT_TO_PACK.items()}
EMISSIVE = {'flame', 'liquid', 'lantern_glow'}


def export(path, name, piece, crease=40.0, slot_crease=None, height_range=None, shared_atlas=None):
    """Write `piece` as a GLB on the pack's texture: its one material, plus an emissive copy for glowing slots.

    The ramp spans the piece's own height unless `height_range` fixes it, so parts exported apart (a pendulum's blade
    and the shaft it hangs from) shade as one.
    """
    slots = [str(s) for s in piece.slots]
    missing = sorted(set(slots) - set(SWATCHES))
    if missing:
        raise ValueError(f'No dungeon swatch for slots {missing}')
    slot_crease = slot_crease or {}
    materials = {
        slot: {
            'swatch': _SLOT_TO_PACK[slot],
            'range': (0.04, 0.94),
            'metallic': 0.0,
            'roughness': MATTE_ROUGHNESS,
            'crease': float(slot_crease.get(slot, crease)),
            **({'emissive': True} if slot in EMISSIVE else {}),
        }
        for slot in set(slots)
    }
    atlas = shared_atlas if shared_atlas is not None else dungeon_atlas(embed=True)
    # Sampled like the pack's own props, and flames shade down the ramp like everything else rather than flat.
    export_static(path, name, piece, materials=materials, crease=crease, height_range=height_range, shared_atlas=atlas,
                  sampler=KAYKIT_SAMPLER, flat_emissive=False)
