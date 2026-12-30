---
name: game-music
description: >-
  Use when creating, changing, looping or replacing Rogue Gauntlet music: the shared theme, realm and boss
  arrangements with Google Lyria (lyria-4), seamless loop cutting, drum and loudness fixes, listening pages,
  Ogg Vorbis export, and MusicProfile wiring.
---

# Rogue Gauntlet Music Production

We write the melody and chords. Lyria only arranges them, so every track shares one theme. See [docs/music.md](../../../docs/music.md) for the theme, the current tracks, the direction and what was rejected, and [the audio system](../../../docs/audio-system.md) for playback.

- [`tracks/theme.json`](tracks/theme.json): the 8-bar melody and its chords. Changing it changes every later track.
- `tracks/<track>.json`: tempo, block plan, prompt, output file, and the source of the approved take.
- [`scripts/music.py`](scripts/music.py): the stages below. `--help` describes them.

## Prerequisites

- **Python:** the main checkout's `.venv` (`numpy`, `scipy`, `requests`).
- **API key:** `GEMINI_API_KEY` in the environment or `.env`, found by the cutscene skill's loader. Never print, copy or commit it.
- **Tools:** Homebrew `ffmpeg` for measuring, and Blender, whose FFmpeg has the Vorbis encoder that Homebrew's lacks.

## Make a track

```bash
PY=$(git rev-parse --path-format=absolute --git-common-dir)/../.venv/bin/python
S=.agents/skills/game-music/scripts/music.py

$PY $S sketch theme_battle             # plain synth version of our notes
$PY $S generate theme_battle --spend   # PAID: about $0.10 per take
$PY $S loop theme_battle               # seamless loop, softer drum, -16 LUFS
$PY $S check theme_battle              # is the theme there, are level and join sound
$PY $S page theme_exploration theme_battle   # /tmp/rg-music/listen.html, to send to the user
$PY $S export theme_battle             # only after approval: writes assets/custom-music/
```

Work files stay in `/tmp/rg-music/<track>/`. Pass `--work <dir>` to keep them somewhere durable. `loop`, `check` and `page` need the take or loop there, and a cleaned temp folder loses it.

1. **Look in the library first:** [docs/music.md](../../../docs/music.md#library) lists finished takes the game does not use yet.
2. **Copy a track file** and change `title`, `bpm`, `output` and the prompt. Name files subject first, such as `sewer_exploration`.
3. **Get the user's OK for the cost**, then generate. `--spend` stands for that OK. A take cannot be reproduced: Lyria has no seed.
4. **Let the user judge by ear.** An agent cannot hear the result, so say what was measured and what was only requested. Ask about the tune and the instruments separately, and accept plain words such as "too sad" or "the drum annoys me".
5. **Fix small things without a new take** where possible: `soften_drum_db` turns down hits below 110 Hz by up to that many dB, then run `loop` again.
6. **Export, then wire it in** (below). Export a good take that has no place yet too, with `output` in `assets/custom-music/library/`, and add it to the library table: the work folder does not last.

## Track file

- `plan`: 8-bar blocks. `theme` plays the whole melody, `head` its first half, `rest` only chords. The number shifts the melody in semitones. The rests keep a looping track from getting tiring.
- `loop_bars`: 64 of the 72 bars. The last block must repeat the first, because the loop joins them.
- `pulse`: driving eighth notes instead of held chords, for battle.
- `tracks/early_takes.json` only records the prompts of six older takes; the stages cannot run it.
- `source`: written by `generate`. Commit it with the approved audio.

## Prompt rules

- **Open with "Keep this instrumental sketch intact on its exact timeline: the same melody notes, chords, BPM tempo and key."** This makes Lyria arrange our notes. Asking for something "inspired by" the sketch makes it compose its own.
- **Name three or four instruments and say "use only these".** Longer lists blurred together and the user found them too busy.
- **Say which instrument carries the melody**, and ask for no new melody between the phrases.
- **Exclude what breaks a loop or distracts:** build-up, climax, cymbal crashes, risers, ending, slowing down, lyrics, lead singer.
- **Wordless choir** works when the prompt asks for vowels such as 'ooh' or 'ah'. The sketch itself must stay instrumental, or the API rejects it.
- **Words set the mood:** "melancholic" with 60–72 BPM came out slow and sad. Never name an artist, a game or an existing song.

## Wire it in

1. Import, set `loop=true` and `bpm` in the new `.ogg.import`, import again, and run `git checkout -- project.godot` if it was clean before. The first import can log load errors for the new files; the second must not.
   ```bash
   scripts/godot.sh --headless --path "$PWD" --import
   ```
2. Add a `MusicProfile` under `scenes/audio/music_profiles/`. Exported loops sit at -16 LUFS, so start with `GainDb` -8 for exploration and -7 for battle.
3. Assign it: `MusicController.MenuMusic`, `ExplorationMusic` or `BossMusic` in `audio_controller.tscn` for everyone, `MonsterDefinition.BossMusic` for one gatekeeper, or `CutsceneSequence.Music` for a story sequence.
4. Update [ATTRIBUTIONS.json](../../../assets/ATTRIBUTIONS.json) and the tables in [docs/music.md](../../../docs/music.md).
5. Build, then run `CombatAudioTest`, `GatekeeperEntranceTest` and `CutscenePlayerTest`.

## Pitfalls

- **Length must match exactly.** `export` fails if encoding changed the sample count, since padding is heard as a gap. Homebrew's native `vorbis` encoder is experimental, so do not use it for music.
- **`check` finds notes, not beauty.** It compares the melody's notes with shuffled versions of themselves. Above about 90% at most entries means the theme is there. Plucked instruments with long echoes score lower.
- **Lyria edits by `previous_interaction_id`** expire after 55 days. After that, start from the track file.
- **Keep raw takes and pages out of Git.** Commit only exported `.ogg` files: the tracks in use and the library, whose `.gdignore` keeps it out of the game.
