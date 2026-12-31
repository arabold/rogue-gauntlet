"""
The hero bot: how much of a party's damage a player avoids, played in the game instead of assumed.

`HeroBot` (`scenes/debug/balance/HeroBot.cs`) plays the real hero through its input in the threat probe's arena, with
the reactions, attention and misjudgements in `hero_bot.json`. Its fights are recorded like playtests and read by the
same analysis, so `check` can hold it against recorded people: the share of each monster's attacks avoided.

`classes` has it play each class's kits, with and without the class move, against the packs and gatekeepers of the game.
"""
from __future__ import annotations

import json
import re
import statistics
import tempfile
from collections import defaultdict
from pathlib import Path

import measured as X
import model as M
import traces as T

PATH = Path(__file__).with_name("hero_bot.json")
LIMIT = 150.0               # seconds after which a fight counts as unfinished
# Playtests from before this day's rules (monster attacks that commit, quicker tells) tell nothing about today's game.
RULES_SINCE = "2026-11-14T14"
# What each class fights with: a tier 1 weapon of each kind it plays, which the probe swaps for the depth's.
_WEAPONS = "res://scenes/items/weapons/"
KITS = {
    ("knight", "sword"): "sword.tres", ("barbarian", "axe"): "axe.tres", ("barbarian", "battleaxe"): "battleaxe_starter.tres",
    ("rogue", "crossbow"): "crossbow.tres", ("rogue", "dagger"): "dagger.tres",
    ("mage", "wand"): "wand.tres", ("mage", "staff"): "staff.tres",
}
CLASS_LIMIT = 90.0          # seconds after which a class's fight counts as unfinished
CHECK_ATTACKS = 8           # fewer recorded attacks than this say nothing about a monster


def skill() -> dict:
    return json.loads(PATH.read_text())["skill"]


def recordings(paths) -> list[Path]:
    """The playtests recorded under today's rules, by the date in their name."""
    found = [(m.group(1), Path(p)) for p in paths if (m := re.search(r"(\d{4}-\d\d-\d\dT[\d-]+)", Path(p).name))]
    return [path for date, path in sorted(found) if date >= RULES_SINCE]


def read(paths, melee_only=False) -> list[dict]:
    """The monsters' attacks in combat traces; `melee_only` drops those on a hero who was shooting."""
    return [a for path in paths for a in T.read_trace(path)["attacks"]
            if not a["hero"] and a["kind"] and not (melee_only and a["shooting"])]


def trial(scenes, seed, depth, how, **more) -> dict:
    """One fight of the bot at `depth`, as `ThreatProbe` reads it; `more` sets its other fields."""
    return dict(dict(Scenes=scenes, Seed=seed, Approach=False, LeadHealth=1, Warmup=0, Seconds=LIMIT, Hit=0, HitInterval=0,
                     Bot=how, Depth=depth), **more)


def class_trial(scenes, seed, depth, how, kit, move, **more) -> dict:
    """One fight (`trial`) of a class with its `kit` (KITS), using the class move or not."""
    return trial(scenes, seed, depth, how, Seconds=CLASS_LIMIT, Class=kit[0], Weapon=_WEAPONS + KITS[kit], ClassMove=move, **more)


def fought_at(scenes) -> int:
    """The depth a party is fought at when nothing else is asked for: the one it is authored for."""
    return max(1, round(X.balance_depth(scenes)))


def trials(keys, seeds, how) -> list[dict]:
    known = X.parties()
    return [trial(known[key]["scenes"], seed, fought_at(known[key]["scenes"]), how) for key in keys for seed in range(1, seeds + 1)]


def _run(todo: list[dict]) -> list[dict]:
    results, errors = X.play_all(todo)
    if errors:
        raise RuntimeError("\n".join(errors))
    return results


def play(todo: list[dict]) -> list[dict]:
    """Plays `todo` over several engines; each result gets its fight's `Monsters` attacks from the trace."""
    with tempfile.TemporaryDirectory() as folder:
        todo = [dict(trial, Trace=str(Path(folder) / f"{i}.jsonl")) for i, trial in enumerate(todo)]
        return [dict(result, Monsters=read([trial["Trace"]])) for trial, result in zip(todo, _run(todo))]


def met(paths) -> list[str]:
    """The parties of the depths people were recorded on, down to the last floor of the deepest realm entered."""
    deepest = max((r["data"]["depth"] for path in paths for r in T.records(path) if r["event"] == "floor.entered"), default=0)
    reached = M.realm_depths(deepest)[1] if deepest else 0
    return [key for key, party in X.parties().items() if X.balance_depth(party["scenes"]) <= reached]


def rates(monsters: list[dict]) -> dict[str, tuple[int, float]]:
    """Each monster's attacks and the share of them avoided."""
    by_name = defaultdict(list)
    for attack in monsters:
        by_name[attack["name"]].append(attack["landed"])
    return {name: (len(landed), 1 - sum(landed) / len(landed)) for name, landed in by_name.items()}


def check(paths, seeds: int = 6) -> list[list]:
    """
    The bot against recorded players, one row per monster met at least `CHECK_ATTACKS` times: the attacks recorded, the
    share people avoided with its 95% margin, and the share the bot avoided. Only players fighting hand to hand count.
    """
    paths = recordings(paths)
    people = rates(read(paths, melee_only=True))
    bot = rates([a for result in play(trials(met(paths), seeds, skill())) for a in result["Monsters"]])
    rows = []
    for name, (n, share) in sorted(people.items(), key=lambda item: -item[1][0]):
        if n >= CHECK_ATTACKS and name in bot:
            rows.append([name, n, share, 1.96 * (share * (1 - share) / n) ** 0.5, *bot[name]])
    return rows


def measure(seeds: int = 4) -> dict[str, dict]:
    """
    The bot's fights against every party, saved beside its skill: damage taken as a share of the hero's health, the
    share of attacks avoided and `through`, the damage a second that reaches the bot against the flat measurement's.
    """
    known, flat = X.parties(), X.load()
    keys = [key for key in known if key in flat]
    results = play(trials(keys, seeds, skill()))
    found = {}
    for i, key in enumerate(keys):
        runs = results[i * seeds:(i + 1) * seeds]
        attacks = [a for run in runs for a in run["Monsters"]]
        damage, seconds = sum(run["Damage"] for run in runs), sum(run["Seconds"] for run in runs)
        usual = next(fight for fight in flat[key]["fights"] if fight["speed"] == 1.0)
        rate = usual["taken"] / usual["seconds"]
        found[key] = dict(names=known[key]["names"], attacks=len(attacks),
                          avoided=round(1 - sum(a["landed"] for a in attacks) / len(attacks), 3) if attacks else None,
                          taken=round(damage / seeds / X.stand_in(X.balance_depth(known[key]["scenes"]))[2], 3),
                          seconds=round(seconds / seeds, 1), finished=sum(run["Killed"] for run in runs) / seeds,
                          through=round(damage / seconds / rate, 3) if rate else None)
    PATH.write_text(json.dumps(dict(skill=skill(), parties=found), indent=1) + "\n")
    return found


def is_gatekeeper(party: dict) -> bool:
    return any(name.startswith("gatekeeper") for name in party["names"])


def encounters(match=None) -> dict[str, dict]:
    """The parties the game's floors field, encounter packs and gatekeepers with their escorts; those matching `match` only."""
    return {key: party for key, party in X.parties().items()
            if (any("/packs/" in str(owner) for owner in party["owners"]) or is_gatekeeper(party))
            and (not match or any(m in key or m in " ".join(party["names"]) for m in match))}


def classes(match=None, seeds: int = 2, mana: float = 1.0, kits=tuple(KITS)) -> list[dict]:
    """
    Every class kit's fights against every encounter, with the class move and without: per kit and encounter the health
    lost in each fight as a share of the hero's own and the mean seconds. An ordinary fight starts
    with a `mana` share of the pool, a gatekeeper's with all of it.
    """
    known, how = encounters(match), skill()
    setups = [(key, kit, move) for key in known for kit in kits for move in (True, False)]
    results = _run([class_trial(known[key]["scenes"], seed, fought_at(known[key]["scenes"]), how, kit, move,
                                Mana=1.0 if is_gatekeeper(known[key]) else mana)
                    for key, kit, move in setups for seed in range(1, seeds + 1)])
    found = []
    for i, (key, kit, move) in enumerate(setups):
        runs = results[i * seeds:(i + 1) * seeds]
        lost = [run["Lost"] / run["Health"] for run in runs]
        found.append(dict(party=key, boss=is_gatekeeper(known[key]),
                          depth=X.balance_depth(known[key]["scenes"]), kit=kit, move=move, lost=lost,
                          seconds=sum(run["Seconds"] for run in runs) / seeds))
    return found


def worth(fights: list[dict]) -> list[dict]:
    """Per kit over `fights`: the health it loses, how often it dies and how long it takes, without its class move and with it."""
    rows = []
    for kit in dict.fromkeys(f["kit"] for f in fights):
        plain, moved = ([f for f in fights if f["kit"] == kit and f["move"] == move] for move in (False, True))
        both = [[min(1.0, x) for f in side for x in f["lost"]] for side in (plain, moved)]
        saved = [a - b for a, b in zip(*both, strict=True)]
        rows.append(dict(kit=kit, plain=statistics.fmean(both[0]), moved=statistics.fmean(both[1]), saved=statistics.fmean(saved),
                         margin=1.96 * statistics.stdev(saved) / len(saved) ** 0.5 if len(saved) > 1 else 0.0,
                         died=statistics.fmean(x >= 1 for x in both[0]), moved_died=statistics.fmean(x >= 1 for x in both[1]),
                         seconds=statistics.fmean(f["seconds"] for f in plain), moved_seconds=statistics.fmean(f["seconds"] for f in moved)))
    return rows
