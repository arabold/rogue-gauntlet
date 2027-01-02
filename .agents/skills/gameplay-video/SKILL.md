---
name: gameplay-video
description: >
  Use when making a trailer, teaser, gameplay clip or social video of Rogue Gauntlet: staging shots with the in-engine
  shot recorder, recording them deterministically under Movie Maker, reviewing takes on contact sheets and cutting
  the video with zoom-punch transitions, monster grids, titles and the menu's end card. Holds the editing style the
  user signed off on and the staging pitfalls that cost re-takes.
---

# Gameplay video

The game films itself: [`shot_recorder.tscn`](../../../scenes/debug/recording/shot_recorder.tscn) plays a JSON
timeline of debug-tool and input steps in a world, and Godot's Movie Maker writes every frame at a fixed rate, so a
take is the same every time it is recorded. Edit in post, never in the engine: [`scripts/video.py`](scripts/video.py)
cuts takes frame by frame from a cut list. The step reference lives in the
[debug README](../../../scenes/debug/README.md#recording-footage), the cut format in `video.py`'s docstring.

## Record and cut

```bash
W=<scratchpad>/video     # takes are GBs of MJPEG: never inside the repo
S=.agents/skills/gameplay-video/scripts
PY=$(git rev-parse --path-format=absolute --git-common-dir)/../.venv/bin/python   # the main checkout's venv
$S/record_shots.sh $W $($PY $S/video.py shots <cut.json>)
$PY $S/video.py cut $W <cut.json> --gif
```

A take records in about 25 s; the render takes about 4 s per second of video. Output: `$W/<cut>.mp4` (1080p60, H.264)
and `$W/<cut>.gif`. Needs `ffmpeg` (Homebrew) and the main checkout's `.venv` (Pillow, numpy); a worktree has none of
its own.

## Workflow for a new video

1. **Beats first.** Agree the structure and the beats with the user before recording (one question, a few options).
2. **Stage shots** as JSON in `scenes/debug/recording/shots/`: a world (`floor` seed/depth, `room` of a realm,
   combat `arena`, `map` harness) and steps in video seconds. The spell review shots there show the format.
3. **Record** with `record_shots.sh <workdir> <names>`. It prints errors per take and writes a sheet every 0.5 s.
4. **Review** each `<workdir>/out/<name>.png` with Read. Note the good windows in shot time; re-stage and re-record
   what misses. Finer sheets: `video.py sheet <workdir> <name> --every 0.2`.
5. **Cut** in a cut JSON (format in `video.py`'s docstring), render, then check the whole video on a 2 fps contact
   sheet (`ffmpeg -i x.mp4 -vf fps=2,scale=320:-1 f%03d.jpg`, tiled with Pillow) and a few full-size frames before
   sending. Send the MP4 with SendUserFile.
6. **Keep no stale footage scripts:** a video's shots and cut are tied to the spells, monsters and rooms of their day.
   Delete them once the game has moved on, and stage the next video fresh.

## Editing style (agreed with the user)

- **Fast hard cuts**, 0.5–1.6 s each, for a ~20 s gameplay hook, then a short "how it's made" act (a pull-back over a
  generated floor, floor flips, the class grid, monster grids) and the card: about 40 s in all.
- **Transitions are post effects**: zoom-blur punch in (`enter: zoom`), white flash on impacts (`flash`, with
  `shake`), fade through black for a change of mood (`black`), zoom-blur rush out at the end of an act
  (`exit: zoom`).
- **Close-ups stay short and are never eased** in-engine: slow zooms onto models show their flaws. Frame close in
  the shot, cut in hard, cut out fast.
- **No repeats**: never the same cast twice, and space same-element spells (fire, fire, fire reads as one beat).
- **Titles only, no subtitles**: "Every floor is generated", "Dozens of monsters". Lower left, header font, gold.
- **Generated floors punch in** (`pulse`) close and off-centre on each flip, even cutting parts off; the map harness
  frames them small.
- **Monster roster** as 3×2 grids of six monsters each fighting an unseen hero, tiles popping in one by one.
- **Every class shows**: the hook's shots are spread over the four classes (spells on the Mage), and a 2×2 grid
  shows each class fighting, three-quarters from the front.
- **No debug-overlay act**: the user cut "under the hood" (navigation grid, hit volumes); it did not fit.
- **End card**: the main menu's title logo and the theme fonts, tagline and repo link, over the last take blurred.

## Staging pitfalls

- **One take at a time.** A take that caught stray input once opened the run menu, paused the game and wrote 2 GB
  until killed; `godot.sh` now records in the background, out of reach of the keyboard and mouse. The recorder now ends on time even if paused, but check sheets for menus.
- **Windowed only.** Headless renders blank. The log's `SHOT_START frame=N` (about 90) is the timeline's first frame;
  every time in shots, sheets and cuts counts from it.
- **Room harness doors block the hero**: put `doors` at 0. Room ids differ by realm (the Sewer has no `hall`;
  `cistern_hall` is its big room); pick from the room harness's picker.
- **`spawn` lands ahead of the hero**, along its facing: `teleport` and `face` first, or monsters spawn into walls and
  props and the camera sees their backs.
- **Dress the hero**: a shot without `class` shows the Barbarian's model without its gear, the player scene's own.
  A `give` equips over the class's kit: the Rogue holds its dagger until given a crossbow.
- **Turn the camera, not the fight**: the camera never changes what happens, so when a monster steps in front of the
  hero, change the `yaw` and record again. A hero facing `[1, 1]` shows its three-quarter front at `yaw` 110.
- **Arrivals look odd in a clip**: set `"animate": true` on `spawn` only to film the entrance itself. Otherwise spawn
  before the clip's in-point and outside the frame, and let the monsters walk in: they appear at once without
  `animate`, and skeletons always rise out of the ground.
- **A floor's own monsters join in**: a spitting slime's pool once tinted a whole take with the poison overlay.
  `kill_all` at 0, before the shot's own `spawn`, clears them (the hero may level up from it, well before the in-point).
- **The lava realm is the Sanctum** (depth 24 and up): rooms stand on islands, joined by bridges over the lava, so
  `goto` the `exit` from the `entrance` and stop on a bridge.
- **Camera `focus: enemy` follows the nearest monster**: a summoner (Medusa's snakes, the Demon's imps) drags the
  frame onto its summons. Use a monster that summons nothing, `between`, or a `target` step naming the monster's scene (a boss among its escorts: `{"do": "target", "path": "stone_golem"}`).
- **The arena turns monster AI off**: add `ai` to make them fight. For a roster tile also `hide_hero` (the model
  only) and `invulnerable`; the hero's light still lights the monster. Frame it at pitch 30, from `size` 3.5 and `lift`
  1 for a small monster to `size` 8 and `lift` 2.4 for a giant; record at 1920×1080 and the grid crops the middle.
- **Signature moments need triggers**: the Vampire Overlord transforms at half health (`hurt` 0.51); staff spells
  cast on `secondary_action`; slow motion is `timescale`, eased, while the timeline keeps video time.
- **Some casts miss** or hit a wall. Always check the sheet before cutting.
- **A take repeats only on the same game**: new encounters, AI or attack rules move its moments. After an update, compare
  each clip's window old against new and retime the cut.
- **Plates and x-ray**: the hidden interface takes names, bars and interaction prompts ("Close Door") with it; `"plates": true` brings them back (a boss's name and bar), `"xray": false` hides the outlines through walls.
- **One build can still drift**: one in three runs of a sewer shot moved its rats differently. Check every take on its
  sheet, and record again if a moment moved.

## Post pitfalls

- Movie Maker's MJPEG is full range; `video.py` converts to TV range BT.709, otherwise the MP4 plays washed out.
- Read shows only a GIF's first frame: review motion on contact sheets.
- Takes, sheets and renders go to the scratchpad or a temp dir, never into the repo.
