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

### 1. `chronicle_plate_1_armageddon.jpg` — Opening Slide 1 (*The Falling*)
- **Role:** Establishes the ancient cataclysm in dramatic wide view.
- **Subject:** A towering stone medieval hillside kingdom splitting cleanly in half along jagged abyssal chasms. Cathedrals, keep towers, and cobbled streets pitch inward into a roaring void lit from below by deep furnace-orange fissures and faint colossal iron chains vanishing downward into smoke. Tiny panicked silhouettes scatter along intact ridge paths. Keep the foreground chasm shadow broad and dark at the bottom edge.
- **In-engine mood (`Mood = 0`):** Ash embers, rising chasm smoke, slow downward Ken Burns drift.

### 2. `chronicle_plate_2_forgotten_ruins.jpg` — Opening Slide 2 (*Forgotten Ruins — Single Cutaway*)
- **Role:** Explains why civilizations sit layered atop forgotten ruins without spoiling depth count or deep biomes.
- **Subject:** A cross-section chronicle engraving seen edge-on: along the sunlit top surface sit peaceful timber cottages, wind-bent oaks, and the sturdy stone Garrison gatehouse; immediately beneath the topsoil lie only **two shallow buried stone strata** (broken Romanesque cistern arches, mossy crypt pillars, half-sunk bell tower) bathed in cool pale-teal damp mist, before everything below drops away into pitch-black featureless void.
- **In-engine mood (`Mood = 1`):** Upper golden dust shafts over damp crypt water glints, gentle top-to-bottom vertical pan.

### 3. `chronicle_plate_3_awakening.jpg` — Opening Slide 3 (*The Awakening*)
- **Role:** Connects the surface panic directly to the 3D Garrison Entrance stage via a direct cross-fade.
- **Subject:** Dusk storm sky above a mud-and-cobble road winding up to the towering arched stone gatehouse of the Garrison Keep (warm torchlight inside the open archway). Wide jagged cracks split the lower hillside earth with faint ember glow beneath. Whole families of peasants with handcarts and warm amber hand-lanterns flee down the road away from the keep, while **one lone small heavily armored hero** stands near the gatehouse stairs facing inward against the crowd with sword/shield/torch ready.
- **In-engine mood (`Mood = 2`):** Flickering amber lantern halos, drifting storm ash, smooth push toward the lone hero and Garrison gate.

### 4. `chronicle_plate_4_dawn_return.jpg` — Closing Outro Slide 4 (*Unbroken Dawn*)
- **Role:** Surface mirror of Plate 3 following the 3D Garrison Dawn climb (`fadeInOverStage`).
- **Subject:** The same hillside road and Garrison Keep silhouetted against a radiant **warm gold-and-amber sunrise**. The earth fissures have closed into scarred stone; golden-cyan wisps drift peacefully up out of the keep archway and dissolve into morning clouds. Gentle hearth smoke rises from rebuilt roof chimneys as small silhouettes of villagers walk back up the sunlit road toward home.
- **In-engine mood (`Mood = 3`):** Drifting chimney hearth smoke, dissipating cyan-gold wisps, gentle upward sunrise pan.
