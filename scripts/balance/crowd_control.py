#!/usr/bin/env python3
"""
Crowd control, wards and marks measured in the combat harness, for the balance model in params.py: MAGIC `freeze`,
POISE `hold`, the push's price (`spells.push_seconds`), how many hits a ward soaks, and EXPOSED `follow`. `simulate.py calibrate`
reads these traces too.

Each scenario stages a pack of three monsters spawned 4 m around the hero in segments: every `spawn` starts one, and
its window opens WARMUP seconds later, when the first cast lands; each command in it is one cast.

- `crowd_control.json`: the hero never attacks and takes no damage (`hero_invulnerable`), so the monsters attack at
  their own rhythm. One segment per condition, a cast every 5 s: none (the baseline), a push of 0.5, 3 or 5 m straight
  away from the hero (`push`) and a freeze of 1 or 3 s (`status`) against orc warriors; none, a 3 m push and a poise
  break (`stagger`) against skeleton warriors (who guard only against a hero who attacks; orc warriors have no poise).
  Pushes and staggers land as a hero area contact with a token hit, so they interrupt as a spell's would. A cast
  prevents the monster-seconds of attacks the pack would have spent on the hits it no longer lands, at the baseline's
  hits per monster-second. Combat rolls barely change the monsters' timing, so seeds differ little and their spread
  understates the error; the casts' phase against the monsters' swings varies over a segment instead.
- `ward_absorb.json`: the hero holds a tier 1 wand (level 1 spells) and takes the hits; it casts Stone Ward, then
  Frost Ward, every 8 s (`reset` refills health and mana before each cast). A ward lasts from its release to the first
  hit it no longer fully absorbs.
- `mark_follow.json`: the hero casts Fire Nova at the pack, which marks every monster it damages for 4 s, then fires
  the wand at whatever stands in front until the next segment.

Run each scenario headless for several seeds from the repository root (about 45 s a seed for crowd_control.json),
then read the traces:

    for seed in 1 2 3 4 5 6; do
      /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --fixed-fps 60 --path "$PWD" \\
        res://scenes/debug/combat/combat_harness.tscn -- --combat-seed=$seed --combat-log=/tmp/cc-$seed.jsonl \\
        --combat-script="$PWD/scenes/debug/combat/scenarios/crowd_control.json" --combat-frames=65880 &
    done; wait
    python3 scripts/balance/simulate.py calibrate /tmp/cc-*.jsonl

ward_absorb.json runs 9,840 frames and mark_follow.json 4,320; the reader takes any mix of traces. A crowd-control
trace runs to about 160 MB, so the reader keeps only the records it uses rather than caching whole traces through
simulate.records.
"""
from __future__ import annotations

import argparse
import json
import math
import os
import re
import statistics
import sys
from collections import defaultdict
from functools import cache
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from analyze_combat_trace import analyze  # noqa: E402
import params as P  # noqa: E402
import simulate as S  # noqa: E402
import spells as SP  # noqa: E402

# Seconds from a segment's spawn to its first cast; the measured window opens here in every segment, baselines too. A
# scenario's frame-zero commands run on the first tick, a frame late, so the window opens a little early.
WARMUP = 2.0 - 1 / 30
# Harness commands that cast an effect on every living monster, and those that make the hero act: a segment where the
# hero acted measures something else (a ward, a mark) and never counts for crowd control.
EFFECTS = ("push", "stagger", "status")
HERO_ACTIONS = ("attack", "secondary", "press_primary", "press_secondary", "press_dodge", "dodge", "guard", "move")
# Events the readers use; other records are skipped before they are parsed.
_EVENTS = ("harness.", "item.equipped", "damage.resolved", "attack.started", "attack.spell_released", "actor.died",
           "run.ended")


def staged(path) -> bool:
    """Whether a trace ran one of the scenarios above, which make the hero untouchable while they stage an effect."""
    with open(path) as lines:
        return any('"command":"hero_invulnerable"' in line for line in lines)


@cache
def events(path) -> tuple:
    """
    The records of a trace the readers use, in order, once the trace validates as complete; the rest (per-frame actor
    states and effects) are skipped before they are parsed.
    """
    analyze(Path(path), require_complete=True)
    with open(path) as lines:
        return tuple(json.loads(line.removeprefix("COMBAT ")) for line in lines
                     if any(f'"event":"{name}' in line for name in _EVENTS))


def is_monster(node: str) -> bool:
    """Whether a damage owner is one of the arena's monsters rather than the hero, the harness or nothing."""
    return bool(node) and not S.is_hero(node) and "/CombatHarness/" in node + "/"


def segments(path) -> list[dict]:
    """
    One trace's segments, each from a `spawn` to the next: the monster scene and how many spawned, its effect casts
    (command, path, value) and their times, and from WARMUP after the spawn the monsters' hits on the hero (whatever
    their outcome), the attacks they started, whether the hero acted, and its length.
    """
    found, current, end = [], None, 0.0
    for record in events(path):
        event, data, time = record["event"], record["data"], record["time"]
        end = time
        if event == "harness.spawned" and not data["scene"].endswith("combat_practice_target.tscn"):
            if current is None or current["spawned_at"] != record["frame"]:
                current = dict(path=str(path), scene=data["scene"], spawned_at=record["frame"], start=time + WARMUP,
                               monsters=0, effect=None, casts=[], hits=0, attacks=0, died=0, acted=False)
                found.append(current)
            current["monsters"] += 1
        elif current is None:
            continue
        elif event == "harness.command" and data["command"] in HERO_ACTIONS:
            current["acted"] = True
        elif time < current["start"]:
            continue
        elif event == "harness.command" and data["command"] in EFFECTS and data["accepted"]:
            current["effect"] = (data["command"], data["path"], data["value"])
            current["casts"].append(time)
        elif event == "damage.resolved" and S.is_hero(record["actor"]) and is_monster(data.get("owner", "")):
            current["hits"] += 1
        elif event == "attack.started" and not S.is_hero(record["actor"]):
            current["attacks"] += 1
        elif event == "actor.died" and not S.is_hero(record["actor"]):
            current["died"] += 1
    for this, following in zip(found, found[1:] + [None]):
        this["seconds"] = (following["start"] - WARMUP if following else end) - this["start"]
    return found


def condition(segment: dict) -> tuple:
    """The condition a segment measured: its monster and effect, None for the baseline."""
    return segment["scene"], segment["effect"]


def label(key: tuple) -> str:
    """A condition as `orc_warrior push 3 m` or `orc_warrior baseline`."""
    scene, effect = key
    name = Path(scene).stem
    if effect is None:
        return f"{name} baseline"
    command, path, value = effect
    if command == "push":
        return f"{name} push {value / 100:g} m"
    if command == "stagger":
        return f"{name} stagger {value:g} poise"
    return f"{name} {Path(path).stem} {value / 1000:g} s"


def prevented(paths) -> dict[tuple, dict]:
    """
    Per condition, the monster-seconds of attacks one cast prevents: the pack's monster-seconds less those its hits
    take at the baseline's hits per monster-second (the same monster's baseline segments, pooled), over the casts.
    With it: casts, hits per monster-second, the standard error across traces, the same reckoned from attacks started
    rather than hits landed, and what it implies for the model: `freeze` = monster-seconds per frozen monster-second,
    `hold` = monster-seconds per second of a break's stagger (the monster's BreakStaggerDuration), and for a push the
    monster-seconds each monster lost beside the model's: the seconds the push carries it and walks it back at the
    standard monster's speed (the arena has no walls to cut a push short).
    """
    by_condition = defaultdict(list)
    for path in paths:
        for segment in segments(path):
            if segment["acted"]:
                continue
            if segment["died"]:
                print(f"warning: {segment['path']}: {label(condition(segment))} lost {segment['died']} monsters",
                      file=sys.stderr)
            by_condition[condition(segment)].append(segment)

    def rate(group, field):
        return sum(s[field] for s in group) / sum(s["monsters"] * s["seconds"] for s in group)

    def per_cast(group, base, field):
        casts = sum(len(s["casts"]) for s in group)
        return sum(s["monsters"] * s["seconds"] - s[field] / base for s in group) / casts

    results = {}
    speed = P.ARCHETYPES["standard"]["speed"]
    for key, group in by_condition.items():
        scene, effect = key
        baseline = by_condition.get((scene, None))
        result = dict(label=label(key), segments=len(group), casts=sum(len(s["casts"]) for s in group),
                      monsters=group[0]["monsters"], seconds=sum(s["seconds"] for s in group), hit_rate=rate(group, "hits"))
        results[key] = result
        if effect is None or not baseline:
            continue
        base_hits, base_attacks = rate(baseline, "hits"), rate(baseline, "attacks")
        result["prevented"] = per_cast(group, base_hits, "hits")
        result["prevented_attacks"] = per_cast(group, base_attacks, "attacks")
        by_trace = defaultdict(list)
        for s in group:
            by_trace[s["path"]].append(s)
        samples = [per_cast(g, base_hits, "hits") for g in by_trace.values()]
        result["error"] = statistics.stdev(samples) / math.sqrt(len(samples)) if len(samples) > 1 else float("nan")
        each = result["prevented"] / result["monsters"]
        command, _, value = effect
        if command == "status":
            result["freeze"] = each / (value / 1000)
        elif command == "stagger":
            result["hold"] = each / break_seconds(scene)
        else:
            result["each"] = each
            result["model"] = SP.carry_seconds(value / 100) + value / 100 / speed
    return results


def break_seconds(scene: str) -> float:
    """The BreakStaggerDuration of the poise definition a monster scene points at (PoiseDefinition's 1.2 when unset)."""
    root = Path(__file__).resolve().parents[2]
    text = (root / scene.removeprefix("res://")).read_text()
    poise = re.search(r'path="res://([^"]+_poise\.tres)"', text)
    found = re.search(r"BreakStaggerDuration = ([\d.]+)", (root / poise.group(1)).read_text()) if poise else None
    return float(found.group(1)) if found else 1.2


def wards(paths) -> dict[str, dict]:
    """
    Per ward spell the hero cast: casts, the monster hits each cast absorbed and the seconds it lasted, from its release
    to the first hit it let through, and how many casts the next one or the segment's end cut short (`open`). The
    hit it let through counts for the share it absorbed: one less its damage over the trace's mean unwarded hit.
    """
    found = defaultdict(lambda: dict(casts=0, absorbed=0.0, seconds=0.0, open=0))
    for path in paths:
        casts, hits, spawns = [], [], []
        for record in events(path):
            event, data, time = record["event"], record["data"], record["time"]
            if event == "attack.spell_released" and S.is_hero(record["actor"]) and data["cast"] \
                    and data["spell"].endswith("Ward"):
                casts.append((time, data["spell"]))
            elif event == "damage.resolved" and S.is_hero(record["actor"]) and is_monster(data.get("owner", "")):
                hits.append((time, data["outcome"], data["damage"]))
            elif event == "harness.command" and data["command"] == "spawn":
                spawns.append(time)
            elif event == "run.ended":
                spawns.append(time)
        stops = sorted([t for t, _ in casts] + spawns)
        lives = []
        for start, spell in casts:
            stop = next((t for t in stops if t > start), math.inf)
            absorbed, broke = 0, None
            for time, outcome, damage in hits:
                if start < time <= stop:
                    if outcome == "Absorbed":
                        absorbed += 1
                    elif outcome == "Damaged":
                        broke = (time, damage)
                        break
            lives.append((start, spell, absorbed, broke, stop))
        warded = [(start, broke[0] if broke else stop) for start, _, _, broke, stop in lives]
        unwarded = [d for t, o, d in hits if o == "Damaged" and not any(a < t <= b for a, b in warded)]
        mean_hit = statistics.mean(unwarded) if unwarded else math.nan
        for start, spell, absorbed, broke, stop in lives:
            w = found[spell]
            w["casts"] += 1
            if broke:
                w["absorbed"] += absorbed + min(1.0, max(0.0, 1 - broke[1] / mean_hit))
                w["seconds"] += broke[0] - start
            else:
                w["absorbed"] += absorbed
                w["seconds"] += stop - start
                w["open"] += 1
    for w in found.values():
        w["hits"] = w["absorbed"] / w["casts"]
        w["life"] = w["seconds"] / w["casts"]
    return dict(found)


def marks(paths) -> dict:
    """
    How much the hero's missiles followed up the marks its area spells left (EXPOSED): the marking casts (spells with
    ExposeSeconds, cast or not), the darts of its wand or staff that damaged a monster, those that struck one marked,
    and `follow` = the marked darts' focus hits over what each cast's mark would gather if the focus fired at marked
    monsters for all its ExposeSeconds (`missile_rate` of the focus kind the trace equipped last). Reads playtest logs
    as well as harness traces; `recorded` is false for logs from before hits carried `exposed`, which cannot tell.
    """
    exposes = {s.title: s.values["ExposeSeconds"] for s in S.SP.catalog().values() if s.values.get("ExposeSeconds")}
    casts, seconds, darts, marked, kind, recorded = 0, 0.0, 0, 0, None, False
    for path in paths:
        focus = set()
        for record in events(path):
            event, data, actor = record["event"], record["data"], record["actor"]
            if event == "harness.equipped" or event == "item.equipped" and S.is_hero(actor):
                weapon = (data.get("weapon") or data.get("item", {}).get("name", "")).lower()
                kind = next((k for k in ("staff", "wand") if k in weapon), kind)
            elif event == "attack.started" and S.is_hero(actor) and data.get("style", "").startswith("staff."):
                focus.add((data["execution_source"], data["execution"]))
            elif event == "attack.spell_released" and S.is_hero(actor) and data["spell"] in exposes:
                casts += 1
                seconds += exposes[data["spell"]]
            elif event == "damage.resolved" and data["outcome"] == "Damaged" and data["delivery"] == "Projectile" \
                    and (data.get("parent_source"), data.get("parent_execution")) in focus:
                darts += 1
                marked += bool(data.get("exposed"))
                recorded |= "exposed" in data
    result = dict(casts=casts, darts=darts, marked=marked, kind=kind, recorded=recorded)
    if casts and kind and recorded:
        w = P.WEAPONS[kind]
        result["follow"] = marked * w["dart_scale"] / (seconds * w["darts"] * w["dart_scale"] / w["cycle"])
    return result


def report(paths):
    """Print what the traces measured against the model's MAGIC and EXPOSED values."""
    results = prevented(paths)
    rows = []
    for key, r in sorted(results.items(), key=lambda item: item[1]["label"]):
        if "prevented" not in r and key[1] is not None:
            continue
        implied = (f"freeze {r['freeze']:.2f}" if "freeze" in r
                   else f"hold {r['hold']:.2f}" if "hold" in r
                   else f"{r['each']:.2f} a monster, model {r['model']:.2f}" if "model" in r
                   else "")
        rows.append([r["label"], r["segments"], r["casts"], f"{r['seconds']:.0f}", f"{r['hit_rate']:.3f}",
                     f"{r['prevented']:.2f} ± {r['error']:.2f}" if "prevented" in r else "-",
                     f"{r['prevented_attacks']:.2f}" if "prevented" in r else "-", implied])
    if rows:
        print(f"Crowd control from {len(paths)} trace(s): monster-seconds of attacks one cast prevents on the pack, by "
              f"hits landed (± standard error across traces, which vary little) and by attacks started; model MAGIC freeze "
              f"{P.MAGIC['freeze']}, POISE hold {P.POISE['hold']}\n")
        S.table(["condition", "segments", "casts", "seconds", "hits/monster-s", "prevented per cast", "by attacks",
                 "implied"], rows)
    found = wards(paths)
    if found:
        print("Wards: monster hits absorbed per cast (the hit that broke it counts for the share it absorbed) and seconds "
              "each lasted\n")
        S.table(["ward", "casts", "hits absorbed", "seconds", "cut short"],
                [[name, w["casts"], f"{w['hits']:.2f}", f"{w['life']:.1f}", w["open"]] for name, w in sorted(found.items())])
    mark = marks(paths)
    if mark["casts"] and not mark["recorded"]:
        print(f"Marks: {mark['casts']} marking casts, but no dart recorded whether it struck a marked monster")
    elif mark["casts"]:
        print(f"Marks: {mark['casts']} marking casts, {mark['marked']} of {mark['darts']} {mark['kind']} darts struck a "
              f"marked monster: follow {mark.get('follow', math.nan):.2f} (model EXPOSED follow {P.EXPOSED.get('follow', '-')})")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("traces", nargs="+", help="combat-harness traces (--combat-log) of the scenarios above")
    args = parser.parse_args()
    try:
        report(args.traces)
    except (ValueError, KeyError, OSError) as error:
        parser.exit(1, f"Invalid combat trace: {error}\n")
