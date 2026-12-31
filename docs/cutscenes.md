# Cutscenes and World-Anchor Climax

Rogue Gauntlet opens and closes each run with in-engine cutscenes that blend illustrated 2.5D storybook chronicle plates with live 3D dungeon cinematography, British dark-fantasy voiceover (`gemini-3.8-flash-tts`), and unified word-by-word captions.

For the repeatable step-by-step commands to generate or re-tune plates, voice clips, word timestamps, and Movie Maker preview captures, see the [cutscenes skill](../.agents/skills/game-cutscenes/SKILL.md).

---

## Stage lighting

The [title screen](user-interface.md#front-end) and both live 3D sequences share [stage_environment.tres](../scenes/cutscenes/stage_environment.tres), [stage_lights.tscn](../scenes/cutscenes/stage_lights.tscn) and the [vignette](../scenes/cutscenes/stage_vignette.gdshader). The vignette sits below the plates, captions and controls. The camera sets depth of field per shot.

The opening uses the title’s gate. The wide shot silhouettes the hero against the threshold. For the reverse close-up the gate spots give way to a warm key and blue rim. The crossing cuts the backlight and reveals darkness. The ending lets the traveling lights illuminate the empty rooms, then brings the portrait lights back at the stair landing under a softer dawn sun.

## Narrative Flow

1. **Opening (`MainMenu` → [`opening_cutscene.tres`](../scenes/cutscenes/sequences/opening_cutscene.tres) → Depth 1):**
   - **Fade-In & Chronicle Slides 0–8 (`StorybookSlideStage`):** `GameSession` fades the Main Menu to black (`LoadingScreen.BlackCurtain`) and slowly reveals Opening Beat 0 (`chronicle_plate_0_peaceful_kingdom.jpg`), followed by 8 additional hand-inked dark-sepia woodcut plates (`0b`, `0c`, `1a`, `1`, `1d`, `2`, `2b`, `3`) telling the rise, fall, forgotten strata, and awakening of the Long Night. Slide 0c fades town and clouds to pure black via `EndlessDark` while holding twin eyes bright before hard-cutting into `1a`; Slide 2 (`chronicle_plate_2_forgotten_ruins.jpg`) pans upward from buried strata to the sunlit town above.
   - **Direct 2D → 3D Cross-Fade (`FadeOutToStage`):** Slide 3 (`chronicle_plate_3_awakening.jpg`, centered opposing motion toward the Garrison archway) cross-fades cleanly into the live 3D Garrison Descent Gate (`cutscene_descent_gate.tscn`) with no cut to black.
   - **3D Garrison Beats 1–3 (`CutsceneStage`):** The chosen class stands on the threshold in starting gear in a heroic low-angle standoff silhouette (`HeroStandoffPose`), performs a centered skeptical squint, blink, and downward stair gaze, and marches continuously (`WalkNaturalSpeed = 1.5 m/s`) into the swallowing threshold darkness (`EnterDarkness`) of Depth 1.
   - **Depth 1 Entrance Arrival (`ClosingDoorLightBeam` & `RealmBanner`):** On a fresh run's first descent into Depth 1, a one-time rectangular doorway spotlight and light slit (`closing_door_light_beam.tscn`) cast the hero's tall shadow onto the opposing dungeon wall, hold briefly, and swing shut with a soft impulse and a slam that echoes through the halls; `RealmBanner` announces `"The Garrison"` and each subsequent new realm's first floor.
2. **Depth 25 Climax (`WorldAnchor` in `anchor_chamber`):**
   - Defeating the Horned Demon in the Sanctum unseals the **Anchor Chamber** (`boss_anchor.tres` via `lava_islands_boss.tres`), housing a monumental **Vertical Iron Capstan** over a magma well pinned by a cyan-gold **Crystal Keystone**.
   - Interacting with the capstan triggers the hero's default swing/cast, shatters the crystal in a cyan-gold flash, releases spiraling healing wisps upward, cools the magma pit, and starts the closing sequence. The blow's sound [runs on into it](audio-system.md#story-music).
3. **Closing ([`closing_dawn_cutscene.tres`](../scenes/cutscenes/sequences/closing_dawn_cutscene.tres) → `EndScreen`):**
   - **All-Realms Healing Montage (3D Beats 1–5):** Rapid upward camera journey through `Sanctum`, `Cathedral`, `Mines`, `Sewer`, and `Prison`, each shrouded in darkness dynamically lit by ascending wisp lights while loose ceiling stones settle.
   - **Garrison Dawn Arrival (3D Beats 6–7):** Wearing the run's endgame armor with weapons hidden (`HideWeapons = true`), the hero climbs the sunlit stairs, strikes a triumphant pose (`Cheer`) paired with a class-specific voice kicker (`barbarian`, `knight`, `mage`, `rogue`, or `default`), and pulls back into morning light.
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
  - [`StorybookSlideStage`](../scenes/cutscenes/StorybookSlideStage.cs) + [`storybook_slide.gdshader`](../scenes/cutscenes/storybook_slide.gdshader): Full-bleed aspect-safe cover framing, smooth pan/zoom, short jolts (`CutsceneBeat.Shakes`) that leave the captions still, plate-to-plate cross-fades, `FadeOutToStage(1.15f)` into 3D, and `fadeInOverStage` from 3D.
  - [`StorybookAtmosphereLayer`](../scenes/cutscenes/StorybookAtmosphereLayer.cs): Deterministic delta-driven 2D overlays (chasm embers/smoke, crypt water glints, lantern halos, storm ash, chimney hearth smoke, ascending dawn wisps) using Inspector-exported colors compliant with `scripts/palette_audit.py`.
- **Unified Word-Synced Captions, Music & Beat SFX:**
  - [`CutsceneCaptionBand`](../scenes/cutscenes/CutsceneCaptionBand.cs): Single caption overlay (`HeaderLabel` rows in `Alegreya` 44 px over a soft bottom `BottomScrim`) shared identically across 2D slides and 3D beats.
  - Uses exact word/sentence arrays from `CutsceneVoiceTrack` when `WordStartTimes.Length` matches the caption's whitespace-delimited words, offset by `StorybookSlideProfile.TextDelaySeconds` so slide arrival and black-curtain reveals finish before narration begins (while scaling proportionally if `duration` is shorter than the delayed timeline in fast unit tests), and falls back to punctuation-aware heuristic pacing (capped at 1.0× speed) when no track is attached.
  - `CutsceneSequence.Music` is a looping `MusicProfile`, and `CutsceneSequence.Soundtrack` is one Story `SoundCueProfile` as long as all its beats, from [`scenes/cutscenes/sounds/`](../scenes/cutscenes/sounds/). `CutscenePlayer` owns only the narrator's voice; the session's [audio system](audio-system.md#story-music) plays both and dips the music under the narrator.
  - **Cut like a film:** a sound may begin before its picture or run on under the next, such as the crash before the earth opens, the birds before the green land and the rolling ground under the whole fall. A `CutsceneShake` with a negative `At` jolts the picture before its own beat. Keep shakes to single blows of about a second; a lasting tremble on a full-screen picture is nauseating, so the soundtrack carries it.
  - `CutscenePlayer` mirrors `TextDelaySeconds` on `VoicePlayer` playback (`IsVoicePending`) on simulated delta time. [`ClosingDoorLightBeam`](../scenes/levels/stairs/ClosingDoorLightBeam.cs) sounds Depth 1's closing doorway through its `CloseCue` and `SlamCue`.
- **Input, Determinism & Palette:**
  - `CutscenePlayer` advances strictly via simulated `_Process(delta)` (never wall-clock ticks) so Movie Maker captures and headless GdUnit4 tests behave identically to interactive play.
  - `ui_accept` advances past the current storybook slide early; `ui_cancel` or the bottom-right `SkipButton` ends the cutscene cleanly.

---

## Authoring & Tuning Pipeline

Authored media lives under [`assets/custom-cutscenes/`](../assets/custom-cutscenes/) (`chronicle_plate_*.jpg` and `voices/*.ogg`) and is credited in [`assets/ATTRIBUTIONS.json`](../assets/ATTRIBUTIONS.json).

1. **Illustrate or update a chronicle plate** following the Nano Banana 3 sepia woodcut rules in [plate-prompts.md](../.agents/skills/game-cutscenes/references/plate-prompts.md).
2. **Edit dialogue lines** directly in [`opening_cutscene.tres`](../scenes/cutscenes/sequences/opening_cutscene.tres) or [`closing_dawn_cutscene.tres`](../scenes/cutscenes/sequences/closing_dawn_cutscene.tres) (`\n` separates displayed sentences).
3. **Synthesize & align British VO** using [`.agents/skills/game-cutscenes/scripts/generate_vo.py`](../.agents/skills/game-cutscenes/scripts/generate_vo.py) (`gemini-3.8-flash-tts` voice `en-gb-storyteller-4`, pitch-preserving `atempo` guard, stereo 48 kHz `.ogg`, and `gemini-2.5-flash` word alignment with `--sync-tres`).
4. **Mix the soundtrack** with `scripts/mix_sounds.py opening` or `closing anchor` ([recipes](../scripts/mix_sounds.py)), from recordings only and quieter than the narrator. It reads the beats' durations from the sequence, so run it again after changing one.
5. **Re-import & verify:** Import via `scripts/godot.sh --headless --path "$PWD" --import` (restoring `project.godot` afterward), validate with `inspect_resource.gd`, audit colors via `scripts/palette_audit.py`, run `CutscenePlayerTest|RunLifecycleTest`, and confirm cross-fades and audio sync on Movie Maker MP4 captures (`capture_cutscene.gd`).
