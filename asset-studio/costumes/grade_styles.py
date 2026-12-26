"""How the armor and helmets that restyle a finished model look at their tier: colors, what is missing, and art.

`armor_grades.py` cuts these looks into the models. A tier always tells the same story: 2 worn, 3 sound with a modest
trim, 4 richly trimmed, 5 regal. The swatches are shared with the pieces modeled from scratch (`suits.py`, `headgear.py`)."""

# Palette row, column, light and dark end, and what the surface is made of. One model can draw only one material from a
# palette cell twice, so at most two materials share one.
SWATCHES = {
    "taupe": (0, 7, .15, .88, "cloth"), "wool": (0, 5, .45, .97, "cloth"), "slate": (1, 2, .45, .98, "cloth"),
    "charcoal": (0, 0, .05, .80, "cloth"), "black": (0, 3, .00, .45, "cloth"), "navy": (3, 2, .80, .99, "cloth"),
    "royal": (3, 2, .68, .96, "cloth"), "wine": (1, 4, .62, .98, "cloth"), "plum": (1, 4, .80, .99, "cloth"),
    "crimson": (2, 3, .62, .98, "cloth"), "purple": (1, 3, .45, .90, "cloth"), "teal": (1, 5, .90, .995, "cloth"),
    "socket": (0, 5, .82, .9995, "bone"), "serpent": (1, 2, .66, .99, "leather"), "serpent_deep": (0, 0, .10, .85, "leather"),
    "blood_cloth": (0, 6, .94, .9995, "cloth"), "briar": (0, 7, .90, .999, "bone"), "briar_tip": (0, 7, .45, .90, "bone"),
    "parchment": (3, 0, .48, .93, "cloth"),
    "rust_light": (0, 4, .80, .99, "iron_band"),
    "light_hide": (0, 7, .02, .62, "leather"), "light_brown": (0, 7, .02, .66, "cloth"), "rust_plate": (0, 2, .62, .98, "iron_band"),
    "leaf": (2, 1, .30, .86, "cloth"), "leaf_dark": (2, 1, .58, .96, "cloth"), "soot": (3, 5, .70, .93, "cloth"), "soot_dark": (3, 5, .82, .995, "cloth"),
    "plum_silk": (1, 3, .70, .97, "cloth"), "ivory": (3, 0, .20, .80, "cloth"), "ermine": (3, 0, .12, .62, "fur"), "slate_blue": (1, 2, .72, .995, "cloth"),
    "brown_boot": (0, 7, .50, .95, "leather"), "fur_tan": (0, 5, .45, .95, "fur"), "fur_light": (0, 5, .25, .80, "fur"), "fur_dark": (0, 7, .62, .985, "fur"),
    "fur_brown": (0, 7, .38, .90, "fur"), "ash_fur": (0, 0, .35, .92, "fur"), "shade_hide": (0, 3, .05, .55, "leather"),
    "worn_dull": (0, 1, .35, .95, "iron_band"), "dull_dark": (0, 1, .62, .995, "metal_polished"), "mail": (0, 0, .10, .80, "metal_polished"),
    "dragon": (3, 4, .87, .994, "iridescent"), "dragon_light": (3, 4, .77, .975, "iridescent"), "dragon_dark": (3, 4, .93, .999, "iridescent"),
    "white_plate": (3, 0, .08, .66, "metal_polished"), "crimson_deep": (2, 3, .84, .995, "cloth"),
    "moss_leaf": (2, 1, .40, .92, "cloth"), "pine": (3, 4, .62, .98, "cloth"), "rust": (0, 4, .45, .95, "cloth"), "tan": (0, 2, .45, .95, "cloth"),
    "sand": (1, 1, .55, .98, "cloth"),
    "steel": (0, 1, .10, .75, "metal_polished"), "dull": (0, 1, .55, .99, "metal_polished"),
    "bright": (1, 0, .25, .98, "metal_polished"), "silver": (1, 0, .10, .80, "metal_polished"),
    "iron": (0, 0, .00, .75, "iron_band"), "coal_cloth": (0, 3, .00, .45, "cloth"), "coal": (0, 3, .00, .30, "metal_polished"),
    "ruddy": (0, 4, .60, .98, "metal_polished"), "blood": (2, 3, .72, .995, "metal_polished"),
    "bronze": (3, 1, .45, .92, "gold"), "gold": (2, 5, .20, .90, "gold"),
    "hide": (0, 7, .35, .93, "leather"), "dark_hide": (0, 7, .74, .995, "leather"), "red_hide": (0, 4, .55, .97, "leather"),
    "tan_hide": (0, 2, .45, .95, "leather"), "brown_fur": (0, 7, .30, .95, "fur"), "black_fur": (0, 0, .55, .99, "fur"),
    "bone": (3, 0, .20, .70, "bone"), "skin": (1, 7, .20, .32, "skin"),
    "eye": (0, 3, .10, .60, "eye"),
    "wolf_fur": (0, 1, .30, .92, "fur"), "wolf_dark": (0, 1, .60, .995, "fur"), "wolf_pale": (0, 1, .05, .70, "fur"),
    "boar_fur": (0, 7, .48, .92, "fur"), "boar_dark": (0, 7, .82, .998, "fur"), "bear_muzzle": (0, 7, .05, .50, "fur"),
    "snout": (0, 2, .45, .95, "skin"), "snout_dark": (0, 5, .75, .98, "skin"), "tooth": (3, 0, .25, .80, "bone"),
    "bone_mid": (3, 0, .55, .95, "bone"), "old_bone": (3, 0, .80, .995, "bone"), "horn": (3, 0, .74, .995, "bone"),
    "horn_dark": (0, 5, .30, .90, "bone"), "antler": (0, 7, .10, .62, "bone"),
    "forest": (3, 4, .90, .999, "cloth"), "pine_edge": (3, 4, .72, .94, "cloth"),
    "russet": (0, 4, .56, .975, "cloth"), "tan_quilt": (0, 5, .35, .92, "cloth"), "worn_iron": (0, 7, .05, .62, "iron_band"),
    "worn_brown": (0, 7, .20, .88, "cloth"), "patch_olive": (0, 4, .62, .97, "cloth"), "rope": (1, 1, .45, .95, "cloth"),
    "rope_dark": (1, 1, .72, .998, "cloth"), "royal_calm": (3, 2, .66, .92, "cloth"), "ember_red": (2, 3, .90, .999, "cloth"),
    "plume_red": (2, 3, .72, .99, "cloth"),
    "flame": (0, 6, .10, .50, "cloth"), "ember_dark": (2, 3, .97, .999, "cloth"), "midnight": (3, 2, .82, .97, "cloth"),
    "rust_iron": (0, 7, .40, .90, "iron_band"), "rag": (0, 5, .66, .96, "cloth"), "stain": (0, 5, .88, .999, "cloth"),
    "russet_edge": (0, 4, .36, .80, "cloth"), "cream_fur": (3, 0, .58, .985, "fur"),
}

DIAMOND = ((0, -.5), (.38, 0), (0, .5), (-.38, 0))
BLOT = ((-.62, -.10), (-.20, -.36), (.38, -.40), (.70, .02), (.30, .30), (-.28, .42))
PATCH = ((-.5, -.42), (.46, -.5), (.5, .40), (-.40, .5))
SPIKE = ((-.30, -.5), (.30, -.5), (0, .5))

# Which palette cells of a model make up each role. A cell is (row, column) of the shared texture, or the place of a
# column across a model's own texture.
ROLES = {
    "studded_leather": {"main": [(0, 7)], "coat": [(0, 4)], "trim": [(1, 1), (0, 2)], "collar": [(2, 1)], "metal": [(1, 2), (0, 1)]},
    "steel_plate": {"metal": [(0, 1)], "edge": [(1, 2)], "lower": [(0, 0)], "cloth": [(2, 3)], "under": [(0, 3)]},
    "astral_vestments": {"main": [(1, 3)], "under": [(3, 2)], "trim": [(1, 1), (3, 1)], "gem": [(3, 0)]},
    "mithril_hauberk": {"metal": [(1, 2)], "edge": [(0, 1)], "cloth": [(3, 2)], "cuff": [(1, 0)]},
    "nightweave_armor": {"main": [(0, 3)], "under": [(0, 0)], "trim": [(2, 0)], "edge": [(0, 1)], "metal": [(1, 2), (1, 0)]},
    "gilded_full_plate": {"metal": [(0, 1)], "edge": [(1, 2)], "trim": [(3, 1)], "cloth": [(3, 2), (2, 6)]},
    "dragon_scale_mail": {"spur": [(3, 0), (1, 1)]},
    "oathbreaker_harness": {"hide": [(0, 7)], "metal": [(0, 0)], "edge": [(0, 1), (0, 3)]},
    "wizard_hat": {"main": [.41], "band": [.25], "buckle": [.09]},
    "cathedral_helm": {"metal": [(1, 2)], "trim": [(1, 1), (3, 1)], "nose": [(1, 0)]},
    "bear_hood": {"fur": [.25], "eye": [.09], "tooth": [.41]},
}

# What each model's art is, by tier. A step names the end of a part's name, "top:" for art laid out from above, then the
# operation and its measures in metres. "inlay" is the item's own accent.
ART = {
    "studded_leather": {
        2: [("SplitCoatTail", "tear", .13), ("LayeredSidePanel2", "tear", .08), ("SplitCoatTail", "mark", "patch", PATCH, 155, .15, .13, 8),
            ("SplitCoatTail", "mark", "darn", PATCH, 215, .20, .12, -9)],
    },
    "steel_plate": {
        4: [("SquaredBreastplate", "band", "inlay", .060, .024), ("SegmentedFauld", "band", "inlay", .070, .022), ("HipLame3", "band", "inlay", .030, .022),
            ("ShoulderLame1", "row", "inlay", DIAMOND, .125, .12, 14)],
    },
    "mithril_hauberk": {
        4: [("SplitSergeSkirt", "band", "inlay", .035, .026), ("BackMantlePanel", "band", "inlay", .040, .022)],
        5: [("SplitSergeSkirt", "band", "inlay", .030, .028), ("SplitSergeSkirt", "row", "inlay", DIAMOND, .125, .11, 13),
            ("BackMantlePanel", "band", "inlay", .040, .024), ("MantlePanel", "row", "inlay", DIAMOND, .150, .12, 13)],
    },
    "nightweave_armor": {
        5: [("AsymmetricCoatTails", "band", "inlay", .050, .024), ("AsymmetricCoatTails", "row", "inlay", DIAMOND, .150, .12, 13),
            ("AsymmetricCoatTails", "band", "inlay", .225, .018), ("ShoulderYoke", "band", "inlay", .050, .022), ("ShoulderYoke", "row", "inlay", DIAMOND, .135, .10, 13)],
    },
    "gilded_full_plate": {
        2: [(("SunBoss", *(f"SunRay{i}" for i in range(1, 9)), "HeraldicShield", "CuirassFlute-1_0", "CuirassFlute-1_1", "CuirassFlute1_0",
              "CuirassFlute1_1", "TassetFlute", "LeftPauldron1"), "drop"), ("BlueLivery", "tear", .12), ("Tasset", "chip", .06),
            ("RightPauldron1", "chip", .05), ("Cuirass", "mark", "soot", BLOT, 165, .20, .20, 0), ("Cuirass", "mark", "soot", BLOT, 215, .32, .16, 35),
            ("RightPauldron1", "mark", "soot", BLOT, 250, .14, .16, 10), ("ArmingCoat", "tear", .08)],
        4: [(tuple(f"SunRay{i}" for i in range(1, 9)), "drop"), ("Cuirass", "band", "inlay", .045, .024), ("Pauldron1", "row", "inlay", DIAMOND, .125, .11, 14)],
        5: [("Cuirass", "band", "inlay", .040, .026), ("Cuirass", "row", "inlay", SPIKE, .150, .15, 13), ("Pauldron1", "row", "inlay", DIAMOND, .125, .13, 14),
            ("Pauldron3", "band", "inlay", .010, .020), ("ArticulatedFauld", "row", "inlay", DIAMOND, .065, .075, 15), ("ArmingCoat", "band", "inlay", .035, .024)],
    },
    "wizard_hat": {
        2: [("top:F332", "tear", .06), ("top:F332", "mark", "patch", PATCH, 205, .28, .24, 12)],
        4: [("top:F332", "band", "inlay", .050, .045), ("top:F332", "row", "inlay", DIAMOND, .245, .19, 12)],
    },
    "cathedral_helm": {
        3: [("CrownMoulding", "drop")],
        4: [("CathedralShell", "stars", "inlay", DIAMOND, .81, .13, 12)],
        5: [("CathedralShell", "stars", "inlay", DIAMOND, .81, .16, 14), ("CathedralShell", "stars", "inlay", SPIKE, .50, .17, 14)],
    },
    "bear_hood": {
        2: [("F260", "spot", "patch", PATCH, 160, .80, .20, 10), ("F260", "spot", "darn", PATCH, 215, .60, .18, -12)],
    },
}
INKS = {"patch": "wool", "darn": "rust", "soot": "iron"}
ACCENT = {3: "bronze", 4: "silver", 5: "gold"}

# How far each helmet model is drawn in where it stands off the head.
SNUG = {"cathedral_helm": .060, "bear_hood": .030}

# Item: model, tier, a swatch for each role, and its own inks where the tier's do not suit it.
LOOKS = {
    "studded_leather": ("studded_leather", 2, {"main": "taupe", "coat": "red_hide", "trim": "taupe", "collar": "wool", "metal": "dull"}, {"darn": "tan"}),
    "steel_plate": ("steel_plate", 4, {"metal": "steel", "edge": "gold", "lower": "steel", "cloth": "royal"}, {"inlay": "gold"}),
    "mithril_hauberk_t4": ("mithril_hauberk", 4, {"metal": "steel", "edge": "dull", "cloth": "wine", "cuff": "silver"}),
    "mithril_hauberk": ("mithril_hauberk", 5, {"metal": "silver", "edge": "steel", "cloth": "royal", "cuff": "gold"}),
    "nightweave_armor": ("nightweave_armor", 5, {"main": "black", "under": "charcoal", "trim": "teal", "edge": "steel", "metal": "silver"}, {"inlay": "silver"}),
    "bloodiron_full_plate_t2": ("gilded_full_plate", 2, {"metal": "ruddy", "edge": "ruddy", "trim": "iron", "cloth": "taupe"}),
    "bloodiron_full_plate_t4": ("gilded_full_plate", 4, {"metal": "blood", "edge": "steel", "trim": "steel", "cloth": "black"}),
    "bloodiron_full_plate": ("gilded_full_plate", 5, {"metal": "blood", "edge": "gold", "trim": "gold", "cloth": "black"}),
    "fox_fire_hat": ("wizard_hat", 2, {"main": "rust", "band": "hide", "buckle": "dull"}, {"patch": "tan"}),
    "glacier_hat": ("wizard_hat", 4, {"main": "royal", "band": "slate", "buckle": "silver"}),
    "cathedral_helm": ("cathedral_helm", 3, {"metal": "steel", "trim": "dull", "nose": "dull"}),
    "bloodiron_cathedral_helm_t4": ("cathedral_helm", 4, {"metal": "blood", "trim": "steel", "nose": "steel"}),
    "bloodiron_cathedral_helm": ("cathedral_helm", 5, {"metal": "blood", "trim": "gold", "nose": "gold"}),
    "blacksteel_cathedral_helm": ("cathedral_helm", 5, {"metal": "coal", "trim": "silver", "nose": "silver"}, {"inlay": "silver"}),
    "black_bear_hood": ("bear_hood", 2, {"fur": "black_fur", "eye": "eye", "tooth": "bone"}),
}
# Models finished under another name in `material_kinds.json`.
FINISHED_AS = {"cathedral_helm": "ironward_cathedral_helm"}

SPURS = ("LeftShoulderSpur", "RightShoulderSpur")
LAMES = tuple(f"{side}ShoulderLame{i}" for side in ("Left", "Right") for i in (1, 2, 3))
SCALLOPS = ("BackMantlePanel", "LeftMantlePanel", "RightMantlePanel")
SKIRT = ("LeftSplitSergeSkirt", "RightSplitSergeSkirt")

# What sets a look's shape apart: parts it lacks ("drop"), parts borrowed from other suits ("add": model, parts, colors),
# parts made larger ("grow": size, lift), a crown (color, height, radius, points, tall, back) and art of its own.
BUILDS = {
    "studded_leather": {"drop": ("LayeredSidePanel1",), "add": [("nightweave_armor", ("ShoulderYoke",), {"main": "wool", "under": "wool", "edge": "taupe"})],
                           "art": [("ShoulderYoke", "tear", .09)]},
    "steel_plate": {"grow": {"ShoulderLame1": (1.18, 0), "ShoulderLame2": (1.12, 0)}, "add": [("astral_vestments", ("MantleBackfall",), {"main": "royal", "under": "navy", "trim": "gold"})],
                       "art": [("MantleBackfall", "band", "inlay", .090, .026)]},
    "mithril_hauberk_t4": {"drop": SCALLOPS, "add": [("steel_plate", LAMES, {"metal": "steel", "edge": "silver", "lower": "steel", "under": "wine"})]},
    "mithril_hauberk": {"grow": {"MantlePanel": (1.08, 0)}},
    "nightweave_armor": {"drop": ("ShoulderYoke",), "add": [("mithril_hauberk", SCALLOPS, {"metal": "black", "edge": "charcoal"})],
                         "art": [("MantlePanel", "band", "inlay", .030, .022)]},
    "bloodiron_full_plate_t4": {"drop": ("LeftPauldron1", "RightPauldron1"), "add": [("oathbreaker_harness", ("HeavyShoulderPelt",), {"hide": "black_fur"})]},
    "bloodiron_full_plate": {"grow": {"Pauldron1": (1.18, 0), "ShoulderSpur": (1.5, .04)},
                             "add": [("dragon_scale_mail", SPURS, {"spur": "bone"}), ("mithril_hauberk", SKIRT, {"cloth": "black", "metal": "gold"})]},
    "fox_fire_hat": {"art": [("F332", "cone", 1.0, .45, -.2), ("F332", "brim", .55, .34, 3, 60, .95)]},
    "glacier_hat": {"art": [("F332", "cone", .75, 1.35, .05), ("F332", "brim", .55, .16, 2, 90, 1)]},
    "bloodiron_cathedral_helm_t4": {"add": [("CREST", "iron", 1.9, .05)]},
    "bloodiron_cathedral_helm": {"crown": [("gold", .70, .575, 8, .26)], "drop": ("VaultedComb",)},
    "blacksteel_cathedral_helm": {"add": [("CREST", "crimson", 2.3, .02)], "drop": ("VaultedComb",)},
}
