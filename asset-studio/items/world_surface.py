"""Export Studio pieces onto the dungeon pack's own texture and material, so props share the world's palette.

The pack's dungeon props are UV-mapped onto one 8x4 grid of vertical gradient swatches
(`assets/kaykit-dungeon-remastered/dungeon_texture.png`, byte-identical to the Studio's
`rigs/item_palette.png`) with a single plain material, matte as the project imports it (metallic 0, roughness 0.85). The
pack paints all its props with a handful of those swatches (`core.export.DUNGEON_SWATCHES`), and every Studio material slot
maps onto one of them (`SWATCHES`), so props never invent a shade of their own. The shade inside a swatch is the characters' ramp
(`core.export.gradient_coordinates`: height, darker on faces turned down) over the v range measured on the pack's
tables, barrels, crates and beds, from about 0.1 at a model's top to 0.86 at its foot. Flames and glowing brews get an
emissive copy of the material, and polished metal (gold, silver, steel, copper) a reflective one.
"""

from core import material_kinds
from core.export import KAYKIT_SAMPLER, MATTE_ROUGHNESS, dungeon_atlas, export_static

# The stretch of a swatch's ramp a slot spans by default: KayKit's props run from about .1 at their top to .86 at their foot.
RAMP = (0.04, 0.94)
# Solid iron (bodies, bars, chains, cages, rails, wheels) is cast iron: the pack's dark stone swatch, which continues
# its iron swatch's ramp darker; frames take its darker half. Bands (hoops, straps, collars, hinge leaves, plates) keep
# the pack's own lighter iron as accents. Fasteners (bolts, rivets, hubs) take cast iron's light top, so they stand out
# by the ramp alone; pipe bolts take the dark foot of the pipes' own swatch, studs darker than the pipe they hold.
CAST_IRON = 'stone_dark'
# Polished metal gets a reflective copy of the material. Metal stops lighting its own color and shows its dim surroundings
# instead, so these slots sit on the light top of their swatches to stay as bright as the pack's matte props.
POLISHED = {'gold', 'trim', 'silver', 'steel', 'copper'}
POLISH = {'metallic': 0.4, 'roughness': 0.35}
# Studio material slot -> pack swatch, or (swatch, ramp stretch) where a slot needs its own part of the ramp.
SWATCHES = {
    'wood': 'wood', 'wood_dark': 'wood_dark', 'bark': 'wood_dark', 'wood_light': 'wood_light', 'endgrain': 'wood_light',
    'stone': 'stone', 'stone_dark': 'stone_dark', 'stone_light': 'stone_light', 'marble': 'stone', 'marble_dark': 'stone_dark',
    'rock': 'wood_dark', 'rock_dark': 'stone_dark',
    'iron': (CAST_IRON, (0.2, 0.96)), 'iron_dark': (CAST_IRON, (0.45, 0.96)), 'band': 'stone', 'bolt': (CAST_IRON, (0.0, 0.1)),
    'steel': ('silver', (0.0, 0.5)), 'pot': CAST_IRON, 'pot_inner': 'black',
    'copper': ('wood_light', (0.0, 0.5)), 'gold': ('gold', (0.05, 0.45)), 'trim': ('gold', (0.05, 0.45)),
    'silver': ('silver', (0.0, 0.5)),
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
    'pipe': 'wood_dark', 'pipe_bolt': ('wood_dark', (0.78, 0.96)), 'slime': 'green',
    # Mines: pyrite, crystals and the lantern's warm core.
    'ore_gold': 'gold', 'ore_crystal': 'crystal', 'ore_crystal_blue': 'blue', 'lantern_glow': 'gold',
}
EMISSIVE = {'flame', 'liquid', 'lantern_glow'}
# Studio material slot -> what it is made of (`core.material_kinds`), baked into props the game places. Swatches mean
# several materials (the dark wood swatch is wood, rock, leather and soil), so the slot decides, never its swatch.
KINDS = {
    'wood': 'wood', 'wood_dark': 'wood', 'bark': 'wood', 'wood_light': 'wood', 'endgrain': 'wood',
    'stone': 'stone', 'stone_dark': 'stone', 'stone_light': 'stone', 'marble': 'stone_polished',
    'marble_dark': 'stone_polished', 'rock': 'rock', 'rock_dark': 'rock',
    'iron': 'iron_cast', 'iron_dark': 'iron_cast', 'band': 'iron_band', 'bolt': 'iron_cast',
    'steel': 'metal_polished', 'pot': 'iron_cast', 'pot_inner': 'pitch',
    'copper': 'metal_polished', 'gold': 'gold', 'trim': 'gold', 'silver': 'metal_polished',
    'wax': 'wax', 'wick': 'cloth', 'flame': 'flame', 'coal': 'pitch',
    'cloth_red': 'cloth', 'cloth_blue': 'cloth', 'cloth_green': 'cloth', 'linen': 'cloth', 'leather': 'leather',
    'parchment': 'paper', 'parchment_dark': 'paper', 'ink': 'paper',
    'straw': 'plant', 'straw_dark': 'plant', 'hay': 'plant', 'soil': 'earth', 'sand': 'earth', 'rope': 'rope',
    'bone': 'bone', 'web': 'cloth', 'socket': 'pitch',
    'clay': 'ceramic', 'clay_worn': 'ceramic', 'clay_dark': 'ceramic', 'glaze': 'ceramic', 'glaze_light': 'ceramic',
    # A glowing brew keeps its own material in the game whatever its kind; none says so.
    'liquid': 'none', 'ocean': 'paper', 'land': 'paper',
    'crust': 'food', 'crumb': 'food', 'cheese': 'food', 'rind': 'food', 'herb': 'plant', 'lavender': 'plant',
    'leaf': 'plant',
    'pipe': 'iron_cast', 'pipe_bolt': 'iron_cast', 'slime': 'slime',
    'ore_gold': 'gold', 'ore_crystal': 'crystal', 'ore_crystal_blue': 'crystal', 'lantern_glow': 'flame',
}


def export(path, name, piece, crease=40.0, slot_crease=None, height_range=None, shared_atlas=None, kinds=False):
    """Write `piece` as a GLB on the pack's texture: its one material, plus emissive and polished copies where needed.

    The ramp spans the piece's own height unless `height_range` fixes it, so parts exported apart (a pendulum's blade
    and the shaft it hangs from) shade as one. `kinds` bakes each face's material kind (`KINDS`), for props the game
    places; creatures built from these slots, such as the gelatinous cube, export without. A slot may carry its own kind
    (`slot@kind`, `core.material_kinds`) where its swatch is borrowed from another material.
    """
    slots = [material_kinds.split(s)[0] for s in piece.slots]
    missing = sorted(set(slots) - set(SWATCHES))
    if missing:
        raise ValueError(f'No dungeon swatch for slots {missing}')
    slot_crease = slot_crease or {}
    materials = {
        slot: {
            'swatch': SWATCHES[slot] if isinstance(SWATCHES[slot], str) else SWATCHES[slot][0],
            'range': RAMP if isinstance(SWATCHES[slot], str) else SWATCHES[slot][1],
            **(POLISH if slot in POLISHED else {'metallic': 0.0, 'roughness': MATTE_ROUGHNESS}),
            'crease': float(slot_crease.get(slot, crease)),
            # Flames and glowing brews shade down the ramp like everything else rather than flat.
            **({'emissive': True, 'flat': False} if slot in EMISSIVE else {}),
        }
        for slot in set(slots)
    }
    atlas = shared_atlas if shared_atlas is not None else dungeon_atlas(embed=True)
    # Sampled like the pack's own props.
    export_static(path, name, piece, materials=materials, crease=crease, height_range=height_range, shared_atlas=atlas,
                  sampler=KAYKIT_SAMPLER, kinds=KINDS if kinds else None)
