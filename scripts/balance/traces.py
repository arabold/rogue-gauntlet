"""Reads combat traces (`--combat-log`) and playtest logs: their events, and the attacks, hits and fights they show."""
from __future__ import annotations

import json
from functools import cache
from pathlib import Path

import content as C
import params as P

# How an attack's contacts arrive (`delivery` on `attack.started`) as the model's attack kinds; projectiles that home in
# are "homing". A spell that deals no damage has none.
TRACE_KINDS = {"DirectMelee": "melee", "Projectile": "ranged", "AreaImpact": "area"}


@cache
def records(path) -> tuple:
    """The events of a combat trace or playtest log, in order, parsed once per run for every report that reads them."""
    return tuple(json.loads(line.removeprefix("COMBAT ")) for line in Path(path).read_text().splitlines() if line.strip())


def is_hero(actor: str) -> bool:
    """Whether a node path belongs to the hero."""
    return "/Player/" in actor + "/"


# Seconds before a swing's contact in which a monster's melee attack counts it in the crowd around the hero: about a
# monster's attack cycle.
CROWD_WINDOW = 2.0


def weapon_kind(style: str) -> str | None:
    """The WEAPONS kind a hero attack style belongs to (`axe.1h.chop` is `axe_1h`), or None for a dual-wield pair."""
    family, hands = (style.split(".") + ["", ""])[:2]
    if family == "dagger":
        return "dagger"
    kind = f"{family}_{hands}"
    return kind if kind in P.WEAPONS else None


def monsters_by_node():
    """
    Names a monster by its node path when that says which it is, for traces recorded before attacks named their monster;
    pooled ones get generated node names ("unidentified").
    """
    names = {name.lower().removeprefix("the ").replace(" ", ""): name for name in C.monster_archetypes()}
    return lambda actor: names.get(actor.rsplit("/", 1)[-1].lower(), "unidentified")


def read_trace(path):
    """
    What a combat trace (`--combat-log`, or a playtest log) shows of skill: every attack with who made it, its kind, its
    wind-up (seconds to its first contact), whether it was cut short and whether it landed, a monster's also with whether
    the hero was fighting with a ranged weapon by then; the hero's hits with their zone and crit; and each monster's attacks over the time it fought. A
    projectile's or spell's hit names the attack that released it as its parent and counts for that attack.
    """
    attacks, landed = {}, set()
    hits, fighting, fights = [], {}, []
    swings, struck, melee, deaths, reach = {}, {}, [], {}, {}
    names, running, shooting = {}, {}, False
    by_node = monsters_by_node()

    def engaged(monster, time):
        return fighting.setdefault(monster, {"actor": monster, "start": time, "end": time, "attacks": 0,
                                             "name": monster.rsplit("/", 1)[-1]})

    for record in records(path):
        event, data, actor, time = record["event"], record["data"], record["actor"], record["time"]
        if event == "attack.started" and "delivery" not in data or event == "damage.resolved" and "parent_source" not in data:
            raise SystemExit(f"{path}: recorded before traces named each hit's attack; record it again")
        hero = is_hero(actor)
        if event == "attack.started":
            kind = "homing" if data["homing"] else TRACE_KINDS.get(data["delivery"])
            key = (data["execution_source"], data["execution"])
            if data.get("monster"):
                names[actor.rsplit("/", 1)[0]] = data["monster"]
            if hero:
                shooting = data["delivery"] != "DirectMelee"
            attacks[key] = {"hero": hero, "kind": kind, "windup": data.get("contact_start"), "actor": actor.rsplit("/", 1)[0],
                            "shooting": shooting, "interrupted": False}
            running[actor] = key
            if data["delivery"] == "DirectMelee":
                if hero:  # the crowd is counted at the swing's contact
                    swings[key] = (time + data["contact_start"] * data["duration"], data["style"])
                else:
                    melee.append((time, actor.rsplit("/", 1)[0]))
            if not hero:
                f = engaged(actor.rsplit("/", 1)[0], time)
                f["attacks"] += 1
                f["end"] = time
        elif event == "attack.ended":
            last = running.pop(actor, None)
            if last:
                attacks[last]["interrupted"] = data["interrupted"]
        elif event == "attack.crowd":
            reach[(data["execution_source"], data["execution"])] = data["in_reach"]
        elif event.startswith("ai.") and not hero:
            engaged(actor, time)
        elif event == "actor.died" and actor in fighting:
            deaths[actor] = time
            names[actor] = data.get("monster") or names.get(actor)
            f = fighting.pop(actor)
            fights.append(dict(f, end=time, name=data.get("monster", f["name"])))
        elif event == "damage.resolved" and data["outcome"] == "Damaged":
            parent = (data["parent_source"], data["parent_execution"])
            key = parent if parent[0] else (data["execution_source"], data["execution"])
            landed.add(key)
            if key in swings:
                struck.setdefault(key, set()).add(actor.rsplit("/", 1)[0])
            if is_hero(data.get("owner", "")) and not hero:
                hits.append({"rear": data.get("zone") == "Rear", "critical": bool(data.get("critical")),
                             "damage": data["damage"]})
    fights += fighting.values()
    monsters = {f["actor"] for f in fights}
    crowds = []
    for key, (time, style) in swings.items():
        hit = struck.get(key, set()) & monsters  # props the hero struck are no crowd
        if hit:
            # The crowd: the monsters within the swing's reach all around the hero as its contact opened. Traces
            # recorded before the game counted them (`attack.crowd`) stand in the monsters that started a melee attack
            # in the CROWD_WINDOW seconds before it and still lived, which guesses high.
            near = {m for t, m in melee if time - CROWD_WINDOW <= t <= time and deaths.get(m, time) >= time}
            crowds.append({"style": style, "near": max(reach[key], len(hit)) if key in reach else len(near | hit),
                           "struck": len(hit), "measured": key in reach})
    return {"attacks": [dict(a, landed=key in landed, name=names.get(a["actor"]) or by_node(a["actor"])) for key, a in attacks.items()], "hits": hits, "fights": fights,
            "crowds": crowds}
