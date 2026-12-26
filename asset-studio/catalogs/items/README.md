# Item catalogs

Current catalog: **271 items**, using the shared character shading pipeline.

[Complete visual overview](overview.png) · [Current validation and export status](status.json)

| Category | Items | Catalog |
| --- | ---: | --- |
| Backpacks | 3 | [View backpacks](backpacks.png) |
| Creatures | 1 | [View creatures](creatures.png) |
| Crystals | 5 | [View crystals](crystals.png) |
| Food | 13 | [View food](food.png) |
| Fountains | 8 | [View fountains](fountains.png) |
| Furnishings | 92 | [View furnishings](furnishings.png) |
| Jewelry | 24 | [View jewelry](jewelry.png) |
| Keys | 6 | [View keys](keys.png) |
| Potions | 36 | [View potions](potions.png) |
| Scrolls | 12 | [View scrolls](scrolls.png) |
| Shields | 12 | [View shields](shields.png) |
| Tools | 12 | [View tools](tools.png) |
| Weapons | 47 | [View weapons](weapons.png) |

Each published item has a final GLB, fingerprint manifest and `lineup.png` in its category/name folder: front, three-quarter, side and gameplay-scale views.

Godot-verified current exports: **0/272**. Authored-surface exceptions still flagged for geometry review: **2**. These exceptions are preserved original surfaces, not clean closed-mesh certifications.

Regenerate these catalogs from published outputs with `./.venv/bin/python asset-studio/studio.py item catalog`. Use `item lineup` to render candidates in OS temporary storage, inspect them, then `item publish` to finalize. Rendering never updates this catalog. Changed sources set `source_current: false` until reviewed again.

## Individual lineups

### Backpacks

- [backpack_adventurer](backpacks/backpack_adventurer/lineup.png)
- [backpack_expedition](backpacks/backpack_expedition/lineup.png)
- [backpack_reinforced](backpacks/backpack_reinforced/lineup.png)

### Creatures

- [gelatinous_cube_contents](creatures/gelatinous_cube_contents/lineup.png)

### Crystals

- [crystal_air](crystals/crystal_air/lineup.png)
- [crystal_arcane](crystals/crystal_arcane/lineup.png)
- [crystal_earth](crystals/crystal_earth/lineup.png)
- [crystal_fire](crystals/crystal_fire/lineup.png)
- [crystal_ice](crystals/crystal_ice/lineup.png)

### Food

- [drink_beer_stein](food/drink_beer_stein/lineup.png)
- [drink_water_canteen](food/drink_water_canteen/lineup.png)
- [drink_wine_bottle](food/drink_wine_bottle/lineup.png)
- [food_apple_red](food/food_apple_red/lineup.png)
- [food_bread_loaf](food/food_bread_loaf/lineup.png)
- [food_bread_roll](food/food_bread_roll/lineup.png)
- [food_cheese_wheel](food/food_cheese_wheel/lineup.png)
- [food_grapes_bunch](food/food_grapes_bunch/lineup.png)
- [food_meat_drumstick](food/food_meat_drumstick/lineup.png)
- [food_meat_raw](food/food_meat_raw/lineup.png)
- [food_meat_sausage](food/food_meat_sausage/lineup.png)
- [food_meat_steak](food/food_meat_steak/lineup.png)
- [food_pear_golden](food/food_pear_golden/lineup.png)

### Fountains

- [fountain_chalice_health](fountains/fountain_chalice_health/lineup.png)
- [fountain_chalice_mana](fountains/fountain_chalice_mana/lineup.png)
- [fountain_font_health](fountains/fountain_font_health/lineup.png)
- [fountain_font_mana](fountains/fountain_font_mana/lineup.png)
- [fountain_spring_health](fountains/fountain_spring_health/lineup.png)
- [fountain_spring_mana](fountains/fountain_spring_mana/lineup.png)
- [fountain_tiered_health](fountains/fountain_tiered_health/lineup.png)
- [fountain_tiered_mana](fountains/fountain_tiered_mana/lineup.png)

### Furnishings

- [altar_stone](furnishings/altar_stone/lineup.png)
- [archery_target](furnishings/archery_target/lineup.png)
- [armor_stand](furnishings/armor_stand/lineup.png)
- [blasting_kegs](furnishings/blasting_kegs/lineup.png)
- [brazier](furnishings/brazier/lineup.png)
- [bucket](furnishings/bucket/lineup.png)
- [bust_pedestal](furnishings/bust_pedestal/lineup.png)
- [candelabra](furnishings/candelabra/lineup.png)
- [candle_plate](furnishings/candle_plate/lineup.png)
- [cauldron](furnishings/cauldron/lineup.png)
- [church_bell](furnishings/church_bell/lineup.png)
- [coffin](furnishings/coffin/lineup.png)
- [coffin_open](furnishings/coffin_open/lineup.png)
- [crystal_cluster_huge](furnishings/crystal_cluster_huge/lineup.png)
- [crystal_cluster_tall](furnishings/crystal_cluster_tall/lineup.png)
- [dart_slit](furnishings/dart_slit/lineup.png)
- [desk](furnishings/desk/lineup.png)
- [fallen_beam](furnishings/fallen_beam/lineup.png)
- [fighting_ring](furnishings/fighting_ring/lineup.png)
- [furnace](furnishings/furnace/lineup.png)
- [gallows](furnishings/gallows/lineup.png)
- [globe](furnishings/globe/lineup.png)
- [goo_barrel](furnishings/goo_barrel/lineup.png)
- [grave_chest_tomb](furnishings/grave_chest_tomb/lineup.png)
- [grave_cross](furnishings/grave_cross/lineup.png)
- [grave_crypt_gabled](furnishings/grave_crypt_gabled/lineup.png)
- [grave_crypt_pyramid](furnishings/grave_crypt_pyramid/lineup.png)
- [grave_leaning](furnishings/grave_leaning/lineup.png)
- [grave_pedestal](furnishings/grave_pedestal/lineup.png)
- [grave_pedestal_candles](furnishings/grave_pedestal_candles/lineup.png)
- [grave_round](furnishings/grave_round/lineup.png)
- [grave_slab](furnishings/grave_slab/lineup.png)
- [grave_table_tomb](furnishings/grave_table_tomb/lineup.png)
- [grave_wood](furnishings/grave_wood/lineup.png)
- [graveyard_fence](furnishings/graveyard_fence/lineup.png)
- [graveyard_fence_broken](furnishings/graveyard_fence_broken/lineup.png)
- [graveyard_fence_corner](furnishings/graveyard_fence_corner/lineup.png)
- [graveyard_fence_half](furnishings/graveyard_fence_half/lineup.png)
- [graveyard_gate](furnishings/graveyard_gate/lineup.png)
- [hanging_cage](furnishings/hanging_cage/lineup.png)
- [hanging_cage_bones](furnishings/hanging_cage_bones/lineup.png)
- [hay_bale](furnishings/hay_bale/lineup.png)
- [hay_bales](furnishings/hay_bales/lineup.png)
- [hearth](furnishings/hearth/lineup.png)
- [iron_maiden](furnishings/iron_maiden/lineup.png)
- [iron_maiden_open](furnishings/iron_maiden_open/lineup.png)
- [mausoleum](furnishings/mausoleum/lineup.png)
- [mine_cart_empty](furnishings/mine_cart_empty/lineup.png)
- [mine_cart_ore](furnishings/mine_cart_ore/lineup.png)
- [mine_cart_tipped](furnishings/mine_cart_tipped/lineup.png)
- [mine_lantern_post](furnishings/mine_lantern_post/lineup.png)
- [mine_lantern_post_glow](furnishings/mine_lantern_post_glow/lineup.png)
- [mine_lantern_wall](furnishings/mine_lantern_wall/lineup.png)
- [mine_lantern_wall_glow](furnishings/mine_lantern_wall_glow/lineup.png)
- [mine_shaft](furnishings/mine_shaft/lineup.png)
- [ore_pile_crystal](furnishings/ore_pile_crystal/lineup.png)
- [ore_pile_large](furnishings/ore_pile_large/lineup.png)
- [ore_pile_small](furnishings/ore_pile_small/lineup.png)
- [ore_vein_a](furnishings/ore_vein_a/lineup.png)
- [ore_vein_b](furnishings/ore_vein_b/lineup.png)
- [ore_vein_crystal](furnishings/ore_vein_crystal/lineup.png)
- [ore_vein_crystal_seam](furnishings/ore_vein_crystal_seam/lineup.png)
- [pendulum_blade](furnishings/pendulum_blade/lineup.png)
- [pendulum_rod](furnishings/pendulum_rod/lineup.png)
- [pickaxe_loose](furnishings/pickaxe_loose/lineup.png)
- [pipe_outlet](furnishings/pipe_outlet/lineup.png)
- [pipe_run](furnishings/pipe_run/lineup.png)
- [pot_rack](furnishings/pot_rack/lineup.png)
- [pressure_plate_frame](furnishings/pressure_plate_frame/lineup.png)
- [rail_track_curve](furnishings/rail_track_curve/lineup.png)
- [rail_track_end](furnishings/rail_track_end/lineup.png)
- [rail_track_straight](furnishings/rail_track_straight/lineup.png)
- [rat_king_heap](furnishings/rat_king_heap/lineup.png)
- [reliquary](furnishings/reliquary/lineup.png)
- [sconce](furnishings/sconce/lineup.png)
- [shackles](furnishings/shackles/lineup.png)
- [shield_bend](furnishings/shield_bend/lineup.png)
- [shield_chevron](furnishings/shield_chevron/lineup.png)
- [shield_quartered](furnishings/shield_quartered/lineup.png)
- [sluice_gate](furnishings/sluice_gate/lineup.png)
- [stocks](furnishings/stocks/lineup.png)
- [tapestry_blue](furnishings/tapestry_blue/lineup.png)
- [tapestry_green](furnishings/tapestry_green/lineup.png)
- [tapestry_red](furnishings/tapestry_red/lineup.png)
- [throne](furnishings/throne/lineup.png)
- [timber_frame_cracked](furnishings/timber_frame_cracked/lineup.png)
- [timber_frame_intact](furnishings/timber_frame_intact/lineup.png)
- [tool_rack](furnishings/tool_rack/lineup.png)
- [torture_rack](furnishings/torture_rack/lineup.png)
- [valve](furnishings/valve/lineup.png)
- [weapon_rack](furnishings/weapon_rack/lineup.png)
- [winch](furnishings/winch/lineup.png)

### Jewelry

- [amulet_gold_emerald](jewelry/amulet_gold_emerald/lineup.png)
- [amulet_gold_ruby](jewelry/amulet_gold_ruby/lineup.png)
- [amulet_gold_sun_crest](jewelry/amulet_gold_sun_crest/lineup.png)
- [amulet_gold_topaz](jewelry/amulet_gold_topaz/lineup.png)
- [amulet_silver_amethyst](jewelry/amulet_silver_amethyst/lineup.png)
- [amulet_silver_onyx](jewelry/amulet_silver_onyx/lineup.png)
- [amulet_silver_runic_crest](jewelry/amulet_silver_runic_crest/lineup.png)
- [amulet_silver_sapphire](jewelry/amulet_silver_sapphire/lineup.png)
- [amulet_wood_coral](jewelry/amulet_wood_coral/lineup.png)
- [amulet_wood_druid_talisman](jewelry/amulet_wood_druid_talisman/lineup.png)
- [amulet_wood_jade](jewelry/amulet_wood_jade/lineup.png)
- [amulet_wood_peridot](jewelry/amulet_wood_peridot/lineup.png)
- [ring_gold_amethyst](jewelry/ring_gold_amethyst/lineup.png)
- [ring_gold_emerald](jewelry/ring_gold_emerald/lineup.png)
- [ring_gold_ruby](jewelry/ring_gold_ruby/lineup.png)
- [ring_gold_signet](jewelry/ring_gold_signet/lineup.png)
- [ring_silver_band](jewelry/ring_silver_band/lineup.png)
- [ring_silver_diamond](jewelry/ring_silver_diamond/lineup.png)
- [ring_silver_onyx](jewelry/ring_silver_onyx/lineup.png)
- [ring_silver_sapphire](jewelry/ring_silver_sapphire/lineup.png)
- [ring_wood_amber](jewelry/ring_wood_amber/lineup.png)
- [ring_wood_carved](jewelry/ring_wood_carved/lineup.png)
- [ring_wood_garnet](jewelry/ring_wood_garnet/lineup.png)
- [ring_wood_jade](jewelry/ring_wood_jade/lineup.png)

### Keys

- [key_arcane_crystal](keys/key_arcane_crystal/lineup.png)
- [key_bone_skull](keys/key_bone_skull/lineup.png)
- [key_bronze_ornate](keys/key_bronze_ornate/lineup.png)
- [key_gold_treasury](keys/key_gold_treasury/lineup.png)
- [key_iron_prison](keys/key_iron_prison/lineup.png)
- [key_silver_crypt](keys/key_silver_crypt/lineup.png)

### Potions

- [potion_large_cobalt](potions/potion_large_cobalt/lineup.png)
- [potion_large_coral](potions/potion_large_coral/lineup.png)
- [potion_large_crimson](potions/potion_large_crimson/lineup.png)
- [potion_large_emerald](potions/potion_large_emerald/lineup.png)
- [potion_large_gold](potions/potion_large_gold/lineup.png)
- [potion_large_lime](potions/potion_large_lime/lineup.png)
- [potion_large_magenta](potions/potion_large_magenta/lineup.png)
- [potion_large_obsidian](potions/potion_large_obsidian/lineup.png)
- [potion_large_orange](potions/potion_large_orange/lineup.png)
- [potion_large_purple](potions/potion_large_purple/lineup.png)
- [potion_large_silver](potions/potion_large_silver/lineup.png)
- [potion_large_teal](potions/potion_large_teal/lineup.png)
- [potion_medium_cobalt](potions/potion_medium_cobalt/lineup.png)
- [potion_medium_coral](potions/potion_medium_coral/lineup.png)
- [potion_medium_crimson](potions/potion_medium_crimson/lineup.png)
- [potion_medium_emerald](potions/potion_medium_emerald/lineup.png)
- [potion_medium_gold](potions/potion_medium_gold/lineup.png)
- [potion_medium_lime](potions/potion_medium_lime/lineup.png)
- [potion_medium_magenta](potions/potion_medium_magenta/lineup.png)
- [potion_medium_obsidian](potions/potion_medium_obsidian/lineup.png)
- [potion_medium_orange](potions/potion_medium_orange/lineup.png)
- [potion_medium_purple](potions/potion_medium_purple/lineup.png)
- [potion_medium_silver](potions/potion_medium_silver/lineup.png)
- [potion_medium_teal](potions/potion_medium_teal/lineup.png)
- [potion_small_cobalt](potions/potion_small_cobalt/lineup.png)
- [potion_small_coral](potions/potion_small_coral/lineup.png)
- [potion_small_crimson](potions/potion_small_crimson/lineup.png)
- [potion_small_emerald](potions/potion_small_emerald/lineup.png)
- [potion_small_gold](potions/potion_small_gold/lineup.png)
- [potion_small_lime](potions/potion_small_lime/lineup.png)
- [potion_small_magenta](potions/potion_small_magenta/lineup.png)
- [potion_small_obsidian](potions/potion_small_obsidian/lineup.png)
- [potion_small_orange](potions/potion_small_orange/lineup.png)
- [potion_small_purple](potions/potion_small_purple/lineup.png)
- [potion_small_silver](potions/potion_small_silver/lineup.png)
- [potion_small_teal](potions/potion_small_teal/lineup.png)

### Scrolls

- [scroll_cobalt_raidho](scrolls/scroll_cobalt_raidho/lineup.png)
- [scroll_coral_sowilo](scrolls/scroll_coral_sowilo/lineup.png)
- [scroll_crimson_othala](scrolls/scroll_crimson_othala/lineup.png)
- [scroll_emerald_fehu](scrolls/scroll_emerald_fehu/lineup.png)
- [scroll_gold_algiz](scrolls/scroll_gold_algiz/lineup.png)
- [scroll_lime_hagalaz](scrolls/scroll_lime_hagalaz/lineup.png)
- [scroll_magenta_berkano](scrolls/scroll_magenta_berkano/lineup.png)
- [scroll_obsidian_tiwaz](scrolls/scroll_obsidian_tiwaz/lineup.png)
- [scroll_orange_thurisaz](scrolls/scroll_orange_thurisaz/lineup.png)
- [scroll_purple_dagaz](scrolls/scroll_purple_dagaz/lineup.png)
- [scroll_silver_ingwaz](scrolls/scroll_silver_ingwaz/lineup.png)
- [scroll_teal_eihwaz](scrolls/scroll_teal_eihwaz/lineup.png)

### Shields

- [shield_aegis_gold](shields/shield_aegis_gold/lineup.png)
- [shield_buckler_spiked](shields/shield_buckler_spiked/lineup.png)
- [shield_heater_iron](shields/shield_heater_iron/lineup.png)
- [shield_heroic_quarters](shields/shield_heroic_quarters/lineup.png)
- [shield_heroic_sun](shields/shield_heroic_sun/lineup.png)
- [shield_iron_tower](shields/shield_iron_tower/lineup.png)
- [shield_kite_crusader](shields/shield_kite_crusader/lineup.png)
- [shield_round_wood](shields/shield_round_wood/lineup.png)
- [shield_royal_crown](shields/shield_royal_crown/lineup.png)
- [shield_royal_lily](shields/shield_royal_lily/lineup.png)
- [shield_scutum_wood](shields/shield_scutum_wood/lineup.png)
- [shield_wood_simple](shields/shield_wood_simple/lineup.png)

### Tools

- [tool_bell_silver](tools/tool_bell_silver/lineup.png)
- [tool_candelabrum](tools/tool_candelabrum/lineup.png)
- [tool_candle_tallow](tools/tool_candle_tallow/lineup.png)
- [tool_grappling_hook](tools/tool_grappling_hook/lineup.png)
- [tool_horn_bugle](tools/tool_horn_bugle/lineup.png)
- [tool_lamp_oil](tools/tool_lamp_oil/lineup.png)
- [tool_lantern_brass](tools/tool_lantern_brass/lineup.png)
- [tool_lockpick_set](tools/tool_lockpick_set/lineup.png)
- [tool_mirror_hand](tools/tool_mirror_hand/lineup.png)
- [tool_pickaxe_dwarven](tools/tool_pickaxe_dwarven/lineup.png)
- [tool_torch_iron](tools/tool_torch_iron/lineup.png)
- [tool_torch_wooden](tools/tool_torch_wooden/lineup.png)

### Weapons

- [axe_bearded](weapons/axe_bearded/lineup.png)
- [axe_executioner](weapons/axe_executioner/lineup.png)
- [battleaxe_gilded](weapons/battleaxe_gilded/lineup.png)
- [battleaxe_iron](weapons/battleaxe_iron/lineup.png)
- [broadsword_steel](weapons/broadsword_steel/lineup.png)
- [claymore_iron](weapons/claymore_iron/lineup.png)
- [club_steel](weapons/club_steel/lineup.png)
- [club_wood_old](weapons/club_wood_old/lineup.png)
- [crossbow_gilded](weapons/crossbow_gilded/lineup.png)
- [dagger_dirk](weapons/dagger_dirk/lineup.png)
- [dagger_fang](weapons/dagger_fang/lineup.png)
- [dagger_short](weapons/dagger_short/lineup.png)
- [greatblade_curved](weapons/greatblade_curved/lineup.png)
- [greatsword_hellfire](weapons/greatsword_hellfire/lineup.png)
- [greatsword_steel](weapons/greatsword_steel/lineup.png)
- [greatsword_winged](weapons/greatsword_winged/lineup.png)
- [greatsword_wooden](weapons/greatsword_wooden/lineup.png)
- [halberd_steel](weapons/halberd_steel/lineup.png)
- [hammer_mallet](weapons/hammer_mallet/lineup.png)
- [longblade_crescent](weapons/longblade_crescent/lineup.png)
- [mace_gilded](weapons/mace_gilded/lineup.png)
- [morning_star_iron](weapons/morning_star_iron/lineup.png)
- [rapier_steel](weapons/rapier_steel/lineup.png)
- [saber_steel](weapons/saber_steel/lineup.png)
- [scythe_iron](weapons/scythe_iron/lineup.png)
- [spear_steel](weapons/spear_steel/lineup.png)
- [staff_archmage](weapons/staff_archmage/lineup.png)
- [staff_bone](weapons/staff_bone/lineup.png)
- [staff_crooked](weapons/staff_crooked/lineup.png)
- [staff_emerald](weapons/staff_emerald/lineup.png)
- [staff_horned](weapons/staff_horned/lineup.png)
- [staff_iron](weapons/staff_iron/lineup.png)
- [staff_kobold](weapons/staff_kobold/lineup.png)
- [sword_flame](weapons/sword_flame/lineup.png)
- [sword_frost](weapons/sword_frost/lineup.png)
- [sword_knight](weapons/sword_knight/lineup.png)
- [sword_sunblade](weapons/sword_sunblade/lineup.png)
- [trident_storm](weapons/trident_storm/lineup.png)
- [wand_bone](weapons/wand_bone/lineup.png)
- [wand_carved](weapons/wand_carved/lineup.png)
- [wand_celestial](weapons/wand_celestial/lineup.png)
- [wand_crooked](weapons/wand_crooked/lineup.png)
- [wand_iron](weapons/wand_iron/lineup.png)
- [wand_ruby](weapons/wand_ruby/lineup.png)
- [warhammer_sledge](weapons/warhammer_sledge/lineup.png)
- [warhammer_spiked](weapons/warhammer_spiked/lineup.png)
- [warhammer_stone](weapons/warhammer_stone/lineup.png)
