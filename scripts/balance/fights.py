"""
Every class's fights against every encounter of the game, played by the hero bot and kept one by one.

Whole runs are added up from these, so each fight is saved, not only their mean: the same pack may cost the same hero a
sixth of its health or all of it, and that spread is what ends runs. Each class fights with its starting kit, fitted to
the floor, at depths spread over the ones the encounter appears on, half the fights in the open and half in a small
room. A gatekeeper has a hall of its own and is only fought in the open. The class move's worth is measured where an
encounter first appears, by the same fights without it.

Results live in `hero_fights.json`, each with a fingerprint of the monsters and the hero behind it, so only what changed
is played again. Changed C# code does not show in it; play everything again after that.
"""
from __future__ import annotations

import functools
import hashlib
import json
import math
from pathlib import Path

import bot as B
import content as C
import measured as X
import model as M
import params as P
import resources as R
import world as W

PATH = Path(__file__).with_name("hero_fights.json")
SEEDS = 6                   # fights of each setup: the first half in the open, the second in a room
ROOM = 12.0                 # metres a side: a small room of the dungeon
NEAR = 3                    # no floor an encounter appears on is further than this from a depth it is fought at
BATCH = 300                 # fights between two saves, so a stopped run keeps what it has
# What each class starts with.
KITS = (("knight", "sword"), ("barbarian", "battleaxe"), ("rogue", "crossbow"), ("mage", "wand"))
_CLASSES = "res://scenes/player/classes/class_{}.tres"
# The resources that decide how a hero fights.
_HERO = ("scenes/player/", "scenes/items/", "scenes/attacks/", "scenes/combat/", "scenes/magic/", "scenes/buffs/", "scenes/components/")


@functools.cache
def spans() -> dict[str, tuple[int, int]]:
    """The first and last depth each encounter appears on, by its party: at home, fading and returning below. A gatekeeper ends its realm."""
    found = {}
    catalog = R.load(C.ENCOUNTER_CATALOG)
    reach = float(catalog.get(catalog.main, "ReturningReach", 6))
    realms = {realm["tag"]: realm for realm in W.realms()}
    for tag, placed in C._placements().items():
        for file, section, members in placed:
            realm, pack = realms[tag], file.main
            first = realm["first"] + int(file.get(section, "FirstFloor", 1)) - 1
            last = realm["first"] + int(file.get(section, "LastFloor", 0)) - 1 if file.get(section, "LastFloor", 0) else realm["last"]
            if file.get(section, "AfterwardsWeight", 0.0) or file.get(section, "FadeFloors", 0):
                # In its own realm it stays; below, only while it is still a threat (`EncounterCatalog.MayReturn`).
                returns = P.DEPTHS if file.get(pack, "AlwaysReturns") else math.floor(float(file.get(pack, "ThreatLevel", 1.0)) + reach)
                until = int(file.get(section, "UntilTier", 0))
                last = max(last, realm["last"], min(returns, P.DEPTHS, W.realms()[until - 1]["last"] if until else P.DEPTHS))
            key = X._key(C._party(members))
            a, b = found.get(key, (first, last))
            found[key] = min(a, first), max(b, last)
    for number, realm in enumerate(W.realms(), 1):
        if scene := W.gatekeeper_scene(number):
            found[X._key(C._party([scene]))] = realm["last"], realm["last"]
    return found


def depths(first: int, last: int) -> list[int]:
    """Depths from `first` to `last`, evenly spread, so that each one between is within NEAR of one of them."""
    steps = (last - first) // (NEAR + 1)
    return [first] if not steps else [round(first + (last - first) * i / steps) for i in range(steps + 1)]


def setups(match=None) -> list[dict]:
    """Every fight to have, but for its seed: encounter, depth, kit, and with or without the class move."""
    found = []
    for key, party in B.encounters(match).items():
        if key not in spans():
            continue  # what stands above a grave is only a part of its pack
        boss, fought = B._is_gatekeeper(party), depths(*spans()[key])
        found += [dict(party=key, depth=depth, kit=kit, move=move, boss=boss)
                  for depth in fought for kit in KITS for move in ((True, False) if depth == fought[0] else (True,))]
    return found


@functools.cache
def _hero_fingerprint(cls: str) -> str:
    """A digest of everything behind a class's hero, and of how the bot plays it."""
    return hashlib.sha256((X.digest([_CLASSES.format(cls)], _HERO) + json.dumps(B.skill(), sort_keys=True)).encode()).hexdigest()[:16]


def _fingerprint(setup: dict, scenes: list[str]) -> str:
    return f"{X.fingerprint(scenes)}-{_hero_fingerprint(setup['kit'][0])}"


def _id(entry: dict) -> tuple:
    return entry["party"], entry["depth"], tuple(entry["kit"]), entry["move"]


def load() -> list[dict]:
    """The saved setups, each with its `fights`: (health lost as a share of the hero's own, seconds, whether it was won)."""
    return json.loads(PATH.read_text())["setups"] if PATH.exists() else []


def _save(entries: dict[tuple, dict]) -> None:
    rows = ",\n".join("  " + json.dumps(entries[key]) for key in sorted(entries))
    PATH.write_text('{"setups": [\n' + rows + "\n]}\n")


def _trials(setup: dict, scenes: list[str]) -> list[dict]:
    cls, weapon = setup["kit"]
    return [dict(Scenes=scenes, Seed=seed, Approach=False, LeadHealth=1, Warmup=0, Seconds=B.CLASS_LIMIT, Hit=0, HitInterval=0,
                 Bot=B.skill(), Depth=setup["depth"], Class=cls, Weapon=B._WEAPONS + B.KITS[cls, weapon], ClassMove=setup["move"],
                 Room=0 if setup["boss"] or seed <= SEEDS // 2 else ROOM) for seed in range(1, SEEDS + 1)]


def missing(match=None, everything=False) -> list[dict]:
    """The setups never fought, or whose monsters or hero changed since; every one with `everything`."""
    known, saved = X.parties(), {_id(entry): entry["fingerprint"] for entry in load()}
    return [setup for setup in setups(match)
            if everything or saved.get(_id(setup)) != _fingerprint(setup, known[setup["party"]]["scenes"])]


def measure(match=None, everything=False, progress=print) -> int:
    """Fights what is `missing` and saves it, a batch at a time; returns how many setups it fought."""
    known, todo = X.parties(), missing(match, everything)
    # Setups the game no longer has are dropped.
    wanted = {_id(setup) for setup in setups()}
    entries = {_id(entry): entry for entry in load() if _id(entry) in wanted}
    failures, step = [], BATCH // SEEDS
    for start in range(0, len(todo), step):
        batch = todo[start:start + step]
        runs, errors = X.play_all([trial for setup in batch for trial in _trials(setup, known[setup["party"]]["scenes"])])
        failures += errors
        for i, setup in enumerate(batch):
            fought = runs[i * SEEDS:(i + 1) * SEEDS]
            if None not in fought:  # a failed setup stays as it was, so the next run fights it again
                entries[_id(setup)] = dict(setup, fingerprint=_fingerprint(setup, known[setup["party"]]["scenes"]),
                                           fights=[[round(run["Lost"] / run["Health"], 3), round(run["Seconds"], 1), bool(run["Killed"])] for run in fought])
        _save(entries)
        progress(f"{min(start + step, len(todo))} of {len(todo)} setups")
    if failures:
        raise RuntimeError(f"{len(failures)} engines failed; their setups are fought again next time:\n" + "\n".join(failures[:3]))
    return len(todo)


def as_classes(entries: list[dict]) -> list[dict]:
    """Saved setups in the shape `bot.worth` compares: per setup the losses, mean seconds and share won."""
    return [dict(party=e["party"], boss=e["boss"], depth=e["depth"], kit=tuple(e["kit"]), move=e["move"], lost=[f[0] for f in e["fights"]],
                 seconds=sum(f[1] for f in e["fights"]) / len(e["fights"]), finished=sum(f[2] for f in e["fights"]) / len(e["fights"]))
            for e in entries]


def compared(entries: list[dict]) -> list[dict]:
    """The setups fought both with and without the class move, in the same order on both sides."""
    both = {_id(e)[:3] for e in entries if not e["move"]}
    return sorted((e for e in entries if _id(e)[:3] in both), key=_id)
