---
name: game-cutscenes
description: >-
  Use when authoring, tuning, or re-recording Rogue Gauntlet opening and closing cutscenes:
  2.5D storybook chronicle plates (Nano Banana 3), Gemini British voiceover synthesis
  (gemini-3.8-flash-tts), acoustic word-timestamp alignment (gemini-2.5-flash),
  syncing CutsceneVoiceTrack data in sequence .tres files, and Movie Maker voiced captures.
---

# Rogue Gauntlet Cutscene Production

Authoring runbook for Rogue Gauntlet's opening and closing cutscenes. See [docs/cutscenes.md](../../../docs/cutscenes.md) for runtime C# architecture and narrative structure.

The two sequence resources are the **single source of truth** for captions, timings, and voice tracks:
- Opening (`~85 s`): [`opening_cutscene.tres`](../../../scenes/cutscenes/sequences/opening_cutscene.tres)
- Closing (`~73 s` across 6 realms + Dawn + Outro): [`closing_dawn_cutscene.tres`](../../../scenes/cutscenes/sequences/closing_dawn_cutscene.tres)

## Prerequisites

- **Python venv:** Use the main checkout's `.venv` (worktrees share it):
  ```bash
  PY=$(git rev-parse --path-format=absolute --git-common-dir)/../.venv/bin/python
  ```
- **API key:** `GEMINI_API_KEY` in environment, repo `.env`, or main checkout `.env`. Never print or commit keys.
- **Tools:** `ffmpeg` + `ffprobe` (Homebrew), and Godot Mono via `scripts/godot.sh`.

---

## 1. Authoring or Replacing Storybook Plates (2.5D Art)

Plates live under [`assets/custom-cutscenes/`](../../../assets/custom-cutscenes/) (`chronicle_plate_1_armageddon.jpg` .. `chronicle_plate_4_dawn_return.jpg`) and must be credited in [`assets/ATTRIBUTIONS.json`](../../../assets/ATTRIBUTIONS.json).

1. Read [references/plate-prompts.md](references/plate-prompts.md) for the locked **hand-inked dark-sepia woodcut** style anchor, composition rules, and existing plate briefs.
2. Keep every generated plate **16:9**, **text-free** (no baked captions or banners), and **dark and uncluttered along the bottom ~22%** so `CutsceneCaptionBand` (`Alegreya` 44 px) remains legible without covering focal art.
3. Keep later dungeon biomes unspoiled in opening slides (only `chronicle_plate_2_forgotten_ruins.jpg` uses a shallow 2-layer cutaway dissolving into pitch-black abyssal mist).
4. Keep visual motion subtle (`StartZoom`/`EndZoom` + `StartPan`/`EndPan` Ken Burns in `StorybookSlideProfile`, plus mood layers in `StorybookAtmosphereLayer`) — never add a lasting full-screen tremor to 2D slides, which was nauseating. Single jolts of about a second on a crash are fine (`CutsceneBeat.Shakes`).

---

## 2. Voiceover Synthesis & Word-Level Alignment

[`scripts/generate_vo.py`](scripts/generate_vo.py) reads captions directly from `opening_cutscene.tres` and `closing_dawn_cutscene.tres`, synthesizes British dark-fantasy narration via **`gemini-3.8-flash-tts`**, enforces pacing with pitch-preserving `ffmpeg atempo`, encodes 48 kHz stereo `.ogg` clips into `assets/custom-cutscenes/voices/`, aligns exact per-word start/end seconds with **`gemini-2.5-flash`**, and optionally updates `.tres` `CutsceneVoiceTrack` arrays and beat durations.

### Common Commands

```bash
PY=$(git rev-parse --path-format=absolute --git-common-dir)/../.venv/bin/python
S=.agents/skills/game-cutscenes/scripts/generate_vo.py

# 1. Inspect discovered clips, word counts, and current .ogg durations (offline, no API calls)
$PY $S --list

# 2. Audition a single beat to MP3 without modifying any repo files
$PY $S --audition opening_slide_1 --out-mp3 /tmp/rg-cutscenes-vo/audition.mp3

# 3. Re-synthesize specific edited beat(s) and sync timestamps into .tres
$PY $S --clip opening_slide_1 --force --sync-tres

# 4. Re-align existing .ogg clips without calling TTS (e.g. punctuation/timing tweak)
$PY $S --all --align-only --sync-tres

# 5. Full regeneration from scratch
$PY $S --all --force --sync-tres
```

### API & Audio Rules (Verified)

- **TTS endpoint & schema:** Call `v1beta/interactions` with `model: "gemini-3.8-flash-tts"`, `voice: "en-gb-storyteller-4"`, `"response_format": {"type": "audio"}` (do **not** use `response_modalities`), and `"annotations": [{"type": "speech_metadata", "style": "..."}]`.
- **Strict verbatim input:** Keep `text` strictly equal to the caption words joined by spaces. Never inject stage directions, bracketed tags, or narration notes into `text`, or TTS may speak them aloud.
- **Sentence chunking:** Separate multi-sentence slide lines with `\n` in `.tres` `Caption` strings so `CutsceneCaptionBand` reveals one sentence at a time and `SentenceEndTimes` matches line boundaries.
- **Pacing guard:** Because `gemini-3.8-flash-tts` does not expose a numeric `speaking_rate` parameter, `generate_vo.py` applies a pitch-preserving `ffmpeg atempo` filter (`<= 1.22x` on slides > 17.5 s; `<= 1.20x` on 3D beats > 6.2 s).
- **Ogg Vorbis encoding on Homebrew ffmpeg:** `libvorbis` is unavailable and native `vorbis` rejects mono input; encode with `-ar 48000 -ac 2 -strict -2 -c:a vorbis -b:a 160k`.
- **Word alignment:** Run `gemini-2.5-flash` against the **post-`atempo`** WAV bytes with `response_mime_type="application/json"` and the exact expected word list. Standalone punctuation tokens (such as `"—"`) are interpolated between neighbors so `len(WordStartTimes) == len(WordEndTimes) == word_count`.

---

## 3. Import, Resource Validation & Live Voiced Capture

Whenever new `.jpg` or `.ogg` assets or `.tres` edits land, run the full verification sequence:

```bash
# 1. Import new assets in Godot, then immediately restore project.godot if --import reorders shadow keys
scripts/godot.sh --headless --path "$PWD" --import
git checkout -- project.godot

# 2. Validate scenes, sequences, and C# color palette rules
scripts/godot.sh --headless --path "$PWD" --script .agents/skills/godot-mcp/scripts/inspect_resource.gd -- \
  res://scenes/cutscenes/cutscene_player.tscn \
  res://scenes/cutscenes/sequences/opening_cutscene.tres \
  res://scenes/cutscenes/sequences/closing_dawn_cutscene.tres
python3 scripts/palette_audit.py

# 3. Record deterministic 1080p60 voiced Movie Maker AVI into /tmp (never inside the repo)
mkdir -p /tmp/rg-cutscenes-capture
scripts/godot.sh --path "$PWD" --windowed --resolution 1920x1080 --fixed-fps 60 \
  --write-movie /tmp/rg-cutscenes-capture/opening.avi --quit-after 5350 \
  --script .agents/skills/game-cutscenes/scripts/capture_cutscene.gd -- opening

scripts/godot.sh --path "$PWD" --windowed --resolution 1920x1080 --fixed-fps 60 \
  --write-movie /tmp/rg-cutscenes-capture/closing.avi --quit-after 4650 \
  --script .agents/skills/game-cutscenes/scripts/capture_cutscene.gd -- closing

# 4. Transcode to TV-range BT.709 H.264 + AAC (preserve VO audio — never pass -an)
ffmpeg -y -i /tmp/rg-cutscenes-capture/opening.avi \
  -vf "scale=in_range=full:out_range=tv,format=yuv420p" \
  -colorspace bt709 -color_primaries bt709 -color_trc bt709 \
  -c:v libx264 -crf 18 -c:a aac -b:a 192k /tmp/rg-cutscenes-capture/opening.mp4
```

### Build & Automated Test Verification

Run Debug + `ExportRelease` builds and targeted GdUnit4 suites with SDK `10.0.301` and an isolated `TMPDIR` (required when running in a worktree or alongside `.NET 11`):

```bash
/usr/local/share/dotnet/dotnet /usr/local/share/dotnet/sdk/10.0.301/MSBuild.dll "Rogue Gauntlet.sln" -m:1
/usr/local/share/dotnet/dotnet /usr/local/share/dotnet/sdk/10.0.301/MSBuild.dll "Rogue Gauntlet.csproj" -p:Configuration=ExportRelease -m:1

mkdir -p /tmp/gdu-cutscene
GODOT_BIN="/Applications/Godot_mono.app/Contents/MacOS/Godot" \
TMPDIR=/tmp/gdu-cutscene/ \
  /usr/local/share/dotnet/dotnet /usr/local/share/dotnet/sdk/10.0.301/dotnet.dll test \
  "Rogue Gauntlet.csproj" --settings .runsettings --no-build \
  --filter "FullyQualifiedName~CutscenePlayerTest|FullyQualifiedName~RunLifecycleTest"
```

---

## Pitfalls Checklist

- **`project.godot` diff noise:** `godot.sh --headless --import` strips `positional_shadow/atlas_size.mobile` and reorders `.mobile` subdiv entries; always run `git checkout -- project.godot` afterward.
- **Slide sounds and music belong to the audio system:** a sequence has one Story `SoundCueProfile` as its `Soundtrack`, mixed by a `STORY` recipe in `scripts/mix_sounds.py`, and a `MusicProfile`. Run the mix again after changing a beat's duration. Let sounds lead their picture and carry over cuts, or the story feels like a slideshow. Never add players to `cutscene_player.tscn`. Use recordings only: no generated wind or birds, swooshes or bells.
- **No `-an` on final captures:** Movie Maker records audio directly into the `.avi`; omitting `-c:a aac` strips narration, whereas copying raw MJPEG PCM fails QuickTime/browser playback.
- **Keep takes out of Git:** Movie Maker `.avi` files are multiple GBs; stage them in `/tmp` or the conversation scratch directory.
- **Verify cross-fades visually:** Extract stills around Slide 3 → 3D Garrison (`~54–56 s`) and 3D Dawn → Outro Slide 4 (`~56–58 s`) to confirm smooth blends with no black frames.
