# Item Catalog

The [helmet](helmets.md) and [body armor](armor.md) galleries show equipment on heroes by tier, up close and from the gameplay angle. The [Unique sets](uniques.md) have a page of their own.

Pictures of every weapon and shield definition, by tier, beside the [monster catalog](../monster-catalog/README.md). The [gameplay item catalog](../item-catalog.md) maps all definitions, families and rules; stats live in each linked `.tres`. Renders come from each item's world model (the one shown in the inventory and dropped in the world) through `asset-studio/godot/render_item_catalog.gd` (see the `assets` skill); the Studio shields without a render here link to their [Asset Studio lineup](../../asset-studio/catalogs/items/README.md#shields).

`Tier` is the base item's rung (1–5), which fences the depths it drops at; the quality an instance rolls (Poor to Rare) is separate (see [stats and itemization](../stats-and-itemization.md#equipment-quality-affixes-and-enchantment)). Wands and staves are spell weapons: each drop rolls its spell (see [spell weapons](../weapon-attack-system.md#spell-weapons-wands-and-staves)). The four elemental-looking weapons deal physical damage. Quick and Slow mark a base's [speed grade](../balance-model.md#gear): it attacks more or less often than its kind, with proportionally lighter or heavier hits. A tier variant keeps its base's grade and usually its model, name and picture too; some melee ones have a model and name of their own.

## Weapons

### Tier 1

| | Weapon | Hands | Notes |
|---|---|---|---|
| ![Axe](./axe.png) | [Axe](../../scenes/items/weapons/axe.tres) | 1H | |
| ![Battle Axe](./battleaxe_starter.png) | [Battle Axe](../../scenes/items/weapons/battleaxe_starter.tres) | 2H | |
| ![Crooked Staff](./staff_crooked.png) | [Crooked Staff](../../scenes/items/weapons/staff/staff_crooked.tres) | 2H | Spell staff |
| ![Crooked Wand](./wand_crooked.png) | [Crooked Wand](../../scenes/items/weapons/wand/wand_crooked.tres) | 1H | Spell wand |
| ![Crossbow](./crossbow.png) | [Crossbow](../../scenes/items/weapons/crossbow.tres) | 2H | Crossbow |
| ![Dagger](./dagger.png) | [Dagger](../../scenes/items/weapons/dagger.tres) | 1H | |
| ![Hunting Spear](./spear_steel_t1.png) | [Hunting Spear](../../scenes/items/weapons/polearm/spear_steel_t1.tres) | 2H | Quick |
| ![Iron Sledge](./warhammer_sledge_t1.png) | [Iron Sledge](../../scenes/items/weapons/warhammer/warhammer_sledge_t1.tres) | 2H | |
| ![Short Steel Dagger](./dagger_short.png) | [Short Steel Dagger](../../scenes/items/weapons/dagger/dagger_short.tres) | 1H | Quick |
| ![Shortsword](./shortsword.png) | [Shortsword](../../scenes/items/weapons/shortsword.tres) | 1H | Quick |
| ![Sickle](./sword_sickle.png) | [Sickle](../../scenes/items/weapons/sword/sword_sickle.tres) | 1H | Quick |
| ![Spiked Crossbow](./crossbow_spiked.png) | [Spiked Crossbow](../../scenes/items/weapons/crossbow_spiked_t1.tres) | 2H | Crossbow |
| ![Staff](./staff.png) | [Staff](../../scenes/items/weapons/staff.tres) | 2H | Spell staff |
| ![Sword](./sword.png) | [Sword](../../scenes/items/weapons/sword.tres) | 1H | |
| ![Wand](./wand.png) | [Wand](../../scenes/items/weapons/wand.tres) | 1H | Spell wand |
| ![Woodcutter's Axe](./axe_old.png) | [Woodcutter's Axe](../../scenes/items/weapons/axe_old.tres) | 1H | |
| ![Wooden Club](./club_wood_old.png) | [Wooden Club](../../scenes/items/weapons/club/club_wood_old.tres) | 1H | |
| ![Wooden Cudgel Mallet](./hammer_mallet.png) | [Wooden Cudgel Mallet](../../scenes/items/weapons/hammer/hammer_mallet.tres) | 1H | |
| ![Wooden Practice Greatsword](./greatsword_wooden.png) | [Wooden Practice Greatsword](../../scenes/items/weapons/greatsword/greatsword_wooden.tres) | 2H | |

### Tier 2

| | Weapon | Hands | Notes |
|---|---|---|---|
| ![Ash Staff](./staff_ash.png) | [Ash Staff](../../scenes/items/weapons/staff_ash.tres) | 2H | Spell staff |
| ![Butcher's Cleaver](./axe_cleaver.png) | [Butcher's Cleaver](../../scenes/items/weapons/axe/axe_cleaver.tres) | 1H | Quick |
| ![Curved Greatblade](./greatblade_curved.png) | [Curved Greatblade](../../scenes/items/weapons/greatsword/greatblade_curved_t2.tres) | 2H | Quick |
| ![Hammer](./hammer.png) | [Hammer](../../scenes/items/weapons/hammer.tres) | 1H | |
| ![Heavy Sledge](./warhammer_sledge.png) | [Heavy Sledge](../../scenes/items/weapons/warhammer/warhammer_sledge.tres) | 2H | |
| ![Iron Claymore](./claymore_iron.png) | [Iron Claymore](../../scenes/items/weapons/greatsword/claymore_iron.tres) | 2H | |
| ![Iron Cleaver Greataxe](./battleaxe_iron.png) | [Iron Cleaver Greataxe](../../scenes/items/weapons/battleaxe/battleaxe_iron.tres) | 2H | |
| ![Iron Staff](./staff_iron.png) | [Iron Staff](../../scenes/items/weapons/staff/staff_iron.tres) | 2H | Spell staff |
| ![Iron Wand](./wand_iron.png) | [Iron Wand](../../scenes/items/weapons/wand/wand_iron.tres) | 1H | Spell wand |
| ![Jawbone Club](./club_jawbone.png) | [Jawbone Club](../../scenes/items/weapons/club/club_jawbone.tres) | 1H | Quick |
| ![Longsword](./longsword.png) | [Longsword](../../scenes/items/weapons/longsword.tres) | 1H | Slow |
| ![Saber](./saber_skeleton.png) | [Saber](../../scenes/items/weapons/saber_skeleton.tres) | 1H | Quick |
| ![Skeleton Staff](./staff_skeleton.png) | [Skeleton Staff](../../scenes/items/weapons/staff_skeleton.tres) | 2H | Spell staff |
| ![Spiked Crossbow](./crossbow_spiked.png) | [Spiked Crossbow](../../scenes/items/weapons/crossbow_spiked.tres) | 2H | Crossbow |
| ![Steel Cudgel](./club_steel.png) | [Steel Cudgel](../../scenes/items/weapons/club/club_steel.tres) | 1H | Quick |
| ![Steel Rapier](./rapier_steel.png) | [Steel Rapier](../../scenes/items/weapons/sword/rapier_steel.tres) | 1H | Quick |
| ![Steel Saber](./saber_steel.png) | [Steel Saber](../../scenes/items/weapons/sword/saber_steel.tres) | 1H | Quick |
| ![Steel Spear](./spear_steel.png) | [Steel Spear](../../scenes/items/weapons/polearm/spear_steel.tres) | 2H | Quick |
| ![Stiletto](./stiletto.png) | [Stiletto](../../scenes/items/weapons/stiletto.tres) | 1H | Quick |
| ![War Axe](./war_axe.png) | [War Axe](../../scenes/items/weapons/war_axe.tres) | 1H | Slow |

### Tier 3

| | Weapon | Hands | Notes |
|---|---|---|---|
| ![Anvil Maul](./warhammer_anvil.png) | [Anvil Maul](../../scenes/items/weapons/warhammer/warhammer_anvil.tres) | 2H | Slow |
| ![Battle Hammer](./battle_hammer.png) | [Battle Hammer](../../scenes/items/weapons/battle_hammer.tres) | 1H | Slow |
| ![Bearded Viking Axe](./axe_bearded.png) | [Bearded Viking Axe](../../scenes/items/weapons/axe/axe_bearded.tres) | 1H | |
| ![Bone Staff](./staff_bone.png) | [Bone Staff](../../scenes/items/weapons/staff/staff_bone.tres) | 2H | Spell staff |
| ![Bone Wand](./wand_bone.png) | [Bone Wand](../../scenes/items/weapons/wand/wand_bone.tres) | 1H | Spell wand |
| ![Broadsword](./broadsword.png) | [Broadsword](../../scenes/items/weapons/broadsword.tres) | 2H | |
| ![Coral Trident](./trident_coral.png) | [Coral Trident](../../scenes/items/weapons/polearm/trident_coral.tres) | 2H | Quick |
| ![Crescent Longblade](./longblade_crescent.png) | [Crescent Longblade](../../scenes/items/weapons/greatsword/longblade_crescent.tres) | 2H | Quick |
| ![Double Axe](./double_axe.png) | [Double Axe](../../scenes/items/weapons/double_axe.tres) | 2H | Slow |
| ![Emerald Crescent Staff](./staff_emerald.png) | [Emerald Crescent Staff](../../scenes/items/weapons/staff/staff_emerald.tres) | 2H | Spell staff |
| ![Executioner's Hatchet](./axe_executioner_t3.png) | [Executioner's Hatchet](../../scenes/items/weapons/axe/axe_executioner_t3.tres) | 1H | Slow |
| ![Falchion](./sword_falchion.png) | [Falchion](../../scenes/items/weapons/sword/sword_falchion.tres) | 1H | Slow |
| ![Heavy Crossbow](./crossbow_heavy.png) | [Heavy Crossbow](../../scenes/items/weapons/crossbow_heavy.tres) | 2H | Crossbow, Slow |
| ![Heavy Hunting Dirk](./dagger_dirk.png) | [Heavy Hunting Dirk](../../scenes/items/weapons/dagger/dagger_dirk.tres) | 1H | Slow |
| ![Iron Morning Star](./morning_star_iron.png) | [Iron Morning Star](../../scenes/items/weapons/mace/morning_star_iron.tres) | 1H | Slow |
| ![Iron War Scythe](./scythe_iron.png) | [Iron War Scythe](../../scenes/items/weapons/polearm/scythe_iron.tres) | 2H | Slow |
| ![Knightly Broadblade](./sword_knight.png) | [Knightly Broadblade](../../scenes/items/weapons/sword/sword_knight.tres) | 1H | Slow |
| ![Large Crossbow](./crossbow_2handed.png) | [Large Crossbow](../../scenes/items/weapons/crossbow_2handed.tres) | 2H | Crossbow, Slow |
| ![Ruby Scepter Wand](./wand_ruby.png) | [Ruby Scepter Wand](../../scenes/items/weapons/wand/wand_ruby.tres) | 1H | Spell wand |
| ![Sai](./dagger_sai.png) | [Sai](../../scenes/items/weapons/dagger/dagger_sai.tres) | 1H | Quick |
| ![Skeleton Battle Axe](./battleaxe_skeleton.png) | [Skeleton Battle Axe](../../scenes/items/weapons/battleaxe_skeleton.tres) | 2H | |
| ![Spiked Maul](./warhammer_spiked.png) | [Spiked Maul](../../scenes/items/weapons/warhammer/warhammer_spiked.tres) | 2H | |
| ![Steel Battle Axe](./battleaxe_steel.png) | [Steel Battle Axe](../../scenes/items/weapons/battleaxe_steel.tres) | 2H | |
| ![Steel Broadsword](./broadsword_steel.png) | [Steel Broadsword](../../scenes/items/weapons/greatsword/broadsword_steel.tres) | 2H | |
| ![Steel Halberd](./halberd_steel.png) | [Steel Halberd](../../scenes/items/weapons/polearm/halberd_steel.tres) | 2H | |
| ![War Pick](./axe_war_pick.png) | [War Pick](../../scenes/items/weapons/axe/axe_war_pick.tres) | 1H | Slow |
| ![Winged Spear](./spear_steel_t3.png) | [Winged Spear](../../scenes/items/weapons/polearm/spear_steel_t3.tres) | 2H | Quick |

### Tier 4

| | Weapon | Hands | Notes |
|---|---|---|---|
| ![Arbalest](./arbalest.png) | [Arbalest](../../scenes/items/weapons/arbalest.tres) | 2H | Crossbow, Slow |
| ![Assassin's Dagger](./dagger_assassin.png) | [Assassin's Dagger](../../scenes/items/weapons/dagger_assassin.tres) | 1H | Quick |
| ![Crystal Mace](./mace_crystal.png) | [Crystal Mace](../../scenes/items/weapons/mace/mace_crystal.tres) | 1H | |
| ![Flamberge](./greatsword_flamberge.png) | [Flamberge](../../scenes/items/weapons/greatsword/greatsword_flamberge.tres) | 2H | Slow |
| ![Frost Blade](./sword_frost.png) | [Frost Blade](../../scenes/items/weapons/sword/sword_frost.tres) | 1H | Ice look |
| ![Gilded Greatblade](./greatblade_curved.png) | [Gilded Greatblade](../../scenes/items/weapons/greatsword/greatblade_curved.tres) | 2H | Quick |
| ![Gilded Partisan](./partisan_gilded.png) | [Gilded Partisan](../../scenes/items/weapons/polearm/partisan_gilded.tres) | 2H | |
| ![Great Axe](./great_axe.png) | [Great Axe](../../scenes/items/weapons/great_axe.tres) | 2H | Slow |
| ![Horned Staff](./staff_horned.png) | [Horned Staff](../../scenes/items/weapons/staff/staff_horned.tres) | 2H | Spell staff |
| ![Officer's Saber](./saber_steel_t4.png) | [Officer's Saber](../../scenes/items/weapons/sword/saber_steel_t4.tres) | 1H | Quick |
| ![Royal Axe](./axe_royal.png) | [Royal Axe](../../scenes/items/weapons/axe_royal.tres) | 1H | |
| ![Royal Broadsword](./broadsword_royal.png) | [Royal Broadsword](../../scenes/items/weapons/broadsword_royal.tres) | 2H | |
| ![Royal Hammer](./hammer_royal.png) | [Royal Hammer](../../scenes/items/weapons/hammer_royal.tres) | 1H | |
| ![Royal Sword](./sword_royal.png) | [Royal Sword](../../scenes/items/weapons/sword_royal.tres) | 1H | |
| ![Rune Staff](./staff_rune.png) | [Rune Staff](../../scenes/items/weapons/staff_rune.tres) | 2H | Spell staff |
| ![Scholar's Wand](./wand_carved.png) | [Scholar's Wand](../../scenes/items/weapons/wand/wand_carved.tres) | 1H | Spell wand |
| ![Silver Stiletto](./stiletto_t4.png) | [Silver Stiletto](../../scenes/items/weapons/stiletto_t4.tres) | 1H | Quick |
| ![Sparking Trident](./trident_storm_t4.png) | [Sparking Trident](../../scenes/items/weapons/polearm/trident_storm_t4.tres) | 2H | |
| ![Spiked Cudgel](./club_steel_t4.png) | [Spiked Cudgel](../../scenes/items/weapons/club/club_steel_t4.tres) | 1H | Quick |
| ![Steel Greatsword](./greatsword_steel.png) | [Steel Greatsword](../../scenes/items/weapons/greatsword/greatsword_steel.tres) | 2H | |
| ![Stone Maul](./warhammer_stone.png) | [Stone Maul](../../scenes/items/weapons/warhammer/warhammer_stone.tres) | 2H | Slow, Earth look |
| ![Warhammer](./warhammer.png) | [Warhammer](../../scenes/items/weapons/warhammer.tres) | 2H | |

### Tier 5

| | Weapon | Hands | Notes |
|---|---|---|---|
| ![Archmage Astral Staff](./staff_archmage.png) | [Archmage Astral Staff](../../scenes/items/weapons/staff/staff_archmage.tres) | 2H | Spell staff |
| ![Celestial Golden Wand](./wand_celestial.png) | [Celestial Golden Wand](../../scenes/items/weapons/wand/wand_celestial.tres) | 1H | Spell wand |
| ![Executioner's Gilded Hatchet](./axe_executioner.png) | [Executioner's Gilded Hatchet](../../scenes/items/weapons/axe/axe_executioner.tres) | 1H | Slow |
| ![Flame Sword](./sword_flame.png) | [Flame Sword](../../scenes/items/weapons/sword/sword_flame.tres) | 1H | Fire look |
| ![Gilded Hunting Dirk](./dagger_dirk_t5.png) | [Gilded Hunting Dirk](../../scenes/items/weapons/dagger/dagger_dirk_t5.tres) | 1H | Slow |
| ![Gilded Paladin Mace](./mace_gilded.png) | [Gilded Paladin Mace](../../scenes/items/weapons/mace/mace_gilded.tres) | 1H | |
| ![Gilded Runic Battleaxe](./battleaxe_gilded.png) | [Gilded Runic Battleaxe](../../scenes/items/weapons/battleaxe/battleaxe_gilded.tres) | 2H | |
| ![Gilded Siege Arbalest](./crossbow_gilded.png) | [Gilded Siege Arbalest](../../scenes/items/weapons/crossbow/crossbow_gilded.tres) | 2H | Crossbow, Slow |
| ![Gilded Sunblade](./sword_sunblade.png) | [Gilded Sunblade](../../scenes/items/weapons/sword/sword_sunblade.tres) | 1H | |
| ![Gilded Warhammer](./warhammer_gold.png) | [Gilded Warhammer](../../scenes/items/weapons/warhammer_gold.tres) | 2H | |
| ![Moon Glaive](./glaive_moon.png) | [Moon Glaive](../../scenes/items/weapons/polearm/glaive_moon.tres) | 2H | Quick |
| ![Obsidian Fang Dagger](./dagger_fang.png) | [Obsidian Fang Dagger](../../scenes/items/weapons/dagger/dagger_fang.tres) | 1H | |
| ![Royal Double Axe](./double_axe_royal.png) | [Royal Double Axe](../../scenes/items/weapons/double_axe_royal.tres) | 2H | Slow |
| ![Storm Trident](./trident_storm.png) | [Storm Trident](../../scenes/items/weapons/polearm/trident_storm.tres) | 2H | Lightning look |
| ![Winged Greatsword](./greatsword_winged.png) | [Winged Greatsword](../../scenes/items/weapons/greatsword/greatsword_winged.tres) | 2H | |

## Shields

### Tier 1

| | Shield |
|---|---|
| ![Round Shield](./shield_round_blue.png) | [Round Shield](../../scenes/items/armor/shield/shield_round_blue.tres) |
| ![Round Shield](./shield_round.png) | [Round Shield](../../scenes/items/armor/shield/shield_round.tres) |
| ![Round Shield](./shield_round_old.png) | [Round Shield](../../scenes/items/armor/shield/shield_round_old.tres) |
| ![Round Shield](./shield_round_red.png) | [Round Shield](../../scenes/items/armor/shield/shield_round_red.tres) |
| [lineup](../../asset-studio/catalogs/items/shields/shield_round_wood/lineup.png) | [Round Wooden Shield](../../scenes/items/armor/shield/shield_round_wood.tres) |
| ![Shield](./shield_badge.png) | [Shield](../../scenes/items/armor/shield/shield_badge.tres) |
| ![Shield](./shield_badge_color.png) | [Shield](../../scenes/items/armor/shield/shield_badge_color.tres) |
| [lineup](../../asset-studio/catalogs/items/shields/shield_wood_simple/lineup.png) | [Simple Wooden Shield](../../scenes/items/armor/shield/shield_wood_simple.tres) |
| ![Wooden Shield](./shield_wooden.png) | [Wooden Shield](../../scenes/items/armor/shield/shield_wooden.tres) |

### Tier 2

| | Shield |
|---|---|
| ![Skull Shield](./shield_large_skull.png) | [Skull Shield](../../scenes/items/armor/shield/shield_large_skull.tres) |
| [lineup](../../asset-studio/catalogs/items/shields/shield_buckler_spiked/lineup.png) | [Spiked Iron Buckler](../../scenes/items/armor/shield/shield_buckler_spiked.tres) |
| ![Spiked Shield](./shield_badge_spikes.png) | [Spiked Shield](../../scenes/items/armor/shield/shield_badge_spikes.tres) |
| ![Spiked Shield](./shield_badge_spikes_red.png) | [Spiked Shield](../../scenes/items/armor/shield/shield_badge_spikes_red.tres) |
| ![Spiked Shield](./shield_large_spikes.png) | [Spiked Shield](../../scenes/items/armor/shield/shield_large_spikes.tres) |
| ![Square Shield](./shield_square.png) | [Square Shield](../../scenes/items/armor/shield/shield_square.tres) |
| ![Square Shield](./shield_square_red.png) | [Square Shield](../../scenes/items/armor/shield/shield_square_red.tres) |
| [lineup](../../asset-studio/catalogs/items/shields/shield_scutum_wood/lineup.png) | [Wooden Guard Scutum](../../scenes/items/armor/shield/shield_scutum_wood.tres) |

### Tier 3

| | Shield |
|---|---|
| [lineup](../../asset-studio/catalogs/items/shields/shield_iron_tower/lineup.png) | [Iron Tower Shield](../../scenes/items/armor/shield/shield_iron_tower.tres) |
| [lineup](../../asset-studio/catalogs/items/shields/shield_heater_iron/lineup.png) | [Iron-Strapped Heater Shield](../../scenes/items/armor/shield/shield_heater_iron.tres) |
| [lineup](../../asset-studio/catalogs/items/shields/shield_heroic_quarters/lineup.png) | [Quartered Heroic Shield](../../scenes/items/armor/shield/shield_heroic_quarters.tres) |
| ![Reinforced Shield](./shield_reinforced.png) | [Reinforced Shield](../../scenes/items/armor/shield/shield_reinforced.tres) |

### Tier 4

| | Shield |
|---|---|
| [lineup](../../asset-studio/catalogs/items/shields/shield_kite_crusader/lineup.png) | [Crimson Kite Shield](../../scenes/items/armor/shield/shield_kite_crusader.tres) |
| [lineup](../../asset-studio/catalogs/items/shields/shield_heroic_sun/lineup.png) | [Heroic Sun Shield](../../scenes/items/armor/shield/shield_heroic_sun.tres) |
| [lineup](../../asset-studio/catalogs/items/shields/shield_royal_crown/lineup.png) | [Royal Crown Shield](../../scenes/items/armor/shield/shield_royal_crown.tres) |
| [lineup](../../asset-studio/catalogs/items/shields/shield_royal_lily/lineup.png) | [Royal Lily Shield](../../scenes/items/armor/shield/shield_royal_lily.tres) |
| ![Royal Shield](./shield_royal.png) | [Royal Shield](../../scenes/items/armor/shield/shield_royal.tres) |

### Tier 5

| | Shield |
|---|---|
| ![Dragonscale Shield](./shield_dragon_scale.png) | [Dragonscale Shield](../../scenes/items/armor/shield/shield_dragon_scale.tres) |
| [lineup](../../asset-studio/catalogs/items/shields/shield_aegis_gold/lineup.png) | [Gilded Aegis Bulwark](../../scenes/items/armor/shield/shield_aegis_gold.tres) |

## Potions, scrolls and jewelry

Potions, scrolls, rings and amulets carry a hidden identity, and their look is that identity's run appearance: a random potion color in the bottle size that sets its strength, one of the 12 rune scrolls, or a material-and-gem ring or amulet. They have no fixed image. See [item identification](../item-identification-system.md) for the disguises, the [gameplay catalog](../item-catalog.md#active-definitions) for the definitions, and the Asset Studio [potions](../../asset-studio/catalogs/items/potions.png), [scrolls](../../asset-studio/catalogs/items/scrolls.png) and [jewelry](../../asset-studio/catalogs/items/jewelry.png) for the appearances.

## Currency

| | Item | Notes |
|---|---|---|
| ![Gold](./gold.png) | [Gold](../../scenes/items/gold/gold.tres) | Stacks to 999; pile size grows with depth |
