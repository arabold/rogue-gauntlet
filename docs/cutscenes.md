# Cutscenes and World-Anchor Climax

Rogue Gauntlet opens and closes each run with in-engine cutscenes that blend illustrated 2.5D storybook chronicle plates with live 3D dungeon cinematography, British dark-fantasy voiceover (`gemini-3.8-flash-tts`), and unified word-by-word captions.

For the repeatable step-by-step commands to generate or re-tune plates, voice clips, word timestamps, and Movie Maker preview captures, see the [cutscenes skill](../.agents/skills/game-cutscenes/SKILL.md).

---

## Narrative Flow

1. **Opening (`MainMenu` → [`opening_cutscene.tres`](../scenes/cutscenes/sequences/opening_cutscene.tres) → Depth 1):**
   - **Chronicle Slides 1–3 (`StorybookSlideStage`):** Three hand-inked sepia woodcut plates (*The Falling*, *Forgotten Ruins*, and *The Awakening*) explain why buried ruins sit stacked beneath the sinking Garrison without spoiling late-game biomes.
   - **Direct 2D → 3D Cross-Fade (`FadeOutToStage`):** Slide 3 fades cleanly into the live 3D Garrison entrance archway and stairwell with no cut to black.
   - **3D Garrison Beats 1–4 (`CutsceneStage`):** The chosen class stands on the threshold in starting gear, performs a centered skeptical squint, blink, and downward stair gaze before marching down into Depth 1.
2. **Depth 25 Climax (`WorldAnchor` in `anchor_chamber`):**
   - Defeating the Horned Demon in the Sanctum unseals the **Anchor Chamber** (`boss_anchor.tres` via `lava_islands_boss.tres`), housing a monumental **Vertical Iron Capstan** over a magma well pinned by a cyan-gold **Crystal Keystone**.
   - Interacting with the capstan triggers the hero's default swing/cast, shatters the crystal in a cyan-gold flash, releases spiraling healing wisps upward, cools the magma pit, and starts the closing sequence.
3. **Closing ([`closing_dawn_cutscene.tres`](../scenes/cutscenes/sequences/closing_dawn_cutscene.tres) → `EndScreen`):**
   - **All-Realms Healing Montage (3D Beats 1–5):** Rapid upward camera journey through `Sanctum`, `Cathedral`, `Mines`, `Sewer`, and `Prison`, each shrouded in darkness dynamically lit by ascending wisp lights while loose ceiling stones settle.
   - **Garrison Dawn Arrival (3D Beats 6–8):** Wearing the run's endgame armor with weapons hidden (`HideWeapons = true`), the hero climbs the sunlit stairs, strikes a triumphant pose (`Cheer`) paired with a class-specific voice kicker (`barbarian`, `knight`, `mage`, `rogue`, or `default`), and pulls back into morning light.
   - **3D → 2D Cross-Fade & Outro Slide 4 (`fadeInOverStage`):** Dawn fades seamlessly into Chronicle Plate 4 (*Unbroken Dawn*) before opening the non-resumable Victory Record (`RunOutcome.Won`).

---

## Runtime Architecture

Cutscene playback lives under [`scenes/cutscenes/`](../scenes/cutscenes/) and [`cutscene_player.tscn`](../scenes/cutscenes/cutscene_player.tscn):

- **Sequence & Beat Data (`[Tool] [GlobalClass]` Resources):**
  - [`CutsceneSequence`](../scenes/cutscenes/CutsceneSequence.cs): Named sequence (`Id`, `IsDawnMood`, `HideWeapons`, `Beats`).
  - [`CutsceneBeat`](../scenes/cutscenes/CutsceneBeat.cs): Beat `Duration`, `Caption` (with `\n` marking sentence boundaries), optional `ClassCaptions`, `VoiceTrack` + `ClassVoiceTracks`, optional `StorybookSlideProfile Slide` (`IsSlide`), moving perspective camera parameters, and 3D stage/hero animation/eye cues. `ResolveCaption(classId)` and `ResolveVoiceTrack(classId)` select per-class overrides automatically.
  - [`StorybookSlideProfile`](../scenes/cutscenes/StorybookSlideProfile.cs): Plate texture, `StorybookSlideMood`, Ken Burns zoom/pan curve, cross-fade time, and text delay.
  - [`CutsceneVoiceTrack`](../scenes/cutscenes/CutsceneVoiceTrack.cs): `AudioStream Clip`, played on the Voice bus over the sequence's `Music` ([mix](audio-system.md#story-music)), plus speaker-aligned `WordStartTimes`, `WordEndTimes`, and `SentenceEndTimes` (`PackedFloat32Array`).
- **2.5D Slide Presentation:**
  - [`StorybookSlideStage`](../scenes/cutscenes/StorybookSlideStage.cs) + [`storybook_slide.gdshader`](../scenes/cutscenes/storybook_slide.gdshader): Full-bleed aspect-safe cover framing, smooth pan/zoom without camera shake, plate-to-plate cross-fades, `FadeOutToStage(1.15f)` into 3D, and `fadeInOverStage` from 3D.
  - [`StorybookAtmosphereLayer`](../scenes/cutscenes/StorybookAtmosphereLayer.cs): Deterministic delta-driven 2D overlays (chasm embers/smoke, crypt water glints, lantern halos, storm ash, chimney hearth smoke, ascending dawn wisps) using Inspector-exported colors compliant with `scripts/palette_audit.py`.
- **Unified Word-Synced Captions:**
  - [`CutsceneCaptionBand`](../scenes/cutscenes/CutsceneCaptionBand.cs): Single caption overlay (`HeaderLabel` rows in `Alegreya` 44 px over a soft bottom `BottomScrim`) shared identically across 2D slides and 3D beats.
  - Uses exact word/sentence arrays from `CutsceneVoiceTrack` when `WordStartTimes.Length` matches the caption's whitespace-delimited words, scales proportionally if `duration` is shorter than the raw timeline (keeping simulated unit tests deterministic), and falls back to punctuation-aware heuristic pacing when no track is attached.
- **Input, Determinism & Palette:**
  - `CutscenePlayer` advances strictly via simulated `_Process(delta)` (never wall-clock ticks) so Movie Maker captures and headless GdUnit4 tests behave identically to interactive play.
  - `ui_accept` advances past the current storybook slide early; `ui_cancel` or the bottom-right `SkipButton` ends the cutscene cleanly.

---

## Authoring & Tuning Pipeline

Authored media lives under [`assets/custom-cutscenes/`](../assets/custom-cutscenes/) (`chronicle_plate_*.jpg` and `voices/*.ogg`) and is credited in [`assets/ATTRIBUTIONS.json`](../assets/ATTRIBUTIONS.json).

1. **Illustrate or update a chronicle plate** following the Nano Banana 3 sepia woodcut rules in [plate-prompts.md](../.agents/skills/game-cutscenes/references/plate-prompts.md).
2. **Edit dialogue lines** directly in [`opening_cutscene.tres`](../scenes/cutscenes/sequences/opening_cutscene.tres) or [`closing_dawn_cutscene.tres`](../scenes/cutscenes/sequences/closing_dawn_cutscene.tres) (`\n` separates displayed sentences).
3. **Synthesize & align British VO** using [`.agents/skills/game-cutscenes/scripts/generate_vo.py`](../.agents/skills/game-cutscenes/scripts/generate_vo.py) (`gemini-3.8-flash-tts` voice `en-gb-storyteller-4`, pitch-preserving `atempo` guard, stereo 48 kHz `.ogg`, and `gemini-2.5-flash` word alignment with `--sync-tres`).
4. **Re-import & verify:** Import via `scripts/godot.sh --headless --path "$PWD" --import` (restoring `project.godot` afterward), validate with `inspect_resource.gd`, audit colors via `scripts/palette_audit.py`, run `CutscenePlayerTest|RunLifecycleTest`, and confirm cross-fades and audio sync on Movie Maker MP4 captures (`capture_cutscene.gd`).
