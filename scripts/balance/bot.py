"""
The hero bot: how much of a party's damage a player avoids, played in the game instead of assumed.

`HeroBot` (`scenes/debug/balance/HeroBot.cs`) plays the real hero through its input in the threat probe's arena, with
the reactions, attention and misjudgements in `hero_bot.json`. Its fights are recorded like playtests and read by the
same analysis, so `check` can hold it against recorded people: the share of each monster's attacks avoided.
"""
from __future__ import annotations

import json
import re
import tempfile
from collections import defaultdict
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import measured as X
import model as M

PATH = Path(__file__).with_name("hero_bot.json")
LIMIT = 150.0               # seconds after which a fight counts as unfinished
# Playtests from before this day's rules (monster attacks that commit, quicker tells) tell nothing about today's game.
RULES_SINCE = "2026-11-14T14"
CHECK_ATTACKS = 8           # fewer recorded attacks than this say nothing about a monster


def skill() -> dict:
    return json.loads(PATH.read_text())["skill"]


def recordings(paths) -> list[Path]:
    """The playtests recorded under today's rules, by the date in their name."""
    found = [(m.group(1), Path(p)) for p in paths if (m := re.search(r"(\d{4}-\d\d-\d\dT[\d-]+)", Path(p).name))]
    return [path for date, path in sorted(found) if date >= RULES_SINCE]


def read(paths, melee_only=False) -> tuple[list[dict], list[dict]]:
    """The monsters' attacks and the hero's melee swings in combat traces; `melee_only` drops attacks on a hero who was shooting."""
    import simulate as S  # it builds on this package's reports
    attacks = [a for path in paths for a in S.read_trace(path)["attacks"]]
    monsters = [a for a in attacks if not a["hero"] and a["kind"] and not (melee_only and a["shooting"])]
    return monsters, [a for a in attacks if a["hero"] and not a["shooting"]]


def trials(keys, seeds, how) -> list[dict]:
    known = X.parties()
    return [dict(Scenes=known[key]["scenes"], Seed=seed, Approach=False, LeadHealth=1, Warmup=0, Seconds=LIMIT, Hit=0, HitInterval=0,
                 Bot=how, Depth=max(1, round(X.balance_depth(known[key]["scenes"])))) for key in keys for seed in range(1, seeds + 1)]


def play(todo: list[dict]) -> list[dict]:
    """Plays `todo` over several engines; each result gets its fight's `Monsters` attacks and `Swings` from the trace."""
    with tempfile.TemporaryDirectory() as folder:
        todo = [dict(trial, Trace=str(Path(folder) / f"{i}.jsonl")) for i, trial in enumerate(todo)]
        engines = min(X.WORKERS, len(todo))
        batches = [list(range(i, len(todo), engines)) for i in range(engines)]
        results: list[dict] = [{}] * len(todo)
        with ThreadPoolExecutor(max_workers=engines) as pool:
            for batch, played in zip(batches, pool.map(lambda batch: X._play([todo[i] for i in batch]), batches)):
                for i, result in zip(batch, played, strict=True):
                    results[i] = result
        for trial, result in zip(todo, results):
            result["Monsters"], result["Swings"] = read([trial["Trace"]])
        return results


def met(paths) -> list[str]:
    """The parties of the depths people were recorded on, down to the last floor of the deepest realm entered."""
    floors = (json.loads(line) for path in paths for line in path.read_text().splitlines() if '"floor.entered"' in line)
    deepest = max((floor["data"]["depth"] for floor in floors), default=0)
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
    people = rates(read(paths, melee_only=True)[0])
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
