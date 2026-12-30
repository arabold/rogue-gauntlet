# Storybook Chronicle Plate Style & Prompts

All 2.5D chronicle plates in [`assets/custom-cutscenes/`](../../../../assets/custom-cutscenes/) share one unified illustration style, generated with **Nano Banana 3** (`generate_image`).

## Style Anchor (Include in Every Prompt)

- **Medium:** Hand-inked dark-sepia pen-and-wash woodcut / engraving storybook illustration in the spirit of classic dark-fantasy *Diablo* chronicle plates.
- **Palette:** Deep warm parchment-ink linework, burnt umber and charcoal shadows, muted warm amber/ember accents (`#E89A3C` band), sparse cold abyssal steel-teal mist (`#4C8FA8` band), and warm dawn gold for Plate 4. Zero neon colors, zero modern digital painting smoothness.
- **Aspect & Framing:** Strict **16:9 widescreen**, wide architectural composition.
- **Caption Safe Zone:** Keep the **bottom ~22% dark, tonal, and uncluttered** so the bottom `CutsceneCaptionBand` (`Alegreya` serif text) stays crisp without obscuring focal silhouettes.
- **Zero Text:** Explicitly forbid any baked-in titles, runes with readable letters, speech bubbles, banners with words, UI frames, or borders.

## Composition Rules

1. **No late-game spoilers:** Do **not** draw subterranean monsters (Demon, Vampire, Kobolds, Slime) or deeper biomes (Crystal Mines, Molten Sanctum) in the opening plates. Only Plate 2 shows a cutaway, and it stops after **two shallow stone ruin layers** dissolving into pitch-black abyssal fog.
2. **Surface human anchor:** Plates 3 and 4 form a visual bookend around the **same sunlit/storm-lit hillside road outside the Garrison keep gate**, showing townsfolk fleeing in Plate 3 and walking home under sunrise in Plate 4.

---

## Plate Inventory & Prompt Briefs

### 0a. `chronicle_plate_0_peaceful_kingdom.jpg` — Opening Slide 0 (*Sunlight and Peace*)
- **Role:** Establishes a warm, thriving surface realm before the sudden cataclysm.
- **Subject:** Happy medieval hillside town in warm morning sunlight — bustling cobbled market square with canvas stalls, smiling townsfolk trading, children by a stone fountain/well, timber cottages with hearth smoke, and upright Garrison keep & spires behind under soft sunlit clouds. Keep foreground bottom ~22% in dark shaded cobbles/earth.
- **In-engine mood (`Mood = 4` `PeacefulDaylight`):** Soft golden sky sunbeams, slow pollen motes, gentle chimney smoke.

### 0b. `chronicle_plate_0b_dying_sun.jpg` — Opening Shot 2 (*Creeping Dusk*)
- **Role:** Standalone atmospheric slide following Shot 1 (`Mood = 5` `DyingDusk`), where shader dimming drains daylight off the horizon as the clouds gather.
- **Subject:** Dim blood-amber sun sinking low behind bare winter hills, silhouettes of dark spires and circling crows under heavy slate-sepia clouds, fading into a dark charcoal-umber wash along the edges and bottom.

### 0c. `chronicle_plate_0c_endless_dark.jpg` — Opening Shot 3 (*Endless Dark & Creeping Eyes*)
- **Role:** Sunless-night slide (`Mood = 7` `EndlessDark`) matching `"Then came an eve when the sun sank low, and dawn never rose again."` The shader fades the town and storm clouds into pure black while holding the twin glowing amber eyes bright, then hard-cuts (`0.0s`) into `1a`.
- **Subject:** Pitch-dark medieval town and distant keep silhouetted under a dead sunless sky choked with obsidian clouds and creeping black mist, with a pair of faint ancient pale-amber eyes watching from the rolling gloom above the valley. Keep bottom ~22% pitch-dark.

### 0d. `chronicle_plate_1a_earth_splits.jpg` — Opening Shot 4 (*Sudden Rupture — Night*)
- **Role:** Tight hard-cut shock (`CrossfadeSeconds = 0.0`, `DipToBlackSeconds = 0.0` from `0c`) showing the exact moment the earth splits beneath the same market square in pitch-dark sunless night.
- **Subject:** Ground-level view of the same cobbled market square torn apart down the center by a jagged pitch-black chasm under an ink-black night sky. Market houses and recoiling townsfolk stay in deep charcoal night shadow, lit only from below by molten furnace-orange abyssal glow and dropped amber hand-lanterns. Keep bottom ~22% in dark cobbles and chasm shadow without any hard rectangular edge.
- **In-engine mood (`Mood = 0` `AbyssalFall`):** Ash embers, rising chasm smoke, tight zoom-in push.

### 1. `chronicle_plate_1_armageddon.jpg` — Opening Slide 1 (*The Falling*)
- **Role:** Establishes the ancient cataclysm in dramatic wide view.
- **Subject:** A towering stone medieval hillside kingdom splitting cleanly in half along jagged abyssal chasms. Cathedrals, keep towers, and cobbled streets pitch inward into a roaring void lit from below by deep furnace-orange fissures and faint colossal iron chains vanishing downward into smoke. Tiny panicked silhouettes scatter along intact ridge paths. Keep the foreground chasm shadow broad and dark at the bottom edge.
- **In-engine mood (`Mood = 0`):** Ash embers, rising chasm smoke, slow downward Ken Burns drift.

### 1d. `chronicle_plate_1d_shadow_wasteland.jpg` — Opening Shot 6 (*Silent Shadow Wasteland*)
- **Role:** Bridges the fall to civilization's return (`Mood = 6` `ReturningLight`), starting cold and quiet before a faint pale-gold dawn slit warms the far horizon.
- **Subject:** Vast, silent medieval wasteland with collapsed arches, dead oaks, and slate clouds parting along a thin pale-gold distant horizon. Keep bottom ~22% dark wasteland earth and rubble.

### 2. `chronicle_plate_2_forgotten_ruins.jpg` — Opening Shot 7 (*Forgotten Ruins — Single Cutaway*)
- **Role:** Explains why civilizations sit layered atop forgotten ruins without spoiling depth count or deep biomes.
- **Subject:** A cross-section chronicle engraving seen edge-on: along the sunlit top surface sit peaceful timber cottages, wind-bent oaks, and the sturdy stone Garrison gatehouse; immediately beneath the topsoil lie only **two shallow buried stone strata** (broken Romanesque cistern arches, mossy crypt pillars, half-sunk bell tower) bathed in cool pale-teal damp mist, before everything below drops away into pitch-black featureless void.
- **In-engine mood (`Mood = 1`):** Upper golden dust shafts over damp crypt water glints, gentle bottom-to-top vertical cutaway pan (`StartPan.Y = 0.055` → `EndPan.Y = -0.055`, rising from buried strata toward the sunlight above).

### 2b. `chronicle_plate_2b_darkness_returns.jpg` — Opening Shot 8 (*The Sun Dims Once More*)
- **Role:** Bridges the centuries of forgotten ruins to the modern panic (`Mood = 5` `DyingDusk`), showing light failing again across the rebuilt town and keep.
- **Subject:** Wide shot of the rebuilt hilltop town and Garrison keep under rolling ink-black storm clouds swallowing a dim sun, fresh hairline cracks splitting the cobbles and bell tower, startled crows erupting skyward, and villagers halting in dread. Keep bottom ~22% dark shaded cobbles.

### 3. `chronicle_plate_3_awakening.jpg` — Opening Slide 3 (*The Awakening*)
- **Role:** Connects the surface panic directly to the 3D Garrison Descent Gate stage via a centered match-cut push-in.
- **Subject:** Central vanishing-point view straight up a wide cracked cobblestone road climbing toward the brooding Garrison Keep gatehouse under dark storm clouds, its arched doorway yawning open into pitch blackness with faint glowing ember fissures cracking the upper road. Streams of panicked townsfolk with bundles, children, and warm amber hand-lanterns flee downhill along both edges toward the camera with their backs to the keep, while **one lone heavily armored knight** stands dead center seen strictly from behind (shield on left arm, sword drawn low in right hand), walking uphill alone into the dark gate.
- **In-engine mood (`Mood = 2`):** Flickering amber lantern halos, drifting storm ash, smooth centered push toward the lone hero and Garrison gate.

### 4. `chronicle_plate_4_dawn_return.jpg` — Closing Outro Slide 4 (*Unbroken Dawn*)
- **Role:** Surface mirror of Plate 3 following the 3D Garrison Dawn climb (`fadeInOverStage`).
- **Subject:** The same hillside road and Garrison Keep silhouetted against a radiant **warm gold-and-amber sunrise**. The earth fissures have closed into scarred stone; golden-cyan wisps drift peacefully up out of the keep archway and dissolve into morning clouds. Gentle hearth smoke rises from rebuilt roof chimneys as small silhouettes of villagers walk back up the sunlit road toward home.
- **In-engine mood (`Mood = 3`):** Drifting chimney hearth smoke, dissipating cyan-gold wisps, gentle upward sunrise pan.
