# Story, Ending Climax and Cutscenes

Status: implemented (see [Cutscenes](../cutscenes.md)); only the open future decisions in §6 remain. This plan turns the premise in [Realms and monster design](../realms-and-monster-design.md) and the Depth 25 victory objective in the [Game Design Document](../game-design.md) into a complete narrative arc, a playable climax behind the Horned Demon, and in-engine 3D opening and closing cutscenes leading into the [run lifecycle](../run-lifecycle.md) victory record (`RunOutcome.Won`, tracked in the [roadmap](../development-roadmap.md) under `#40`).

---

## 1. Tone and Narrative Identity

### Pulp-adventure sword-and-sorcery with deadpan heroics
Rogue Gauntlet's voice is classic pulp adventure — bold, rhythmic storytelling in the spirit of *Gauntlet*, tabletop D&D, and *Indiana Jones*, rather than bleak grimdark. A sincere, slightly wry narrator frames the stakes, while the chunky, big-headed KayKit-derived hero treats every moment with **100% dark-fantasy solemnity**. Playing epic sword-and-sorcery gravitas completely straight on a tiny armored figure creates intentional visual comedy through subtle animation parodies (grave stares into the dark or an overly proud weapon flourish) without breaking the adventure mood.

### The Sinking Keep and the Stolen Light
When an age grows too heavy with pride or ruin, the mountain drags it under. Beneath the keep, the **World-Anchor** siphons and bottles the **living hearth-light of every sunken kingdom**, using that trapped weight to winch the next era down into the earth.

Every realm in the 25-depth descent reflects one layer of that collapse:

| Depths | Realm | Narrative thread |
| --- | --- | --- |
| 1–5 | **Garrison** | The living keep sinking now. Tremors crack its walls, its dead walk, and its Forsaken Warden failed his post. |
| 6–10 | **Prison** | The keep's jail below, overrun by an orc warband drawn to the upheaval. |
| 11–15 | **Sewer** | Drains dropping into the drowned cisterns of an older classical city already swallowed. |
| 16–20 | **Mines** | Bedrock dug by kobolds for glowing **cyan-gold crystals** — leaked sparks of the Anchor's stolen light trying to rise back to the surface. |
| 21–23 | **Cathedral** | The oldest temple built to tend that deep light, now corrupted by the Vampire Overlord who outlived his faith. |
| 24–25 | **Sanctum** | Molten bedrock surrounding the **World-Anchor** itself, guarded by the Horned Demon. |

---

## 2. The World-Anchor Centerpiece (Depth 25)

### Placement and gatekeeper seal
On Depth 25, the sealed exit room directly behind `gatekeeper_hall` replaces the usual downward staircase with the **Anchor Chamber** (`anchor_chamber.tres` paired with `gatekeeper_hall` in a dedicated `boss_anchor.tres` `RoomGroup`, assigned via `lava_islands_boss.tres`'s `GoalOverride`).

- Until the Horned Demon falls, the chamber door remains sealed under the existing gatekeeper rule (`Level.CanDescend` / `RealmEncounterController`).
- Defeating the Demon unseals the chamber, letting the player walk in and discover the literal bottom of the world rather than another flight of stairs.

### Visual design — Vertical Iron Capstan
To avoid repeating the hanging chains already featured in the Demon Hall, the World-Anchor takes the silhouette of a monumental **Vertical Iron Capstan Winch**:

- Centered in the chamber over a recessed circular **magma well**, approached across a short stone jetty.
- A thick forged-iron vertical capstan drum anchored inside heavy interlocking bronze-iron gears and a carved stone collar, topped with four massive radial capstan bars straining downward under immense load.
- **No hanging ceiling chains** cluttering the chamber.
- Wedged tightly between the gear teeth is a blazing, faceted **cyan-gold Crystal Keystone** — the same crystal radiance seen in the Mines and Cathedral — pinning the ratchet immobile and holding the world's stolen light trapped below.

### Interactive climax and *Ark of the Covenant* release
Rather than ending the run on the Demon's death frame, the player walks onto the stone jetty and triggers the climax through a standard `InteractiveComponent` (`OfferProvider` / `CommitHandler`, following `scenes/props/fountains/Fountain.cs`):

1. **Universal hit:** After a brief handoff to the climax camera, the hero delivers their **default weapon swing** (or wand/staff cast), so the finale works uniformly for every weapon and class with no per-weapon hit animation.
2. **Contact flash:** At the exact contact frame, a **bright cyan-gold impact flash** covers the strike (following `.agents/skills/game-vfx/SKILL.md`: brightest light at contact, nearby iron and stone catching the glow, dark contrast gaps keeping the hero's silhouette readable).
3. **Capstan break:** The Crystal Keystone shatters into angular shards; the four heavy iron capstan bars spin wildly free and drop/settle as tension snaps.
4. **Spiraling wisp release:** Luminous **golden-cyan wisps** burst out of the broken core and whip in fast spiral ribbons orbiting both the capstan and the stoic, unfazed hero (who strikes a classic over-the-top triumphant pose — weapon held high via `Cheer`), then rocket straight upward toward the ceiling as the magma pit dims to quiet, cooled embers.

---

## 3. Cutscene Scripts and Beat Sheets

Both cutscenes run **in-engine in 3D** using the player's chosen class and worn equipment, timed on simulated delta time with subtitle captions, a one-button **Skip** (`ui_cancel`), and optional `AudioStream` voiceover slots ready for spoken narration once the audio system lands.

### Opening — *Storybook Chronicle & Entering the Sinking Keep* (~54 s, skippable)
Plays when starting a new run from the Main Menu (before Depth 1's depth card).

- **Intro Storybook Slides 1–3 (~38.5 s):** Full-bleed hand-inked sepia chronicle plates (`StorybookSlideStage` with smooth pan & zoom, deterministic 2D animated embers/water glints/lantern halos/storm ash via `StorybookAtmosphereLayer`, and spoken-cadence word-by-word sentence reveals in `Alegreya` serif; `ui_accept` advances pages early without skipping):
  1. **The Falling (12.5 s):** City splitting into the abyss — *"In an age long turned to ash, the world fell into darkness. / Something ancient stirred beneath the stone — and dragged the kingdoms down into the abyss. / Tower, temple, and throne were swallowed whole."*
  2. **Forgotten Ruins (Single Cutaway, 13.0 s):** Sunlit hill town over two shallow buried ruin layers vanishing into black mist — *"When the trembling ceased, mankind returned to the quiet earth. / Upon the graves of the fallen, new walls were raised to meet the sun. / Age followed age... and the living forgot what slept beneath their feet."*
  3. **The Awakening (Surface & People, 13.0 s):** Townsfolk with carts and lanterns fleeing the cracking Garrison road past one lone knight — *"Now, the dark has woken once more. / The ground splits open, and the people flee before the coming night. / Yet one lone soul turns back toward the sinking keep... to face what waits below."*
- **Stage:** Live 3D Garrison entrance archway and stairwell (same stage architecture as `scenes/menu/stage/MenuStage.cs`, with `HeroShowcase` dressed in `HeroShowcase.StartingGear(characterClass)`).
- **Beat 1 — Establishing (~3.6 s):** Low-angle view of the cracked Garrison archway, warm flickering wall torches, drifting ash, and a faint tremor shaking dust from the masonry.
  > *"Beneath these cold stones, an ancient malice pulls the realm into the dark."*
- **Beat 2 — The Crisis (~3.6 s):** Camera eases toward the shadowed descending stairs.
  > *"The dead walk its halls, and the ruins of forgotten ages stir below."*
- **Beat 3 — Deadpan Hero Entry (~4.8 s):** The chosen hero marches onto the top step in starting gear and stares gravely into the pitch-black stairwell — **parody beat:** centered skeptical squint, blink, downward stair gaze, and an overly proud little flourish of their worn starting weapon.
  > *"Deep in the abyss lies the Anchor that drags the world down — and the fiend that guards it."*
- **Beat 4 — Descent (~3.6 s):** The hero marches resolutely down into the dark as the camera tracks and fades cleanly into Depth 1.
  > *"By torch and steel, the descent begins."*

### Closing Beat 1 — *Breaking the Anchor* (~5.3 s)
Plays in the Depth 25 Anchor Chamber right after the player interacts with the World-Anchor.

- **Beat 1 — Front-Side Shatter (~1.45 s):** Front-right 3/4 action camera in front of the hero across the Crystal Keystone, capturing the hero's face and weapon swing smashing directly into the glowing stone → cyan-gold flash and faceted glowing chunks bursting outward across the foreground.
  > *"One final blow — and the World-Anchor breaks."*
- **Beat 2 — The Release (~3.85 s):** Sweeping wide pull-back around the colossal spinning capstan as 20 dual-tone golden-cyan wisps orbit the capstan and the hero before soaring skyward as the magma cools.

### Closing Beat 2 — *Healing the Sinking Keep & Emerging into Morning Light* (~25.6 s, 8 beats)
Bridges the shattered World-Anchor in Depth 25 back up to the Garrison Dawn bookend through an all-6-realms healing montage:

- **Beats 1–5 — All-Realms Healing Montage (`Sanctum Chain Hall` → `Cathedral Nave` → `Crystal Mines` → `Sewer Cistern` → `Deep Prison`):** Each underground realm remains plunged in darkness lit dynamically by escaping cyan-gold wisp lights casting moving shadows as loose ceiling stones tumble to rest.
- **Beats 6–8 — Garrison Descent Hall in Morning Light:** Torches extinguished, volumetric golden morning sunbeams and wisps erupting straight up out of the stairwell.
- **Beat 6 — Dawn Stair Climb:** The unarmed hero (wearing endgame chest/head armor) steps cleanly along the stair treads into the morning sun and settles into idle stance on the landing.
- **Beats 7–8 — Class Kicker & Crane Pull-Back:** Orbiting celebration with class-specific caption followed by a wide sunlit pull-back (`"Torch out. Morning comes."`):
  - **Knight:** *"The oath is kept. Let the bells ring out."*
  - **Barbarian:** *"A demon felled, a mountain saved — and a tale worth a hundred flagons."*
  - **Rogue:** *"Saved the world and kept the loot. Not a bad day's work."*
  - **Mage:** *"The stolen light returns — and the deep's secrets are yours alone."*
- **Beat 9 — Outro Storybook Epilogue Slide (~13.5 s):** Surface dawn mirror plate showing the unbroken keep, sunlit wisps ascending skyward, chimney smoke, and townsfolk returning home with spoken-cadence word-by-word text before opening the Victory Record screen (*"The Anchor is shattered. The abyss has loosed its hold. / Across the silent hills, the light returns to a world that did not fall. / And the people walk home at last... beneath an unbroken dawn."*).

---

## 4. Technical Architecture and Integration Seams

### Run victory and save lifecycle
- **`scripts/saves/SaveGame.cs`:** Add `RunOutcome.Won = 2` alongside `InProgress` and `Died`, and bump `SaveGame.CurrentVersion` when the Anchor Chamber ships.
- **`scripts/SignalBus.cs` & `scripts/GameSession.cs`:** Add a `RunVictory` broadcast and `GameSession.CompleteRunVictory()` mirroring `OnPlayerDeath`: marks `IsRunOver`, writes a non-resumable completion record (`Outcome = RunOutcome.Won`, preserving seed, class, Depth 25, final XP level, gold, and play time), and disables further stair travel or overwriting saves.
- **`scenes/ui/DeathScreen.cs`, `scenes/menu/RunCard.cs`, `scenes/menu/MainMenu.cs`:** Extend or generalize the end-of-run screen for victory (reusing `scenes/ui/theme.tres` variations with a victory header rather than duplicating layout), show victorious slots on `RunCard` (e.g. `"Conquered Depth 25"`), and open the Victory Record when selected from the Runs list.
- **Endgame gear carry-over:** Snapshot the player's equipped `Inventory` in memory across the transition from Depth 25 into the Closing Dawn stage so `HeroShowcase` wears the armor and helmet that finished the run while keeping hands weapon-free for the celebration.

### Depth 25 Anchor Chamber and World-Anchor prop
- **3D Art (`world_anchor_capstan.glb`):** Authored in Asset Studio / Blender per the [assets skill](../../.agents/skills/assets/SKILL.md) with separate animatable/hideable parts: circular magma pit rim and stone jetty, gear collar, rotating capstan drum + radial bars, and the breakable cyan-gold Crystal Keystone.
- **`WorldAnchor` (`scenes/props/world_anchor/`):** Uses `InteractiveComponent` (`OfferProvider` / `CommitHandler`), disabled while the Horned Demon lives (`Level.CanDescend` check), paired with Mobile-renderer compliant impact flash and spiraling wisp VFX (no `GeometryInstance3D.Transparency`, palette-audited with `scripts/palette_audit.py`).
- **Generation resources:** Add `anchor_chamber.tres` (`RoomType`) and `boss_anchor.tres` (`RoomGroup`) and wire `boss_anchor.tres` into `scenes/levels/generators/floor_profiles/lava_islands_boss.tres` (`GoalOverride`) so Depth 25 replaces downward stairs with the Anchor Chamber.

### Reusable cutscene player and stages
- **Data resources:** `[GlobalClass]` `CutsceneSequence` and `CutsceneBeat` resources (one `[GlobalClass]` per `.cs` file) holding beat duration, caption text, optional per-class kicker overrides, nullable `AudioStream` voiceover clip, camera pose/tween target, and hero clip/pose trigger.
- **`CutscenePlayer` controller:** Advances beats strictly via simulated/process delta time (never `Time.GetTicksMsec()`, keeping headless tests and Movie Maker recordings deterministic), renders captions in the project theme (`scenes/ui/theme.tres`), supports instant skip via `ui_cancel`, and transitions cleanly into Depth 1 or the Victory Record.
- **Stages:** Reuse `MenuStage`'s pattern (`RoomAssembler.Assemble`, `WorldLighting`, `HeroShowcase`, `Camera3D`) for both the Opening and Closing Dawn bookends so both cutscenes share native lighting, stonework, and class visuals.

---

## 5. Delivery Slices and Verification

1. **Slice 1 — Depth 25 Anchor Chamber & Victory Record:** `boss_anchor.tres`, `anchor_chamber.tres` (blockout prop), `WorldAnchor` interaction, `RunOutcome.Won`, `GameSession.CompleteRunVictory()`, Victory Record screen, and `RunCard` status.
   - *Verify:* `dotnet build "Rogue Gauntlet.sln"`, `RunLifecycleTest` coverage for `RunOutcome.Won` persistence/non-resumability, and Depth 25 floor generation test verifying `anchor_chamber` places behind `gatekeeper_hall` and stays gated until the Horned Demon dies.
2. **Slice 2 — Vertical Capstan Art & *Ark of the Covenant* Climax VFX:** Final `world_anchor_capstan.glb`, universal default-swing/cast trigger, cyan-gold contact flash, capstan free-spin, spiraling wisp vortex, magma cooling, and Sanctum low-angle climax camera.
   - *Verify:* Room/level visual check in the harness and `scripts/palette_audit.py`.
3. **Slice 3 — Cutscene Framework & Opening Cutscene:** `CutsceneSequence`, `CutsceneBeat`, `CutscenePlayer` (captions, skip, voiceover hook), Garrison Entrance stage with `HeroShowcase` starting kit, deadpan hero parody beat, and menu-to-run transition.
   - *Verify:* Automated simulated-time completion and skip tests across all four character classes, plus visual check of the 3D stage framing.
4. **Slice 4 — Closing Dawn Bookend & Polish:** Garrison Dawn stage mirroring Opening geometry with morning light, endgame `HeroShowcase` gear transfer, per-class kickers, and voiceover wiring once audio (`#96`) lands.
   - *Verify:* End-to-end Depth 25 Demon kill → Anchor smash → Dawn bookend → Victory Record → Main Menu walkthrough.

---

## 6. Open Decisions

- **Optional post-victory Ascent mode:** Carrying a spark/relic back up from Depth 25 to Depth 1 through surging hordes remains a deferred challenge mode; the Anchor Chamber provides a clean future choice point if ever promoted.
- **Repeat-run Opening playback:** Decide during Slice 3 playtesting whether subsequent new runs auto-skip the Opening Cutscene after the first viewing (keeping a Replay button in the menu) or always open with it and rely on one-button skip.
- **Voiceover delivery:** Record or synthesize spoken narrator lines against the beat timings once the gameplay audio system ([#96](https://github.com/arabold/rogue-gauntlet/pull/96)) is merged.
