# Color scheme

Status: decisions settled on 2026-12-06; slices 1 (the palette source), 2 (the combat read) and 3 (the elements) landed the same day. Statuses, text and the map keep their old colors. This plan gives every color that carries meaning in play one family, the way [item quality](../stats-and-itemization.md#equipment-quality-affixes-and-enchantment) already does (grey, white, green, blue, with orange held for Unique), lists where today's colors break that, and moves the values into one place. The look itself stays as the [user interface](../user-interface.md#visual-language) describes it: muted and see-through in play.

The audit covers the combat-roles branch (`claude/rogue-gauntlet-review-balance-6f045c`) with the [combat effects review](combat-effects-review.md) landed: one effect list, Vulnerable as the one damage bonus and its orange health fill, five damage types with Weak and Resisted contacts, the special bolts, and spell crystals whose badges an `ElementPalette` tints.

## Contexts

A color is read in one of these contexts. Within a context a family means one thing.

| Context | What draws there |
| --- | --- |
| **Floor** | Attack and spell warnings only (`AttackIndicatorComponent`, `ground_overlay.gdshader`). Nothing else draws a colored ring or patch on the floor. |
| **Overhead** | One actor's floating numbers and meters: damage numbers, nameplate health, poise and the Vulnerable fill. |
| **HUD** | Bars, slots, costs, the message feed and the run menu. |
| **Body** | Status and buff looks on an actor's surfaces, item-use bursts, the screen overlays that stand for the hero's own status. |
| **Element** | Spells, missiles, impacts, muzzle bursts, item auras, weapon glows and lights, elemental bolts, spell crystals. |
| **Item** | Quality colors on beams, slots and names; the badges of crystals, wands, staves and bolts; curse; key markers. |
| **Map** | The floor map and world markers (x-ray, interaction and key diamonds). |

The Floor, Overhead and Body contexts are read together in a fight, so they count as one glance: two meanings that ask for opposite answers must never share a hue there.

## Rules

1. **One meaning per family per context.** A new color picks an existing family by meaning; it never gets a fresh hue.
2. **Repeats across contexts are listed.** A hue may serve two contexts only when the shapes cannot be mistaken (a floor area, a number, a bar) and the meanings do not ask for opposite answers in one glance. The allowed repeats are listed below; anything else is a conflict.
3. **Elements own their family everywhere** the element shows: spell, missile, impact, muzzle, aura, glow light, elemental bolt, spell crystal and the look of its effect. In the HUD and run menu an element is a badge in its family's tint beside neutral text; no text, number or bar takes an element's color ([elemental damage and resistances](#elemental-damage-and-resistances)).
4. **A status takes its cause's family.** Burning is fire, frozen and chilled are water, poison and goo are venom, paralysis (the Vigil Eye's gaze) is arcane. Possession and Life Drain, the arcane spells, cast in arcane violet, and a possessed monster glows violet too: a tint over its own colors with a pulsing rim, apart from paralysis, which drains them to grey. A buff and a debuff of one family differ by finish: buffs are crisp plates or sheen, debuffs are coatings or drained color.
5. **Saturation is a family boundary too.** Earth is the only family allowed in the warm hues at low saturation; fire, Vulnerable and reward are saturated. Water never uses mana's saturated royal blue.
6. **Weapon feedback stays neutral.** Every swoosh is white-ish, an elemental weapon's too, so fights do not overload; a weapon's hit flash and non-elemental bolts use neutral, steel, harm or gold tones, never an element's hue. A spell's hit flashes in its element, as its impact does, and guard sparks are defense steel.
7. **Every color that asks for an action has a second cue** for color-blind players: size, a word, an icon, a rim or a pulse. Damage numbers (size, words) and item quality (names) already have one; the two warnings differ in lightness as well as hue, and the Vulnerable fill pulses.
8. **Exempt:** realm lighting, props and KayKit art, potion and scroll disguises (random per run and meaningless on purpose, including the rune ring that takes a scroll's glyph color), key materials, terrain on the map. They must not imitate a signal in a signal's shape, such as a colored disc or ring on the floor.

## Palette

Values are sRGB hex. *Keep* marks a value already in the game.

### Signals

| Family | Meaning | Values | Used by |
| --- | --- | --- | --- |
| Health red | hit points | fill `c8322b` *keep*, glow `ff2938`, deep `730005` *keep* | hero and enemy health fills, healing burst, health fountains, near-death vignette |
| Mana blue | mana and what costs it | fill `2f6fd6` *keep*, text `8fb8ff` *keep*, glow `2f6bff` | mana bar, costs, spell lines in item details, mana burst, mana fountains |
| Reward gold | value, progress, finds | UI `e9c06a` *keep*, glow `ffcf40` *keep*, text `ffd133` *keep*, burst `ffba3d` *keep*, interact `f2ad24` *keep* | XP bar, level-up, gold, critical numbers, gear bonuses, loot and interact markers, the discovery pulse, reward lines in the feed |
| Vulnerable orange | a hit lands harder: the target is Vulnerable (struck from behind or unaware, marked, stunned or staggered) or Weak to the element | text `ff8c33` *keep*, fill `e0761e` *keep*, glow `ff8019` | Vulnerable and Weak numbers, the Vulnerable fill, the strength potion's burst |
| Harm | refusal, loss, hostility | text `ff8f7a` *keep*, x-ray `ff5959` *keep*, flash `ff6b4d` *keep* | death title and `WarningLabel`, harmful and error feed lines, an unaffordable cost, an unavailable prompt, monster x-ray, hit flash |
| Defense steel | what armor, guard, poise or a resistance held | text `b3b8c7` *keep*, meter `d6d9e0`, sheen `b4bfcc` | blocked, absorbed, immune and Resisted numbers, the poise meter, iron skin |
| Evasion sky | a clean miss | text `99d1ff` *keep* | Dodge and Parry words |
| Neutral | plain information | number `fff7eb` *keep*, line `e2e8f0` *keep*, UI cream `f7ecd2` *keep*, swoosh `a6e6ff` *keep* (white-ish, a faint cool tint at most), slam swoosh `ebdbbd` *keep* | damage numbers, info lines, every weapon's swoosh and the 360° slam |

### Floor warnings

Two colors, like most action games, by whether a block holds. The most common warning is the calmest. Yellow and red differ in lightness as well as hue, so red-green color-blind players still tell them apart.

| Warning | Tiers | Answer | Value |
| --- | --- | --- | --- |
| Yellow (`warning_blockable`) | Normal | block, parry or dodge | `ffe14d` |
| Red (`warning_unblockable`) | Heavy, Unblockable | do not block: parry where the attack allows it, or dodge | `ff3b2e` |

Heavy and Unblockable differ only in the parry, which the player learns per monster rather than from a third color. A gaze (Medusa) is Unblockable too: turning away or breaking the eye line escapes it, and its eye glyph already tells it from a strike, so it takes the same red. The code keeps the three tiers for wind-up minimums and monster AI.

### Elements and materials

| Family | Hue band | Ramp, dark to light | Glow or light | Notes |
| --- | --- | --- | --- | --- |
| Fire | 0–50°, saturated, emissive | `ad0d0a` `f53808` `ff850f` `ffd13d` `fff5c7` *keep* | `ff590d` *keep* | |
| Water (frost, ice) | 195–218°, deep and saturated | `335285` *keep* `1a8ad6` `85bde6` `d1edfa` *keep* | `1a8ad6` | a deep blue, with ice's pale highlights; never teal, never mana's royal blue, the ice crystal's shadow included |
| Air (wind, storm) | 165–185°, light | `247075` `47b8bd` `8febe6` `dbfafa` *keep* (wind) | `b0f2e4`, lightning core `f2fffd` | close to white with a teal tint; storm clouds stay neutral slate |
| Earth (stone) | 25–42°, saturation ≤ 0.6, matte | `3d2a1a` `544230` `8a6a3f` `c9a46a` `e6d1a8` | `ffe0a8`, faint | no saturated emission |
| Arcane | 250–275° | `420fad` `942eff` `d9b8ff` | `732eff` *keep*, `b857ff` *keep* | highlights stay ≤ 275° |
| Venom (poison, acid, slime) | 75–105° | `428f29` `73c738` `b8f55c` *keep* | `99ff73` *keep* (screen) | |
| Curse | 280–300° | `7a0fad` `db57ff` *keep* (screen) | | aura and screen alike; text about a curse is harm text |
| Silk | neutral | `ccccc2` `f2f2e6` *keep* | | webbed |
| Statue | neutral grey | `5e5c58` `8c8a85` `c2c0ba` | | petrified |

Water and air part by value as well as hue: water is the one deep blue, air the one near-white teal, so they stay apart for every kind of color vision.

### Elemental damage and resistances

The [combat effects review](combat-effects-review.md#damage-types-and-resistances) gives hits five damage types: physical, met by armor, and fire, water (cold), air and earth, each met by its own resistance. Their colors:

| Damage | Look in the world | Badge tint | Its effect's look |
| --- | --- | --- | --- |
| Physical | the weapon and its neutral swoosh | none (white, the badge as drawn) | stagger and push show as the poise meter and the motion |
| Fire | fire family | `ff5a24` | burn: the burning look |
| Water | water family | `1a8ad6` | chill and freeze: the chilled and frozen looks |
| Air | air family | `b0f2e4` | push and stagger: no look of their own |
| Earth | earth family | `b8915a` | stagger: no look of its own |

- **Badges, not colored text.** A crystal, and the wand or staff holding it, shows its spell's badge (aimed, area or ward) drawn uncolored and tinted by the element, in the slot's corner, the hand panel and the item details (`EffectIconDisplay`). Elemental bolts follow the same rule (C33). Text keeps its role's color: values cream, gear bonuses gold, penalties harm, spell lines mana; the Gear tab's resistance lines name the element in words and need no color. As text every element would collide with a color that already means more: fire with Vulnerable orange and harm, water with evasion, mana and Rare, earth with the UI's gold and cream.
- **Tints are the family keys.** A badge, an elemental bolt's icon and fletching, and a crystal take their family's key. The `element_*` entries held pale placeholders (`ffbc79`, `9fd8ff`, `7fe3cf`, `d2a86a`) until slice 3, which lost what separates the families: on a slot, fire and earth read as the gold frame and as each other, and water as the mana cost printed beside the badge (C31). The keys stay apart from each other and from their neighbors: fire is redder than Vulnerable orange; water is deeper and greener than mana and Rare and far darker than the mana cost; air is the HUD's only near-white teal, cool against the cream of non-elemental bolt icons; earth is darker and browner than the UI's gold; arcane is the violet the missiles, teleport and paralysis already share, never green, which is Magic quality's. Every badged spell has an element, so no badge shows untinted white for air to be mistaken for.
- **Numbers keep their outcome colors.** A hit's element already shows on its impact and on the body it burns or chills; coloring numbers by element as well would overload the fight and break the outcome colors. The contact words follow the outcome, as `DamageNumber` already does: **Weak** in Vulnerable orange (the hit lands harder), **Resisted** in defense steel (the target's defense held, as a block does). A number takes its strongest outcome: critical, then defended (blocked, Resisted), then Vulnerable (any hit the +50% applied to, and Weak), then plain, so the word and the color always agree. Burn ticks stay plain.
- **Effects add no colors.** Burn and chill take fire and water; stagger and push have no color, so lightning and falling rock need none beyond their element's look.

### Statuses and bursts

| Look | Family | Now | Proposed |
| --- | --- | --- | --- |
| Burning | fire | `ff3303`→`ffcc33` | *keep* |
| Frozen, chilled | water | `388cb3`→`ccf7ff`; icy rim `bfe6ff` | *keep* |
| Goo-bound, poisoned, acid | venom | `428f29`→`bdf057`; screen `99ff73` | *keep* |
| Webbed | silk | `ccccc2`→`f2f2e6` | *keep* |
| Paralyzed | arcane | drain `7a6a99`, rim `b38cff` | *done* |
| Petrified | statue | stone skin's look `9e7d4c` | its own statue grey |
| Vulnerable (marked, stunned, staggered) | Vulnerable orange | bar fill `e0761e` | *keep*, plus a slow shimmer along the fill as its second cue |
| Cursed | curse | aura `b20940`/`ff477a`, screen `7a0fad`/`db57ff`, text `e05252` | aura `7a0fad`/`db57ff` like the screen; text stays harm, the name its quality color |
| Blinded, darkness | neutral | `9ea3b2` | *keep* |
| Invisible | neutral | veil `94c2d6` | *keep* |
| Iron skin | defense steel | `85b2e6` | `b4bfcc` with metallic sheen |
| Stone skin | earth | `9e7d4c` | *keep* |
| Strength potion's burst | Vulnerable orange | `ffa60e` | `ff8019`, the burst only |
| Level-up | reward | `ffba3d` | *keep* |
| Blessed | reward, pale | `ffd66e` | `fff0c2` |
| Healing | health | `ff0e1f` | `ff2938` |
| Mana | mana | `1f61ff` | `2f6bff` |
| Teleport | arcane | `4080ff` | `732eff` |

A family recolors a look where it already shows; it adds no display of its own. Strength shows only as the potion's burst, streaks rising around the hero for under a second, with no bar, aura or HUD change. Rage has no look today beyond the scroll's rune ring in its disguise color; if the [consumable feedback plan](consumable-feedback-plan.md) gives it one, it takes Vulnerable orange.

### Items

| Meaning | Value |
| --- | --- |
| Quality: Poor, Normal and Superior, Magic, Rare | `8f8f8f`, `dfe4ea`, `4caf50`, `3b82f6` *keep* (`quality_*`) |
| Unique (future) | orange, set when Unique lands; purple is never a quality, because arcane and curse own it |
| Cursed item | name keeps its quality color, with no curse color or icon; the curse shows as its aura and the Cursed line |
| Gold | reward glow `ffcf40` *keep* |
| Keys | material identities *keep*: bronze `bf591f`, gold `e6a61f`, silver `bfd9ff`, iron `596673`, bone `f2e6a6`, crystal `5966ff` |
| Bolt fletchings | fire → fire, frost → water `1a8ad6`, shock → air `b0f2e4`, seeker → arcane, piercing → steel `b4bfcc`, triple → neutral `e6dec7` *keep*, blast → soot `3a3430` |
| Badges | drawn uncolored; a spell's badge and an elemental bolt's icon take the element's key, every other bolt's icon stays cream |
| Spell crystals | the element's family (`spell_crystal.gdshader` ramps): ice `335285` `1a8ad6` `85bde6` `d1edfa`, the deep crystal; air `247075` `8febe6` `b0f2e4` `f2fffd`, the pale one; arcane `3d1f80` `942eff` `c299ff` `e6d6ff`; fire and earth keep theirs |

### Text

| Line | Color |
| --- | --- |
| Feed: info, item pickup, equipment | neutral `e2e8f0`; item names in their quality color |
| Feed: gold, experience, discovery | reward text `ffd133` |
| Feed: warning, error | harm text `ff8f7a` |
| Feed keywords | white *keep* |
| Item details: spell lines, Cursed and penalty lines, Uncursed, bonuses | mana text, harm text, `b3b3b3` *keep*, reward gold |

### Map and markers

| Marker | Color |
| --- | --- |
| Hero | mint `bdffe0` *keep*, the map's only mint |
| Stairs | pale blue `bde6ff` *keep* |
| Loot | reward `ffdb82` *keep* |
| Closed door | copper `ff9e6e` *keep* |
| Locked door | the required key's color, as the door's 3D diamond already shows |
| Lake, lava, floor, walls | terrain, exempt |
| X-ray | monsters harm `ff5959`, chests and doors interact amber `ffb84d` *keep* |

### Allowed repeats

| Hue | Contexts | Why it is safe |
| --- | --- | --- |
| Red | health (Overhead, HUD) and the red warning (Floor) | both are harm to life; a bar against a floor area |
| Yellow-gold | Normal warning (Floor) and critical numbers (Overhead) | a translucent floor shape against an outlined number |
| Orange | Vulnerable (Overhead, Body) and Unique (Item) | the item convention; never on the floor |
| Blue | mana (HUD, Body) and Rare (Item) | a bar or burst against a name or beam |
| Green | Magic (Item) and venom (Element, Body) | item names and beams against coatings and puddles; venom stays at 75–105°, Magic at 122° |
| Red-orange | fire (Element) and health, the red warning and Vulnerable | flames move, flicker and glow; the others are bars, numbers and floor shapes |
| Element badge tints | fire beside Vulnerable orange and harm text, water beside the mana cost, earth beside the UI's gold, air beside cream bolt icons | a badge's shape against text, apart in saturation or value; badges never color text |
| Pale cool white | the swoosh (weapon feedback) and air (Element) | an arc at the weapon against wind and lightning; the swoosh keeps its faint blue, air its teal |
| Gold | weapon hit bursts and parry sparks (weapon feedback), critical numbers and loot | a burst at the point of contact against a number or an item; all three mean something went well |
| Molten orange | earth's molten heat (risen stones' glowing bases, shattered ground's cracks, the dust cloud's glow), fire and lava | earth spells lean toward lava, and the lava realm shares that heat; the rock around it stays earth's matte brown |

## Current colors

Every color found carrying meaning, with its source. Values are hex; *→* marks a conflict number below. A source written as an entry name (`number_*`) is that entry of `PALETTE` in `asset-studio/godot/build_ui_theme.gd`.

| Area | Meaning: value | Source |
| --- | --- | --- |
| Damage numbers | damage `fff7eb`, critical `ffd133`, Vulnerable (every hit the bonus applied to) or Weak `ff8c33`, defended and Resisted `b3b8c7`, evaded `99d1ff` | `number_*`, `scenes/components/HurtBoxComponent.cs:182` |
| Bars | health `c8322b`, mana `2f6fd6`, thin bar (XP, cooldowns) gold `e9c06a`, enemy poise steel `d6d9e0`, default fill `c99a42`, Vulnerable fill `e0761e`, pulsing (`VulnerableHealthFill`) | `health_fill`, `mana_fill`, `poise_fill`, `vulnerable_fill`, the thin and default fills in `asset-studio/godot/build_ui_theme.gd`, `scenes/components/FloatingHealthBar.cs:43` |
| UI text | cream `f7ecd2`, muted `cdbb9a`, gold `e9c06a`, danger `ff8f7a` | `ui_cream`, `ui_gold`, `harm_text`, and `MUTED` in `asset-studio/godot/build_ui_theme.gd` |
| Costs and refusals | mana cost `8fb8ff`, mana shortfall `ff5959`, unavailable prompt `ff5959` →C21 | `mana_text`, `refusal` |
| Item details | cursed `e05252` →C21, uncursed `b3b3b3`, spell `8fb8ff` | `cursed_text`, `uncursed_text`, `mana_text` |
| Quality | Poor `8f8f8f`, Neutral `dfe4ea`, Magic `4caf50`, Rare `3b82f6`; gold loot `ffcf40` | `quality_*`, `loot_gold` |
| Feed | info `e2e8f0`, discovery `38bdf8` →C18, experience `c084fc` →C17, gold `facc15`, pickup `6ee7b7` and equipment `93c5fd` →C19, warning `fb923c` →C20, error `f87171` →C21 | `feed_*` |
| Warnings | blockable (Normal) `ffe14d`, unblockable (Heavy, Unblockable, gazes) `ff3b2e` | `warning_blockable`, `warning_unblockable` |
| Hit feedback | hit flash `ff6b4d`, swoosh `a6e6ff`, slam swoosh `ebdbbd` | `hit_flash`, `swoosh`, `swoosh_slam` |
| X-ray and markers | monster `ff5959`, chest and door `ffb84d`, interaction marker `f2ad24`, discovery pulse `ffc714` →C18 | `xray_hostile`, `scenes/props/door_xray.gdshader:19`, `scenes/effects/shaders/world_marker.gdshaderinc:9`, `scenes/effects/DiscoveryPulse.cs:15` |
| Map | floor, outline and shore cream, lake `3d85a3`, lava `eb571f`, closed door `ff9e6e`, lock `ffa86e` →C22, hero `bdffe0`, stairs `bde6ff`, loot `ffdb82` | `map_*` |
| Keys | bronze, gold, silver, iron, bone, crystal (see Items) | `scenes/items/keys/key/key_*.tres:16` |
| Fire | ramp `ad0d0a`…`fff5c7`, flame life `ffe05c`…`a60f14`, lights `ff590d`/`ff7014`, meteor `ff4c0d`, muzzle `ffdb38`/`ff2e05`, aura `ff610f`/`ffdb59` | `scenes/magic/fireball/toon_fire_ramp.tres:6`, `scenes/magic/fire/`, `scenes/effects/staff_muzzle_burst_fire.tscn:8`, `scenes/effects/world/item_aura/fire_aura.tscn:6` |
| Water | ramp `335285` `1a8ad6` `85bde6` `d1edfa`, lights `4cbfff`…`61c2ff`, missile light `1a8ad6`, muzzle `d1edfa`/`1a8ad6`, aura `1a8ad6`/`d1edfa` | `scenes/magic/water/toon_ice_ramp.tres:6`, `scenes/magic/missile/magic_missile_water.tscn:51`, `scenes/effects/staff_muzzle_burst_frost.tscn:8`, `scenes/effects/world/item_aura/water_aura.tscn:6` |
| Air | wind `247075`…`dbfafa`, missile on the wind ramp with spark life `f2fffc`→`47b8bd` and light `b0f2e3`, muzzle `f2fffc`/`8febe6`, aura `66f2e0`; storm ramp `172b2e` `45b5ad` `59e8de` `bffcf7`, lightning core `f2fffd`, mid `5cf0e6` and glow `42b0a8`, electric bursts `e6fffc`/`4fd1c7`, storm lights `4abfb8`…`66e3db`, storm mist slate `bddbd9`/`142629` with a teal glow | `scenes/magic/air/toon_storm_ramp.tres:6`, `scenes/magic/air/lightning.gdshaderinc:4`, `scenes/magic/air/`, `scenes/effects/world/item_aura/air_aura.tscn:6` |
| Earth | ramp `3d291a` `8a6b40` `c9a36b` `e6d1a8`, missile `c9a36b`/`8a6b40` and light `ffe0a8`, seismic wave `3d291a`→`5c452b` and area ring `735c38`/`998052` (both drawn overbright, peaking near `ffe0a8`), muzzle `c9a36b`/`544230`, stone `544230`, dust `a68561`, aura `c9a36b`/`e6d1a8`; the ring still draws on the floor →C6 | `scenes/magic/earth/toon_earth_ramp.tres:6`, `scenes/magic/earth/area_ring.gdshader:4`, `scenes/magic/earth/seismic_wave.gdshader:33`, `scenes/magic/missile/magic_missile_earth.tscn:12`, `scenes/effects/staff_muzzle_burst_earth.tscn:8`, `scenes/effects/world/item_aura/earth_aura.tscn:6` |
| Arcane | ramp `420fad` `942eff` `d9b8ff`, missile `a86bff`/`6b29d1`, light `b857ff`, burst `732eff` | `scenes/magic/missile/toon_arcane_ramp.tres:6`, `scenes/magic/missile/magic_missile.tscn:15`, `scenes/effects/world/arcane/arcane.tscn:14` |
| Venom | goo `428f29`→`bdf057`, goo glob and poison pool `8cd145`/`b8f55c`, jelly `73c738`/`ccf55c`, slime mark `5cad29`, poison screen `99ff73` | `scenes/effects/world/goo_bound/goo_surface.gdshader:17`, `scenes/enemies/gelatinous_cube/goo_glob.tscn:14`, `scenes/enemies/gelatinous_cube/jelly.gdshader:6`, `scenes/effects/surface_marks/slime.tres:5`, `scenes/effects/screen/shaders/poison.gdshader:19` |
| Statuses | burning `ff3303`→`ffcc33`, frozen `388cb3`→`ccf7ff`, chilled rim `bfe6ff`, webbed `ccccc2`→`f2f2e6`, paralyzed `7a6a99`/`b38cff`, petrified uses stone skin →C13, invisibility veil `94c2d6` | `scenes/effects/world/burning/burning.tscn:9`, `scenes/magic/water/frozen_surface.gdshader:17`, `scenes/effects/world/chilled/chilled_surface.gdshader:17`, `scenes/effects/world/webbed/web_surface.gdshader:42`, `scenes/effects/world/paralyzed/paralyzed_surface.gdshader:16`, `scenes/player/player.tscn:269`, `scenes/effects/shaders/invisibility.gdshader:9` |
| Buffs and bursts | iron skin `85b2e6` →C12, stone skin `9e7d4c`, strength `ffa60e`, level-up `ffba3d`, blessed `ffd66e` →C16, healing `ff0e1f`, mana `1f61ff` →C26 C27, teleport `732eff`; each burst's first layer is a ring flat on the floor →C34 | `scenes/effects/world/<name>/<name>.tscn:14` (iron and stone skin `:24`), its `Layer0` at height 0.035, `scenes/effects/world/teleport_base.tscn:29` |
| Screen | curse `7a0fad`/`db57ff`, near-death `730005`/`ff4c4c`, blindness `9ea3b2` | `scenes/effects/screen/shaders/` |
| Curse aura | `b20940`/`ff477a` →C15 | `scenes/effects/world/cursed_item/cursed_item.tscn:6` |
| Fountains | health `ff2938`, mana `4085ff` →C26 C27 | `scenes/props/fountains/fountain_*_{health,mana}.tscn:14` |
| Bolts | fletchings: blast soot `3b3330`, fire `db331f`, frost `1a8ad6`, piercing steel `b5bfcc`, seeker `8f5cdb`, shock `b0f2e3`, triple `e6dec7`; icons: fire, frost and shock drawn white and tinted by their element (`EffectIconTint`), blast, piercing and seeker cream `ffe49b`, all with cream `fff0b1` | `scenes/items/bolts/materials/fletching_*.tres:6`, `scenes/items/bolts/icons/*.svg` |
| Element badges | fire `ff5a24`, water `1a8ad6`, air `b0f2e4`, earth `b8915a`, arcane `9e59f2`, physical white, on uncolored badges | `element_*`, `scenes/magic/badges/*.svg` |
| Spell crystals | fire `731f0a` `eb611a` `ffbc79` `ffd994`, ice `335285` `1a8ad6` `85bde6` `d1edfa`, air `247075` `8febe6` `b0f2e3` `f2fffc`, earth `422e1c` `855e38` `d2a86a`, arcane `3d1f80` `942eff` `c299ff` `e6d6ff` | `scenes/items/crystals/crystal_*.tscn:8`, `scenes/items/crystals/spell_crystal.gdshader:8` |

`ITEM_COLORS` in `asset-studio/prefabs/library.py` is not a rarity table: it holds default material colors for three prefabs (glass flask, wood), so it is exempt art.

## Conflicts

| # | Conflict | Fix |
| --- | --- | --- |
| C1 | Normal (`ff4229`) and Unblockable (`e6261f`) warnings are the same red, yet they ask for opposite answers (block, never block) | **Done, slice 2:** Normal yellow, Heavy red, Unblockable magenta; since 2026-12-07 Heavy and Unblockable share the red |
| C2 | The Heavy warning's orange is the Vulnerable orange of rear hits and the Vulnerable fill in the same glance: "don't block" and "hit now" | **Done, slice 2:** Heavy moves to red (C1) |
| C3 | The gold poise meter sits under the orange Vulnerable fill (hues 40° and 27°) and shares gold with critical numbers | **Done, slice 2:** Poise meter becomes defense steel `d6d9e0` |
| C4 | Vulnerable orange has two unrelated values, `ff8c33` (numbers) and `e0761e` (bar), and the bar's theme variation is named for the mark's Exposed look (`ExposedHealthFill`), though it shows every Vulnerable state | **Done, slice 2:** One family with named text and fill shades (`number_vulnerable`, `vulnerable_fill`); the variation becomes `VulnerableHealthFill` |
| C5 | Earth looks like fire: its ramp, missile, muzzle, impact and wave are saturated orange; its item aura is green | **Done, slice 3:** Earth becomes matte ochre stone everywhere, the aura included |
| C6 | The earth area ring draws an orange ring on the floor, which is reserved for warnings | Sand dust at low alpha and no ring, or a warning ring if it warns. Slice 3 made the ring and wave ochre; their shape and weight wait for the effects rework |
| C7 | Lightning's violet glow `7338ff` and storm ramp (252–257°) are arcane's `732eff` | **Done, shader merge:** Air is teal: lightning keeps a white core with a teal glow, the storm ramp and lights are teal, the storm mist slate |
| C8 | Lightning's cyan `52dbff` is the water missile's `52d6ff` | **Done, slice 3:** Water keeps to 195–218°, air to 165–185°; the air missile leaves the storm ramp for the wind's |
| C9 | Air has no identity: teal aura and wind, violet-blue lightning and lights, a yellow shock bolt | **Done:** Teal everywhere (C7, C25) |
| C10 | The water aura `1f6bff` is the mana burst `1f61ff` | **Done, slice 3:** Water aura takes water's glow and pale highlight |
| C11 | Teleport `4080ff` reads as mana or water | **Done, slice 3:** Teleport becomes arcane |
| C12 | Iron skin (a buff) and chilled (a debuff) both tint the body pale blue | Iron skin becomes desaturated steel with a metallic sheen |
| C13 | Petrified reuses the stone skin buff's look | Petrified gets its own drained statue grey |
| C14 | Paralysis's rose rim `ff5799` sits beside the cursed aura's crimson `ff477a` | **Done, shader merge:** Paralysis takes arcane, its cause (the Vigil Eye's gaze): drain `7a6a99`, rim and sparks `b38cff` |
| C15 | A curse shows in two colors: a crimson aura on the item, a purple screen on the hero | One curse family (purple) for aura and screen; the item's name keeps its quality color |
| C16 | Strength `ffa60e`, level-up `ffba3d` and blessed `ffd66e` are one amber on the hero's body | Strength Vulnerable orange, level-up gold, blessed pale gold |
| C17 | Experience lines are lilac while the XP bar and level-up are gold | Reward gold |
| C18 | Discovery lines are cyan while the discovery pulse in the world is gold | Reward gold |
| C19 | Equipment lines are Rare blue and pickup lines nearly Magic green, so a feed line implies a quality the item may not have | Neutral lines with the item's name in its quality color |
| C20 | Warning lines use the Vulnerable orange | Harm text |
| C21 | Five reds mean "no": `ff8f7a`, `f87171`, `ff5959` twice, `e05252` | One harm text shade, the Cursed and penalty lines included |
| C22 | On the map, closed doors (copper `ff9e6e`) and padlocks (amber `ffa86e`) are one hue, and padlocks ignore the key color the door's 3D diamond shows | Padlocks take the key's color |
| C23 | The piercing bolt's green fletching is Magic green in the same item slots | **Done, slice 3:** Steel |
| C24 | The blast bolt's orange fletching is the Vulnerable orange | **Done, slice 3:** Soot |
| C25 | The shock bolt is yellow while shock is the air element | **Done, slice 3:** Air teal |
| C26 | Health glow drifts: bar `c8322b`, burst `ff0e1f`, fountain `ff2938` | Named fill and glow shades |
| C27 | Mana glow drifts: bar `2f6fd6`, burst `1f61ff`, fountain `4085ff` | Named fill and glow shades |
| C28 | Arcane's ramp top `eb70ff` drifts into curse purple | **Done, slice 3:** Arcane highlights stay ≤ 275° |
| C29 | Warning tiers and the Vulnerable fill are hue-only; for deuteranopes red and orange fills look alike | **Done:** the fill pulses (slice 2), and since 2026-12-07 the two warnings differ in lightness as well as hue; the reworked warning plasma keeps their hues (its cream highlights are capped) |
| C30 | A hit on a marked, frozen, staggered or held monster takes Vulnerable's +50% but shows a plain number, while a rear or unaware hit's same +50% shows orange; the fill turns orange in exactly the case whose number stays plain | **Done, slice 2:** One `Vulnerable` emphasis, set whenever the bonus applied, replaces `Rear` and `Sneak`, so number and fill agree |
| C31 | The badge tints' pale placeholders (`element_*`) lose the saturation that separates families: fire `ffbc79` and earth `d2a86a` read as the slot's gold frame and as each other, water `9fd8ff` is evasion's `99d1ff` and sits beside the mana cost `8fb8ff` | **Done, slice 3:** The family keys as badge tints |
| C32 | The ice crystal's shadow `245ca8` (and the shader's default `2e6bb2`) is mana's royal blue `2f6fd6` on an item that spends mana | **Done, slice 3:** Water's ramp shade `335285` |
| C33 | Bolt icons bake their colors: fire and blast share one pale orange though only fire is fire, shock's is gold though shock is air, frost's is its own pale blue, while crystal badges take the element's tint | **Done, slice 3:** Bolt icons drawn uncolored; elemental bolts take their element's tint through `EffectIconTint`, the rest stay cream |
| C34 | Eight bursts (healing, mana, strength, level-up, blessed, arcane, iron and stone skin) open with a colored ring flat on the floor at the hero's feet, where only warnings draw: healing's red is the red warning's, level-up's gold nears the Normal yellow | Colors only here: each ring takes its burst's family. Its shape belongs to the effects rework, which may move it off the floor (a halo around the body would also end the fixed 0.035 lift floor markers must not use); until then healing's ring stays the one overlap with the red warning |
| C35 | Medusa's gaze warning, which asks a fourth answer (turn away), is amber `ffad33`, between the new Normal yellow and the Vulnerable orange | **Done, slice 2:** the Unblockable warning (red since 2026-12-07): a gaze is never blocked, and its eye glyph already tells it apart; `warning_gaze` and `UnblockableIsGaze` go |

## One source of values

Slice 1 landed it as [user interface](../user-interface.md#game-palette) describes: `PALETTE` in `asset-studio/godot/build_ui_theme.gd` writes the theme's `GamePalette` colors, and code reads them through `GamePalette`, with no color exports or scene copies left. Shaders and VFX resources cannot read the theme, so element and status ramps stay authored in their materials, inside their family's band. `scripts/palette_audit.py` lists the palette, the band breaks per family and the saturated color literals left in gameplay C#; it is a report run at the end of each slice, not a test.

Its first report lists 59 band breaks, all under C5–C11, C15, C25 and C28 (lightning's belong to the effects rework), and 16 code colors: VFX defaults for slices 3 and 4 (`EarthSpellVisual`, `EarthGuardVisual`, `ImpactLayerEffect`, `MuzzleBurstEffect`), the discovery pulse (C18), the realm encounter label and `LoadingPips`, which repeat palette colors, and debug and dust colors that carry no meaning.

After slice 3 it lists 15 band breaks: 13 in lightning and the storm (`lightning.gdshaderinc`, the lightning arc and ball scenes, `toon_storm_ramp`, `toon_storm_spark_life`, the thunderstorm and storm guard lights), left to the effects rework, and the curse aura's 2 (C15, slice 4). The earth band dropped its value cap: the ramp's top and the glow are pale, and staying unsaturated is what keeps earth from fire. The 16 code colors remain, `EarthSpellVisual`'s glow now in the earth band.

After the shader rework merged (2026-12-06) it lists 2 band breaks, the curse aura's (C15, slice 4); earth's band also takes molten orange (see [Allowed repeats](#allowed-repeats)). The audit now maps the spell clouds to their elements, reads shader colors written to `ALBEDO` or `EMISSION`, and reads HDR colors by hue instead of clipping them. Hit flashes and cast flares read `GamePalette.Element` and `GamePalette.Spell`, with two new entries, `arcane` and `hit_flash_emphasis`; 16 code colors remain, none from the merge. The effect-scene dedup (2026-12-07) deleted the unused earth and air impact scenes and their `ImpactLayerEffect`, which leaves 14.

## Slices

4. **Statuses and bursts** (C12–C16, C26, C27, C34). Iron skin, a petrified look, paralysis, curse, the strength and blessed bursts, health and mana glows, and the burst rings' colors. Check: a contact sheet from the actor item effect preview (`scenes/debug/effects/`) and the screen effects harness.
5. **Text and map** (C17–C22). Feed lines collapse to neutral, reward and harm, with item names marked by quality; refusal reds merge; padlocks take key colors. Update [user interface](../user-interface.md). Check: feed and notes suites, a floor map capture with locked doors.
6. **Land the rules.** Move the contexts, rules and families into a current-system document (`docs/color-language.md`), link it from the index, the UI, world effects and combat documents, and remove this plan.

Slices 1 (the palette source, see [One source of values](#one-source-of-values)), 2 (the combat read) and 3 (the elements) are done; 4 and 5 are independent. Each changes `PALETTE` entries or in-band art, never a scene's copy. The effects rework merged on 2026-12-06: lightning, the storm, paralysis, hail, the guard sparks and the hit and cast flashes took their colors then. The Weak and Resisted words already take the Vulnerable and defended number colors and need nothing more.

## Decisions

Settled on 2026-12-06:

- **Warnings** (2026-12-07) are two colors: yellow when a block holds (Normal), red when it does not (Heavy, Unblockable). Whether a red attack can be parried is learned per monster.
- **Air** is a near-white teal, **water** a deep blue; they part by value as well as hue.
- **Strength** takes Vulnerable orange in the potion's burst only; no bar or HUD shows it.
- **Badges, bolt icons and fletchings, and crystals** take their family's key; crystals are reworked where they stray.
- **Vulnerable numbers:** every hit with the Vulnerable bonus (from behind, unaware, marked, stunned, staggered) shows orange, as Weak contacts already do; plain hits stay neutral.
- **Gaze warnings** (C35) take the red warning, the eye glyph telling them apart.
- **Flashes** (2026-12-06, after the shader merge): a spell's hit flash and cast flare take its element, arcane without one; a weapon's hit flash stays the harm hit flash, gold (`hit_flash_emphasis`) when critical or Vulnerable. Guard sparks are steel; weapon hit bursts and parry sparks stay gold, parry's in its own scene.
- **Colors only.** The slices change colors, not the shape of any effect; the burst rings (C34) keep their shape and take their family's color, and their shape is left to the effects rework.
