#!/usr/bin/env -S uv run --script
# /// script
# requires-python = ">=3.12"
# ///
"""
Rogue Gauntlet balance simulator: target tables, class parity and survival odds from the balance model, checks and
derivation of the game's content, and reports on loot supply, traces and playtests.

    uv run scripts/balance/simulate.py --help

docs/balance-model.md describes the model and every command; edit params.py to tune it.
"""
from __future__ import annotations

import argparse
import itertools
import json
import math
import os
import random
import statistics
import sys
from collections import Counter, defaultdict
from concurrent.futures import ProcessPoolExecutor
from contextlib import contextmanager
from functools import cache, partial
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bot as B  # noqa: E402
import content as C  # noqa: E402
import fights as F  # noqa: E402
import measured as X  # noqa: E402
import model as M  # noqa: E402
import params as P  # noqa: E402
import resources as R  # noqa: E402
import spells as SP  # noqa: E402
import traces as T  # noqa: E402
import world as W  # noqa: E402

KEY_DEPTHS = [1, 3, 6, 9, 12, 15, 18, 21, 24]
# The special bolt kinds, drawn by how often they are found; a special shot is a plain crossbow shot (BOLTS).
BOLT_KINDS = list(P.BOLTS["kinds"].values())
BOLT_ODDS = list(itertools.accumulate(k["weight"] for k in BOLT_KINDS))
BOLT_SPREAD, BOLT_CYCLE, BOLT_POISE = M.weapon_spread("crossbow"), P.WEAPONS["crossbow"]["cycle"], M.weapon_poise("crossbow")
CLASS_NAMES = [c for c in P.CLASSES if c != "reference"]


def table(headers, rows):
    widths = [max([len(str(h))] + [len(str(r[i])) for r in rows]) for i, h in enumerate(headers)]
    print("  ".join(str(h).rjust(w) for h, w in zip(headers, widths)))
    print("  ".join("-" * w for w in widths))
    for r in rows:
        print("  ".join(str(c).rjust(w) for c, w in zip(r, widths)))
    print()


def rng_range(mean, spread):
    lo, hi = M.spread_range(mean, spread)
    return f"{lo:.0f}-{hi:.0f}"


# --- Analytic reports --------------------------------------------------------------------------------

def report_progression():
    need, cumulative = M.xp_ladder()
    levels = M.levels_by_depth(need, cumulative)
    skill = P.SKILL[P.REFERENCE_SKILL]
    print(f"Progression of the reference hero ({P.REFERENCE_SKILL} skill) against the standard monster\n")
    rows = []
    for d in range(1, P.DEPTHS + 1):
        h, m = M.hero("reference", d), M.monster("standard", d)
        per_hit = M.net_hit(*M.spread_range(m.hit, P.STANDARD["spread"]), h.armor)
        rows.append([d, "boss" if M.is_gatekeeper_floor(d) else "", levels[d], f"{h.hp:.0f}", f"{h.armor:.1f}",
                     rng_range(h.hit, M.weapon_spread(h.weapon)), f"{m.hp:.0f}", f"{m.armor:.1f}",
                     rng_range(m.hit, P.STANDARD["spread"]), f"{h.hp / per_hit:.1f}",
                     f"{M.duel_cost(m, h, skill):.1%}", f"{M.lerp(P.FLOOR['budget'], d):.1f}",
                     f"{cumulative[d] - cumulative.get(d - 1, 0.0):.0f}"])
    table(["depth", "", "level", "hero hp", "armor", "hit", "mon hp", "armor", "mon hit", "hits to die",
           "duel cost", "budget", "floor xp"], rows)
    print(f"A fixed monster gets {1 - 1 / M.cost_growth():.1%} cheaper per depth as the expected hero grows.")


def report_monsters():
    print("Archetype targets per depth, with threat level and XP\n")
    for d in KEY_DEPTHS:
        rows = []
        for name in P.ARCHETYPES:
            m = M.monster(name, d)
            rows.append([name, f"{m.hp:.0f}", f"{m.armor:.1f}", rng_range(m.hit, P.STANDARD["spread"]),
                         f"{m.cycle:.1f}", m.kind, f"{M.threat_level(m):.1f}", f"{M.xp_reward(m):.0f}",
                         f"{M.cost_units(m, d):.2f}"])
        print(f"Depth {d}")
        table(["archetype", "hp", "armor", "damage", "cycle", "kind", "threat lvl", "xp", "cost"], rows)


def report_gear():
    print("Authoring targets per tier: Normal quality at the depth the tier is on curve\n")
    rows = []
    for t, (first, last) in enumerate(W.tier_bands(), 1):
        d = M.tier_depth(t)
        weapons = []
        for kind, w in P.WEAPONS.items():
            mean = M.reference_weapon_hit(d) * w["hit"]
            weapons.append(f"{kind} {rng_range(mean, M.weapon_spread(kind))}")
        armor = [f"{slot}/{weight} {M.slot_armor(slot, weight, d, found=False):.1f}"
                 for slot in ("body", "helmet") for weight in P.GEAR["weight"]]
        armor.append(f"shield {M.slot_armor('shield', 'medium', d, found=False):.1f}")
        rows.append([f"T{t}", f"{first}-{last or P.DEPTHS}", d, "; ".join(weapons)])
        rows.append(["", "", "", "; ".join(armor)])
        jewelry = [f"{stat} " + "/".join("-".join(f"{v:g}" for v in M.jewelry_values(stat, slot, t)) for slot in ("ring", "amulet"))
                   for stat in ("attribute", "armor", "health", "damage", "frailty")]
        rows.append(["", "", "", "jewelry (ring/amulet): " + "; ".join(jewelry)])
    table(["tier", "drops", "on curve", "values"], rows)
    s = P.SUPPLY
    potions = ", ".join(f"{size} {M.potion_points(size)} (depths {v['intro']}-{v['last'] or ''})" for size, v in s["potion_sizes"].items())
    food = ", ".join(f"{portion} {M.food_points(portion)}" for portion in s["food_portions"])
    print(f"\nHealing potions heal {potions}. Food heals {food}.")


def report_classes():
    skill = P.SKILL[P.REFERENCE_SKILL]
    print(f"Class envelopes and duel cost against the standard monster ({P.REFERENCE_SKILL} skill)\n")
    for d in [1, 6, 12, 18, 24]:
        m = M.monster("standard", d)
        ref = M.duel_cost(m, M.hero("reference", d), skill)
        rows = []
        for name in P.CLASSES:
            h = M.hero(name, d)
            cost = M.duel_cost(m, h, skill)
            rows.append([name, f"{h.hp:.0f}", f"{h.armor:.1f}", rng_range(h.hit, M.weapon_spread(h.weapon)),
                         f"{h.crit:.0%}", f"{M.hero_dps(h, m, skill):.1f}", f"{h.mana:.0f}",
                         f"{cost:.1%}", f"{cost / ref:.2f}"])
        print(f"Depth {d}")
        table(["class", "hp", "armor", "hit", "crit", "dps", "mana", "duel cost", "vs ref"], rows)


def report_xp():
    need, cumulative = M.xp_ladder()
    levels = M.levels_by_depth(need, cumulative)
    total = 0
    rows = []
    for lvl, n in enumerate(need, 1):
        total += n
        rows.append([f"{lvl}->{lvl + 1}", n, total])
    print("XP ladder (fitted to the expected XP of cleared floors)\n")
    table(["level", "xp", "total"], rows)
    print("Arrival level per depth: " + ", ".join(f"{d}:{levels[d]}" for d in range(1, P.DEPTHS + 2)))


# --- Monte Carlo ------------------------------------------------------------------------------------

@cache
def hero_at(name, depth):
    return M.hero(name, depth)


@cache
def monster_at(archetype, depth):
    return M.monster(archetype, depth)


@cache
def floor_packs(depth):
    """
    The packs eligible at `depth` as costs, members and weights, drawn from on every floor.
    """
    eligible = M.eligible_packs(depth)
    costs = [M.pack_units(p, depth) for p in eligible]
    members = [[monster_at(a, M.authored_depth(depth)) for a in M.party(p)] for p in eligible]
    return costs, members, [p["weight"] for p in eligible]


def compose_floor(depth, rng):
    """
    One floor's packs, drawn like the game's `EncounterCatalog.CreatePacks`. The floor first plans: it draws by weight
    among the packs that fit the free monster slots, whatever they cost up to the whole budget, preferring those whose
    monsters each cost at least `slot_share` of the budget left per free slot, until the plan covers the budget or the
    floor holds `max_monsters`. It places the plan most expensive first, each pack the budget left still affords, and
    spends what is left by the same preference among the packs it affords.
    """
    costs, members, weights = floor_packs(depth)
    cap, share, budget = P.FLOOR["max_monsters"], P.FLOOR["slot_share"], M.floor_budget(depth)

    def draw(left, slots, affordable):
        fitting = [i for i, cost in enumerate(costs) if cost <= affordable and len(members[i]) <= slots]
        strong = [i for i in fitting if costs[i] >= share * left / slots * len(members[i])]
        pool = strong or fitting
        return rng.choices(pool, weights=[weights[j] for j in pool])[0] if pool else None

    plan, planned, planned_monsters = [], 0.0, 0
    while planned < budget and planned_monsters < cap:
        i = draw(budget - planned, cap - planned_monsters, budget)
        if i is None:
            break
        plan.append(i)
        planned += costs[i]
        planned_monsters += len(members[i])
    remaining, packs, monsters = budget, [], 0
    for i in sorted(plan, key=lambda j: -costs[j]):
        if costs[i] <= remaining:
            packs.append(members[i])
            monsters += len(members[i])
            remaining -= costs[i]
    while remaining > 0 and monsters < cap:
        i = draw(remaining, cap - monsters, remaining)
        if i is None:
            break
        packs.append(members[i])
        monsters += len(members[i])
        remaining -= costs[i]
    return packs


def poisson(rng, lam):
    k, p, limit = 0, 1.0, math.exp(-lam)
    while True:
        p *= rng.random()
        if p <= limit:
            return k
        k += 1


class Live:
    __slots__ = ("m", "hp", "max", "next", "engage", "support_next", "approached", "lo", "hi", "dps", "uptime", "avoid",
                 "radius", "exposed", "poise", "poise_base", "breaks", "broke_at", "staggered", "held", "chilled",
                 "avoid_slowed", "burns")

    def __init__(self, m, h, skill, rng, gap):
        self.m, self.hp, self.max = m, m.hp, m.hp
        self.radius = P.ARCHETYPES[m.archetype]["radius"]
        self.exposed = -1.0    # until when a mark keeps it Vulnerable (VULNERABLE)
        self.held = -1.0       # until when a freeze holds it, Vulnerable as a stagger is
        self.chilled = -1.0    # until when a chill keeps it Slowed, moving at MAGIC `slowed` of its speed
        self.burns = []        # (damage a second, until when), the strongest first, each outlasting those before it
        # Gatekeepers carry their poise meter; the staggers of other monsters are not modeled.
        self.poise_base = M.monster_poise(m.archetype) if m.boss else 0.0
        self.poise, self.breaks, self.broke_at, self.staggered = self.poise_base, 0, -math.inf, -1.0
        if m.kind == "melee":
            self.engage = gap / m.speed if h.ranged or h.opener_hit else gap / (m.speed + P.ENGAGEMENT["close_speed"])
        else:
            self.engage = 0.3
        self.next = self.engage + m.windup
        self.support_next = self.engage
        self.approached = h.ranged or m.kind == "melee"
        per_dart = m.hit / m.darts
        self.lo, self.hi = M.spread_range(per_dart, P.STANDARD["spread"])
        self.dps = monster_dps_at(m, h, skill)
        self.uptime = M.uptime(m)
        self.avoid = M.avoid(h, m.kind, skill, m.speed, m.windup)  # its own kind, kited by its speed
        self.avoid_slowed = M.avoid(h, m.kind, skill, m.speed * P.MAGIC["slowed"], m.windup)  # the same while Slowed


def monster_dps_at(m, h, skill):
    """`M.monster_dps` for a cached monster and hero; both depend only on their names and depths."""
    key = (m.archetype, m.depth, h.name, h.depth, id(skill))
    if key not in _MONSTER_DPS:
        _MONSTER_DPS[key] = M.monster_dps(m, h, skill)
    return _MONSTER_DPS[key]


_MONSTER_DPS = {}


def phase_multiplier(u: Live):
    mult = 1.0
    for threshold, factor in u.m.phases:
        if u.hp < u.max * threshold:
            mult = factor
    return mult


@cache
def spells_by_element() -> dict[str, M.SP.Spell]:
    """Active spells indexed by element name (`Fire`, `Air`, `Water`, `Earth`)."""
    return {s.element: s for s in M.SP.catalog().values()}


@cache
def _spell_elements() -> tuple[str, ...]:
    return tuple(spells_by_element())


@cache
def _boss_spell_efficiency(element: str, level: int) -> float:
    spell = spells_by_element()[element]
    return spell.lone(level, "boss") / max(1.0, spell.mana(level))


def fight(h, state, members, skill, rng):
    """Resolve one pack against the hero; mutates `state` (hp, potions, mana, bolts). Returns False when the hero dies."""
    gap = P.ENGAGEMENT["gap"]
    units = [Live(m, h, skill, rng, gap) for m in members]
    # The element of the hero's spells and missiles: of the CRYSTALS it carries into a gatekeeper fight, each of a
    # different element drawn from the four, the one most effective against the gatekeeper. Other fights draw none.
    gatekeeper = next((m for m in members if m.resistances), None)
    w = P.WEAPONS[h.weapon]
    spread = M.weapon_spread(h.weapon)
    opener_spread = M.weapon_spread(h.opener) if h.opener else spread
    eff = M.landing_efficiency(h, skill)
    ranged = h.ranged
    spell_level = h.spell_level
    base_spell = h.spell
    crystal = None
    if gatekeeper and (by_element := spells_by_element()):
        pool_elements = _spell_elements()
        carried = rng.sample(pool_elements, min(P.CRYSTALS["carried"], len(pool_elements)))
        if base_spell:
            crystal = max(carried, key=lambda e: gatekeeper.share(e) * _boss_spell_efficiency(e, spell_level))
            spell = by_element[crystal]
            spell_mana = spell.mana(spell_level)
            effect_scale = M.crystal_bonus(round(h.depth), crystal)
            spell_hit = (h.spell_hit / h.crystal_scale) * effect_scale
        else:
            crystal = max(carried, key=gatekeeper.share)
            spell, spell_mana, effect_scale, spell_hit = None, 0.0, 1.0, 0.0
    elif base_spell:
        spell = base_spell
        spell_mana = h.spell_mana
        effect_scale = h.crystal_scale
        spell_hit = h.spell_hit
    else:
        spell, spell_mana, effect_scale, spell_hit = None, 0.0, 1.0, 0.0

    spell_mark = spell.marked(spell_level) if spell else 0.0
    spell_push = spell.pushed(spell_level, effect_scale) * P.POISE["push"] if spell else 0.0
    spell_ground = bool(spell and spell.has_status_circle)
    has_chill = bool(spell and spell.of("chill"))
    spell_burns = {}  # (pack size, mean radius): seconds a cast keeps each monster it reaches burning (`spells.lasting`)
    burn_rate = sum(e.chance * e.loss_at(spell_level) for e in spell.of("burn")) if spell else 0.0  # fixed health a second
    spell_freeze = spell.amount("freeze", spell_level, effect_scale) if spell else 0.0
    # The attacks a cast takes from one monster it touches, by whether it is a gatekeeper, which resists the freeze and
    # the push (`spells.stall`). Scale stall by effect_scale where ScalesWithPower applies to holds/push.
    spell_stall = {resists: spell.stall(spell_level, 1, resists=resists, chill=False, power_scale=effect_scale)
                   for resists in (False, True)} if spell else {}
    spell_chills = {}  # (pack size, mean radius): seconds a cast keeps each monster it reaches Slowed (`spells.lasting`)
    # A stagger's dose rides on an aimed spell's direct hits and on an area spell's active waves.
    spell_poise = spell.amount("stagger", spell_level, effect_scale) if spell else 0.0
    direct_poise, area_poise = (spell_poise, 0.0) if spell and spell.aimed else (0.0, spell_poise)
    state.setdefault("casts", 0)
    swing_poise = M.weapon_poise(h.weapon)
    opener_poise = M.weapon_poise(h.opener) if h.opener else 0.0
    avoid = {kind: M.avoid(h, kind, skill) for kind in skill["avoid"]}
    mana = state.setdefault("mana", h.mana)
    t, last, hero_next = 0.0, 0.0, P.ENGAGEMENT["strike"]
    heavy, heavy_ready, heavy_time = P.HEAVY, 0.0, h.heavy
    move = P.MOVES[h.move] if h.move and rng.random() < skill["move"] else None  # not every player thinks of it
    move_ready, raging, ward, warded = 0.0, 0.0, 0.0, 0.0  # when the move is ready, rage and the ward end; the ward's pool
    melee_cap = P.ENGAGEMENT["melee_cap"]

    def rage(start):
        """Works up a rage from `start`, if the move is ready then and a pack or a gatekeeper is worth it; whether it did."""
        nonlocal raging, move_ready
        if not move or h.move != "war_cry" or start < move_ready or not (len(alive) >= 2 or any(u.m.boss for u in alive)):
            return False
        raging, move_ready = start + move["seconds"] + move["lasts"], start + move["seconds"] + move["recharge"]
        return True

    def vulnerable(u):
        """VULNERABLE `damage` while a mark, a freeze or a stagger keeps `u` Vulnerable, else 1."""
        return P.VULNERABLE["damage"] if t < max(u.exposed, u.held, u.staggered) else 1.0

    def hit_unit(u, mean, armor_scale=1.0, spread=spread, poise=0.0, element=None, bonuses=None):
        """
        One hit on `u`, harder while it is Vulnerable (`vulnerable`); `poise` wears a gatekeeper's meter; an `element`
        lands its share (`Monster.share`).
        """
        dmg = rng.uniform(*M.spread_range(mean, spread))
        if rng.random() < h.crit:
            dmg *= P.CRIT_MULTIPLIER
        dmg *= vulnerable(u)
        if t < raging:
            dmg *= move["damage"]
        u.hp -= M.roll_armor(dmg * u.m.share(element), u.m.armor * armor_scale, rng)
        if bonuses:
            u.hp -= dmg * u.m.bonus(bonuses)
        if poise:
            wear(u, poise)

    def wear(u, amount):
        """Poise off a gatekeeper's meter: a break staggers it past its next attack and grows its next meter."""
        if not u.poise_base or u.hp <= 0 or t < u.staggered:
            return
        u.poise -= amount
        if u.poise > 0:
            return
        u.breaks = (u.breaks if t - u.broke_at < P.POISE["memory"] else 0) + 1
        u.broke_at, u.staggered = t, t + SP.stagger_seconds("boss")
        u.poise = u.poise_base * (1 + P.POISE["growth"] * u.breaks)
        u.next = max(u.next, u.staggered + u.m.windup)

    def hold(u, seconds):
        """Holds `u` back `seconds` of its attacks (crowd control), its approach too while it is still coming."""
        if seconds:
            u.next += seconds
            if u.engage > t:
                u.engage += seconds

    def push_back(u, metres, until=None):
        """Pushes `u` `metres` back: a gatekeeper resists and loses the push's poise; anyone else is held back, from
        `until` when the blow also stops it before then."""
        if u.m.boss:
            wear(u, metres * P.POISE["push"])
            return
        if until is not None:
            u.next = max(u.next, until)
        hold(u, SP.push_seconds(metres, u.m.speed))

    def chill(u, seconds):
        """
        Slows `u` for `seconds` (Slowed, MAGIC `slowed` of its speed), a refresh only extending it: a melee monster still
        coming arrives later, and an engaged one is easier to step away from and to kite while it lasts (`avoid_slowed`).
        """
        end = t + seconds
        if not seconds or end <= u.chilled:
            return
        start = max(t, u.chilled)
        left = u.engage - start  # the approach it still walks at full speed once the new stretch begins
        if u.m.kind == "melee" and left > 0:
            f = P.MAGIC["slowed"]
            late = left / f - left if f * (end - start) >= left else (end - start) * (1 - f)
            u.engage += late
            u.next += late
        u.chilled = end

    def ignite(u, dps, seconds):
        """Lights a burn (ActiveBuff.Overlap): the strongest burns for its own seconds, then a weaker one for its rest."""
        if dps <= 0 or seconds <= 0:
            return
        kept = []
        for rate, until in sorted(u.burns + [(dps, t + seconds)], reverse=True):
            if until > (kept[-1][1] if kept else t):
                kept.append((rate, until))
        u.burns = kept

    def stagger(u):
        """Breaks `u`, a monster without a modeled meter: it loses its attacks and takes harder hits for a stagger."""
        seconds = SP.stagger_seconds(u.m.archetype)
        u.staggered = max(u.staggered, t + seconds)
        hold(u, SP.break_hold(seconds))

    def rounded(x):
        """`x` rounded at random to a whole count, keeping its mean."""
        return int(x) + (rng.random() < x % 1)

    while True:
        alive = [u for u in units if u.hp > 0]
        if not alive:
            state["mana"] = mana
            return True
        engaged_melee = [u for u in alive if u.m.kind == "melee" and t >= u.engage][:melee_cap]
        attackers = set(engaged_melee) | {u for u in alive if u.m.kind != "melee" and t >= u.engage}
        nxt = min([hero_next] + [u.next for u in attackers] + [u.engage for u in alive if u.engage > t] or [hero_next])
        t = max(t, nxt)
        dt = t - last
        if dt > 0:
            if h.mana_regen:
                mana = min(h.mana, mana + h.mana_regen * dt)
            for u in alive:
                start = last
                for rate, until in u.burns:
                    burn_end = min(t, until)
                    active = burn_end - start
                    if active > 0:
                        vuln_end = min(burn_end, max(u.exposed, u.held, u.staggered))
                        boosted = max(0.0, vuln_end - start)
                        u.hp -= rate * (boosted * P.VULNERABLE["damage"] + (active - boosted))
                        start = burn_end
        last = t
        alive = [u for u in units if u.hp > 0]
        engaged_melee = [u for u in engaged_melee if u.hp > 0]
        if not alive:
            state["mana"] = mana
            return True
        if hero_next <= t:
            if state["hp"] < skill["potion_at"] * h.hp and state["potions"]:
                # The smallest potion that heals the whole deficit, else the largest.
                missing = h.hp - state["hp"]
                potion = min((p for p in state["potions"] if p >= missing), default=max(state["potions"]))
                state["potions"].remove(potion)
                state["hp"] = min(h.hp, state["hp"] + potion)
                hero_next = t + 1.0
                continue
            opening = h.opener_hit and not any(u.m.kind == "melee" and t >= u.engage for u in alive)
            # A melee hero reaches a melee monster only once it has closed in; the first blow lands a swing later.
            reach = alive if ranged or opening else [u for u in alive if u.m.kind != "melee" or t >= u.engage]
            if not reach:
                hero_next = min(u.engage for u in alive) + P.ENGAGEMENT["strike"]
                if move:
                    rage(max(t, hero_next - move["seconds"]))  # worked up while they close in
                continue
            target = max(reach, key=lambda u: u.dps / max(u.hp, 1e-6))
            if not target.approached:
                target.approached = True
                rage(t)
                hero_next = t + gap / P.ENGAGEMENT["close_speed"] + P.ENGAGEMENT["strike"]
                continue
            if rage(t):
                hero_next = t + move["seconds"]
                continue
            if move and t >= move_ready and h.move != "war_cry" and engaged_melee:
                hero_next = t + move["seconds"]
                move_ready = hero_next + move["recharge"]
                if "absorbs" in move:
                    ward, warded = hero_next + move["lasts"], move["absorbs"] * h.hp
                # The burst and the smoke surround the hero; the charge is aimed, and all it does rides on its contact.
                for i, u in enumerate(engaged_melee if rng.random() < move.get("lands", 1.0) else []):
                    if i and rng.random() >= move["reach"]:
                        continue
                    if "scale" in move:
                        hit_unit(u, h.hit * move["scale"], poise=P.POISE["hit"], bonuses=h.elements)
                    if u.hp <= 0:
                        continue
                    if h.move != "burst":
                        u.exposed = max(u.exposed, hero_next + move["lasts"])
                    if "push" in move:
                        push_back(u, move["push"], until=hero_next)
                    elif not u.m.boss:
                        hold(u, move["held"])
                continue
            if spell and mana >= spell_mana and (len(alive) >= 2 or target.hp > h.hit):
                mana -= spell_mana
                state["casts"] += 1
                n = len(alive)
                radius = sum(u.radius for u in alive) / n
                strikes = spell.strikes(spell_level, n, radius)
                hit, first = spell_hit * spell.scale(spell_level), strikes.direct >= 1
                if has_chill and (n, radius) not in spell_chills:
                    spell_chills[(n, radius)] = spell.lasting("chill", spell_level, n, radius, effect_scale)
                spell_chill = spell_chills.get((n, radius), 0.0)
                if burn_rate > 0 and (n, radius) not in spell_burns:
                    spell_burns[(n, radius)] = spell.lasting("burn", spell_level, n, radius, effect_scale)
                if spell_ground:
                    covered = spell.zone_covered(spell_level, n, radius)
                    ground_odds = max(0.0, (covered - 1.0) / max(1, n - 1)) if n > 1 else 0.0
                else:
                    ground_odds = 0.0
                direct, area = (strikes.direct - first) / n, strikes.area / n
                for u in alive:
                    touched, worn = False, 0.0
                    contacts = [(hit, direct_poise, True)] * ((u is target and first) + rounded(direct))
                    contacts.extend([(hit * strikes.share, area_poise, not spell.aimed)] * rounded(area))
                    for mean, poise, carries in contacts:
                        if rng.random() < eff:
                            hit_unit(u, mean, P.MAGIC_ARMOR_SHARE, poise=poise, element=crystal)
                            worn += poise
                            if carries and not touched:
                                touched = True
                                u.exposed = max(u.exposed, t + spell_mark)
                                if not u.m.boss:
                                    u.held = max(u.held, t + spell_freeze)
                                chill(u, spell_chill)
                    in_ground = spell_ground and ((u is target and touched) or (u is not target and rng.random() < ground_odds and rng.random() < eff))
                    if in_ground and spell_chill and not touched:
                        chill(u, spell_chill)
                    meter = M.monster_poise(u.m.archetype)
                    if worn and meter and not u.poise_base and u.hp > 0 and rng.random() < worn / meter:
                        stagger(u)
                    if (touched or in_ground) and burn_rate > 0:
                        ignite(u, burn_rate * u.m.share(crystal), spell_burns[(n, radius)])
                    if touched and u.m.boss and spell_push:
                        wear(u, spell_push)
                    if u.hp > 0 and touched:
                        hold(u, spell_stall[u.m.boss])
                hero_next = t + P.MAGIC["cast"]
                continue
            # The loaded special bolt, while the crossbow is in hand: at a pack, or at a gatekeeper.
            if (state.get("bolts", 0) > 0 and (h.opener if opening else h.weapon) == "crossbow"
                    and (len(alive) >= 2 or target.m.boss)):
                state["bolts"] -= 1
                bolt = rng.choices(BOLT_KINDS, cum_weights=BOLT_ODDS)[0]
                mean, armor, poise = h.bolt_hit * bolt["scale"], bolt.get("armor", 1.0), BOLT_POISE + bolt.get("poise", 0.0)
                element = bolt.get("element")
                bonuses = h.opener_elements if opening else h.elements
                others = [u for u in alive if u is not target]
                # A triple's side bolts strike a lone monster too when it stands close enough for its body to catch them.
                volley = 1 + (2 if not others and M.bolt_side_hits(bolt, target.radius) else 0)
                for _ in range(volley):
                    if rng.random() < (1.0 if bolt.get("homing") else eff) * (1 - target.m.guard):
                        hit_unit(target, mean, armor, spread=BOLT_SPREAD, poise=poise, element=element, bonuses=bonuses)
                if target.hp > 0:
                    if bolt.get("breaks") and not target.poise_base:
                        stagger(target)
                    hold(target, SP.hold_seconds(bolt.get("hold", 0.0)))
                    chill(target, bolt.get("chill", 0.0))
                    target.held = max(target.held, t + bolt.get("hold", 0.0))
                extra = min(1.0, bolt.get("pack", 0.0) / len(others)) if others else 0
                passes = bolt.get("pierce", 0)
                for u in others:
                    if bolt.get("splash"):
                        if rng.random() < SP.near(bolt["radius"] + u.radius) and rng.random() < eff:
                            hit_unit(u, mean * bolt["splash"], armor, spread=BOLT_SPREAD, element=element, bonuses=bonuses)
                    elif passes and rng.random() < P.BOLTS["line"]:
                        passes -= 1
                        if rng.random() < eff:
                            hit_unit(u, mean, armor, spread=BOLT_SPREAD, poise=poise, element=element, bonuses=bonuses)
                    elif rng.random() < extra and rng.random() < eff:
                        hit_unit(u, mean, armor, spread=BOLT_SPREAD, poise=poise, element=element, bonuses=bonuses)
                hero_next = t + BOLT_CYCLE
                continue
            if heavy_time and not opening and t >= heavy_ready:
                # Every engaged monster takes it through its guard; its push holds back all but a gatekeeper, which
                # resists it and loses the push's poise instead.
                for u in [target] + [u for u in engaged_melee if u is not target]:
                    if rng.random() < eff:
                        hit_unit(u, h.hit * heavy["scale"], poise=swing_poise * heavy["poise"], bonuses=h.elements)
                        if u.m.boss:
                            wear(u, heavy["push"] * P.POISE["push"])
                    if u.m.kind == "melee" and not u.m.boss:
                        u.next = max(u.next, t + heavy["contact"] * heavy_time)
                        hold(u, SP.push_seconds(heavy["push"], u.m.speed))
                hero_next = t + heavy_time
                heavy_ready = hero_next + heavy["cooldown"]
                continue
            if opening:
                if rng.random() < skill["efficiency"] * (1 - target.m.guard):
                    hit_unit(target, h.opener_hit, spread=opener_spread, poise=opener_poise, bonuses=h.opener_elements)
                hero_next = t + h.opener_cycle
                continue
            if "darts" in w:
                # Each dart homes on its own monster: the target and the next ones the hero would pick, the darts dealt
                # out evenly among them, so a lone monster takes them all.
                marks = [target] + sorted((u for u in reach if u is not target), key=lambda u: u.dps / max(u.hp, 1e-6),
                                          reverse=True)[:w["darts"] - 1]
                for k, u in enumerate(marks):
                    if rng.random() < eff * (1 - u.m.guard):
                        darts = (k + 1) * w["darts"] // len(marks) - k * w["darts"] // len(marks)
                        for _ in range(darts):
                            hit_unit(u, h.hit * w["dart_scale"], P.MAGIC_ARMOR_SHARE, poise=swing_poise, element=crystal)
                        mana = min(h.mana, mana + darts * h.mana_on_hit)
            elif rng.random() < eff * (1 - target.m.guard):
                hit_unit(target, h.hit, poise=swing_poise, bonuses=h.elements)
            # Every other engaged monster is in the swing's arc on its own chance, so a crowd of three can all be struck.
            cleave = w.get("cleave", 0.0)
            for u in [u for u in engaged_melee if u is not target and u.hp > 0] if cleave > 0 else []:
                if rng.random() < cleave and rng.random() < eff:
                    hit_unit(u, h.hit, poise=swing_poise, bonuses=h.elements)
            hero_next = t + h.cycle
            continue
        for u in sorted(attackers, key=lambda x: x.next):
            if u.next > t or u.hp <= 0:
                continue
            u.next = t + u.m.cycle
            if u.m.support and t >= u.support_next:
                hurt = [a for a in alive if a is not u and a.hp > 0 and a.hp < 0.75 * a.max]
                if hurt:
                    ally = min(hurt, key=lambda a: a.hp / a.max)
                    ally.hp = min(ally.max, ally.hp + u.m.support["heal"] * ally.max)
                    u.support_next = t + u.m.support["cycle"]
                    continue
            if rng.random() >= u.uptime:
                continue  # the hero kept this attack from starting
            kind = "area" if u.m.area and rng.random() < u.m.area else u.m.kind
            own = u.avoid_slowed if t < u.chilled else u.avoid
            if rng.random() < (own if kind == u.m.kind else avoid[kind]):
                continue
            mult = phase_multiplier(u)
            # A caster's missiles and a gatekeeper's area attack pass armor, as in `M.monster_dps`.
            armor = h.armor * (P.MAGIC_ARMOR_SHARE if kind in ("homing", "area") else 1.0)
            for _ in range(u.m.darts):
                dmg = rng.uniform(u.lo, u.hi) * mult
                dmg = M.roll_armor(dmg, armor, rng)
                chance, extra = u.m.status
                if dmg > 0 and rng.random() < chance:
                    dmg += extra * (u.lo + u.hi) / 2
                if t < ward and warded > 0:
                    taken = min(dmg, warded)
                    warded -= taken
                    dmg -= taken
                state["hp"] -= dmg
            if state["hp"] <= 0:
                state["mana"] = mana
                return False
            break


def gauntlets(rng) -> dict[int, str]:
    """
    One run's gauntlets as `GauntletProfile` deals them, {depth: hazard}: HAZARDS `per_run` on average, one on a floor
    of each equal band of the floors that can hold one, each from a different gauntlet room.
    """
    g, floors = P.HAZARDS, M.gauntlet_depths()
    deck = [kind for kind, n in g["rooms"].items() for _ in range(n)]
    rooms = rng.sample(deck, min(len(floors), len(deck), int(g["per_run"]) + (rng.random() < g["per_run"] % 1)))
    count = len(rooms)
    return {rng.choice(floors[len(floors) * band // count:len(floors) * (band + 1) // count]): room
            for band, room in enumerate(rooms)}


def run(name, skill_name, rng):
    """Return the floor where the hero died, or VICTORY after clearing the final floor."""
    skill = P.SKILL[skill_name]
    state = {"hp": None, "potions": [M.potion_points("small")] * P.SUPPLY["starting_potions"],
             "bolts": P.CLASSES[name.partition("/")[0]].get("bolts", 0)}
    food, previous_max, gauntlet = 0, 0.0, gauntlets(rng)
    for d in range(1, P.DEPTHS + 1):
        h = hero_at(name, d)
        state["hp"] = h.hp if state["hp"] is None else state["hp"] + (h.hp - previous_max)
        previous_max = h.hp
        sizes = M.potion_sizes_at(d)
        state["potions"] += [M.potion_points(rng.choices(list(sizes), list(sizes.values()))[0])
                             for _ in range(poisson(rng, M.healing_potions(d))) if rng.random() < skill["potion_known"]]
        food += poisson(rng, M.food_found(d))
        state["bolts"] += poisson(rng, M.bolts_found(d))
        if d in P.SUPPLY["fountain_depths"]:
            state["hp"] = h.hp
        for _ in range(poisson(rng, P.TRAPS["per_floor"] * P.TRAPS["triggers"])):
            roll, share = rng.random(), M.launcher_share(d)
            if share <= roll:
                state["hp"] -= M.roll_armor(M.trap_damage(d), h.armor, rng)
            elif roll < share * P.LAUNCHERS["hits"]:
                state["hp"] -= M.roll_armor(M.launcher_damage(d), h.armor, rng)
            if state["hp"] <= 0:
                return d
        # The gauntlet guards the descent; like the traps, its hits come before the fights, whose potions cover them.
        for _ in range(poisson(rng, P.HAZARDS["hits"]) if d in gauntlet else 0):
            hit = M.line_damage(M.hazard_line(gauntlet[d]), d)
            state["hp"] -= hit if gauntlet[d] == "fireball" else M.roll_armor(hit, h.armor, rng)
            if state["hp"] <= 0:
                return d
        packs = compose_floor(d, rng)
        if M.is_gatekeeper_floor(d):
            packs.append(gatekeeper_party(d))
        for pack in packs:
            while state["hp"] < 0.6 * h.hp and food > 0:
                state["hp"] = min(h.hp, state["hp"] + M.food_heal())
                food -= 1
            rest(h, state)
            if not fight(h, state, pack, skill, rng):
                return d
    return P.VICTORY


def rest(h, state):
    """Exploring between packs: mana regenerates for the rest time, health does not."""
    state["mana"] = min(h.mana, state.get("mana", h.mana) + h.mana_regen * P.ENGAGEMENT["rest"])


def health_lost(h, state, pack, skill, rng):
    """Share of max health one pack takes from a hero who cannot die and drinks nothing; keeps `state`'s mana."""
    state["hp"] = 1e12
    fight(h, state, pack, skill, rng)
    return (1e12 - state["hp"]) / h.hp


def floor_fights(h, depth, skill, rng, floors):
    """
    Plays `floors` floors of packs at `depth` with one state across them, resting between packs and finding each
    floor's bolts; yields each pack's health lost (`health_lost`) and the state after it.
    """
    state = {"potions": [], "mana": h.mana, "bolts": 0}
    for _ in range(floors):
        state["bolts"] += poisson(rng, M.bolts_found(depth))
        for pack in compose_floor(depth, rng):
            rest(h, state)
            yield health_lost(h, state, pack, skill, rng), state


def packs_cost(name, depth, skill, rng, floors):
    """
    Mean share of max health one floor's packs take (`floor_fights`), and the spells the hero casts a pack; the floor's
    traps cost `M.trap_cost`.
    """
    lost, fights, state = 0.0, 0, {}
    for loss, state in floor_fights(hero_at(name, depth), depth, skill, rng, floors):
        lost, fights = lost + loss, fights + 1
    return lost / floors, state.get("casts", 0) / max(1, fights)


def gatekeeper_party(depth):
    """The gatekeeper, authored for its own floor, and its escort of the realm's ordinary monsters."""
    return [monster_at("boss", depth)] + [monster_at(a, M.authored_depth(depth)) for a in M.gatekeeper_escort(depth)]


def boss_cost(name, depth, skill, rng, fights):
    """
    Mean share of max health a gatekeeper and its escort take from a hero who arrives with full mana and one floor's
    bolts.
    """
    h = hero_at(name, depth)
    boss = gatekeeper_party(depth)
    return sum(health_lost(h, {"potions": [], "mana": h.mana, "bolts": poisson(rng, M.bolts_found(depth))}, boss, skill, rng)
               for _ in range(fights)) / fights


def parity_table(costs, tolerance):
    rows = []
    for d, by_class in costs.items():
        mean = sum(by_class[c] for c in CLASS_NAMES) / len(CLASS_NAMES)
        row = [d, f"{mean:.0%}"]
        for name in ["reference"] + CLASS_NAMES:
            ratio = by_class[name] / mean
            row.append(f"{ratio:.2f}" + ("" if abs(ratio - 1) <= tolerance else "*"))
        rows.append(row)
    table(["depth", "class mean", "reference"] + CLASS_NAMES, rows)


def job_rng(seed, skill_name, name):
    """A Monte Carlo job's own random stream: its numbers depend on the seed, skill and class, not on the other jobs."""
    return random.Random(f"{seed}:{skill_name}:{name}")


def in_parallel(job, *args):
    """`job` mapped over `args` on a process pool; jobs are independent, each with its own random stream."""
    with ProcessPoolExecutor() as pool:
        return list(pool.map(job, *args))


GATEKEEPER_DEPTHS = [d for d in range(1, P.DEPTHS + 1) if M.is_gatekeeper_floor(d)]


@contextmanager
def floor_settings(floor=None):
    """FLOOR with `floor`'s overrides for the duration of the block; its own values come back afterwards."""
    saved = dict(P.FLOOR)
    P.FLOOR.update(floor or {})
    try:
        yield
    finally:
        P.FLOOR.clear()
        P.FLOOR.update(saved)


def attrition_job(name, floors, seed, floor=None, gatekeepers=True):
    """
    One class's attrition at every depth, at REFERENCE_SKILL without potions and under FLOOR `floor` overrides: each
    floor's packs, its traps, its expected gauntlet, with `gatekeepers` each gatekeeper, and the spells cast a pack.
    """
    with floor_settings(floor):
        rng, skill = job_rng(seed, P.REFERENCE_SKILL, name), P.SKILL[P.REFERENCE_SKILL]
        depths = range(1, P.DEPTHS + 1)
        packs = {d: packs_cost(name, d, skill, rng, floors) for d in depths}
        return ({d: cost for d, (cost, _) in packs.items()},
                {d: M.trap_cost(hero_at(name, d)) for d in depths},
                {d: M.gauntlet_cost(hero_at(name, d)) for d in depths},
                {d: boss_cost(name, d, skill, rng, floors) for d in GATEKEEPER_DEPTHS} if gatekeepers else {},
                {d: casts for d, (_, casts) in packs.items()})


def class_attrition(names, floors, seed, floor=None, gatekeepers=True) -> dict:
    """`attrition_job` for each class of `names`, in parallel: {name: (packs, traps, gauntlets, gatekeepers, casts)}."""
    job = partial(attrition_job, floors=floors, seed=seed, floor=floor, gatekeepers=gatekeepers)
    return dict(zip(names, in_parallel(job, names)))


def class_mean(costs: dict, part: int) -> dict:
    """The playable classes' mean of one part of `class_attrition`'s results, per depth."""
    return {d: sum(costs[n][part][d] for n in CLASS_NAMES) / len(CLASS_NAMES) for d in costs[CLASS_NAMES[0]][part]}


def report_parity(floors, seed, runs):
    names = ["reference"] + CLASS_NAMES
    costs = class_attrition(names, floors, seed)
    # A realm's ordinary floors are costed by the one before its gatekeeper's.
    floor = {d: {n: floor_cost(costs[n], d - 1) for n in names} for d in GATEKEEPER_DEPTHS}
    boss = {d: {n: floor_cost(costs[n], d) + costs[n][3][d] for n in names} for d in GATEKEEPER_DEPTHS}
    realm = {d: {n: realm_cost(costs[n], d) for n in names} for d in GATEKEEPER_DEPTHS}
    print(f"Health lost relative to the class mean ({P.REFERENCE_SKILL} skill, no potions, {floors} samples). "
          "Below 1 is stronger; * = outside tolerance.\n")
    print(f"Realm: its floors and the gatekeeper (parity, +-{P.PARITY_TOLERANCE:.0%})")
    parity_table(realm, P.PARITY_TOLERANCE)
    print(f"Ordinary floor, the one before the gatekeeper's (matchup, +-{P.MATCHUP_TOLERANCE:.0%})")
    parity_table(floor, P.MATCHUP_TOLERANCE)
    print(f"Gatekeeper floor: its packs and traps and the gatekeeper (matchup, +-{P.MATCHUP_TOLERANCE:.0%})")
    parity_table(boss, P.MATCHUP_TOLERANCE)
    jobs = partial(survival_job, P.REFERENCE_SKILL, runs=runs, seed=seed)
    report_survival_parity(dict(zip(CLASS_NAMES, in_parallel(jobs, CLASS_NAMES))))


def spell_job(spell, floors, seed):
    """The Mage's `attrition_job`, casting `spell` in place of its class spell."""
    P.CLASSES["mage"]["spell"] = spell
    hero_at.cache_clear()
    return attrition_job("mage", floors, seed)


def floor_cost(costs, d):
    """A floor's cost at depth `d` from `attrition_job`'s results, the gatekeeper aside: its packs, traps and gauntlets."""
    packs, traps, gauntlets = costs[:3]
    return packs[d] + traps[d] + gauntlets[d]


def realm_cost(costs, d):
    """
    A realm's cost at gatekeeper depth `d` from `attrition_job`'s results: its ordinary floors, each costed by the one
    before the gatekeeper's, and the gatekeeper's floor.
    """
    return (d - M.realm_depths(d)[0]) * floor_cost(costs, d - 1) + (floor_cost(costs, d) + costs[3][d])


def realm_mean(costs) -> dict:
    """The playable classes' mean `realm_cost` at each gatekeeper depth, from `class_attrition`'s results."""
    return {d: sum(realm_cost(costs[n], d) for n in CLASS_NAMES) / len(CLASS_NAMES) for d in GATEKEEPER_DEPTHS}


def report_spells(floors, seed):
    """
    Each spell as the Mage's class spell: its realm cost (`report_parity`) over the class mean with the class spells,
    so a spell priced at parity with the others lands near the Mage's own row.
    """
    costs = class_attrition(["reference"] + CLASS_NAMES, floors, seed)
    names = list(M.SP.catalog())
    by_spell = dict(zip(names, in_parallel(partial(spell_job, floors=floors, seed=seed), names)))
    mean = realm_mean(costs)
    print(f"The Mage's realm cost with each spell over the class mean ({P.REFERENCE_SKILL} skill, no potions, {floors} "
          f"samples); the class spell is {P.CLASSES['mage']['spell']}. Below 1 is stronger.\n")
    table(["spell"] + [str(d) for d in GATEKEEPER_DEPTHS],
          [[name] + [f"{realm_cost(c, d) / mean[d]:.2f}" for d in GATEKEEPER_DEPTHS] for name, c in by_spell.items()])


def report_offhand(cls, floors, seed):
    """
    What a class's off hand is worth: its realm cost (`report_parity`) with a shield, with nothing, with a wand of
    each spell and with a two-handed kind it uses in both hands (the Mage's staff),
    over its cost with its own off hand and over the class mean (the parity band), and the casts a pack. A class of
    two-handed weapons (the Barbarian) holds its one-handed `alternate` for the off hands, so its rows compare the
    two-hander with a one-hander and a shield. An off-hand wand takes L from the class move; the game has them switched
    off (`Inventory.AllowsOffhandWands`), so those rows price a build no hero can wear today.
    """
    c = P.CLASSES[cls]
    own = c.get("offhand")
    one_hand = f"{cls}@{c.get('alternate', c['weapon'])}" if P.WEAPONS[c["weapon"]]["hands"] == 2 else cls
    builds = [cls] + [f"{one_hand}/{o}" for o in ["shield", ""] if o != own or one_hand != cls]
    builds += [f"{one_hand}/{name}" for name in P.SPELL_LEVELS]
    builds += [f"{cls}@{k}" for k in c["uses"] if P.WEAPONS[k]["hands"] == 2 != P.WEAPONS[c["weapon"]]["hands"]]
    results = class_attrition(list(dict.fromkeys(builds + CLASS_NAMES)), floors, seed)  # one pool for both
    base = {d: realm_cost(results[cls], d) for d in GATEKEEPER_DEPTHS}
    mean = realm_mean(results)
    print(f"The {cls}'s realm cost by off hand over its own ({own or 'none'}) and over the class mean (parity, "
          f"+-{P.PARITY_TOLERANCE:.0%}; * = outside), and spells cast a pack ({P.REFERENCE_SKILL} skill, no potions, "
          f"{floors} samples). Below 1 is stronger.\n")

    def parity(cost, d):
        ratio = cost / mean[d]
        return f"{ratio:.2f}" + ("*" if abs(ratio - 1) > P.PARITY_TOLERANCE else "")
    table(["build"] + [f"own {d}" for d in GATEKEEPER_DEPTHS] + [f"mean {d}" for d in GATEKEEPER_DEPTHS]
          + [f"casts {d}" for d in GATEKEEPER_DEPTHS],
          [[b] + [f"{realm_cost(r, d) / base[d]:.2f}" for d in GATEKEEPER_DEPTHS]
           + [parity(realm_cost(r, d), d) for d in GATEKEEPER_DEPTHS]
           + [f"{r[4][d]:.1f}" for d in GATEKEEPER_DEPTHS] for b, r in zip(builds, map(results.get, builds))])


def survival_job(skill_name, name, runs, seed, floor=None):
    """The depth each of `runs` runs of one class at one skill reached, under FLOOR `floor` overrides."""
    with floor_settings(floor):
        rng = job_rng(seed, skill_name, name)
        return [run(name, skill_name, rng) for _ in range(runs)]


def arrival(reached, depth) -> float:
    """Share of runs that arrived at `depth`."""
    return sum(r >= depth for r in reached) / len(reached)


def milestone(depth):
    """Distinguish entering the final floor from clearing it."""
    return "victory" if depth == P.VICTORY else f"depth {depth}"


def survival_parity(reached):
    """Compare cumulative odds of clearing each realm. A death on the gatekeeper floor misses that boundary."""
    for gate in GATEKEEPER_DEPTHS:
        odds = {name: arrival(reached[name], gate + 1) for name in CLASS_NAMES}
        mean = statistics.mean(odds.values())
        # Compare before rounding. Exactly five percentage points is still inside the band.
        outside = [name for name, rate in odds.items() if abs(rate - mean) > P.SURVIVAL_TOLERANCE + 1e-12]
        yield gate, mean, odds, outside


def report_survival_parity(reached):
    """Use all playable classes for the mean, even when the reference hero is also simulated."""
    if not all(name in reached for name in CLASS_NAMES):
        print("Survival parity skipped. Include all playable classes to compare against the class mean.")
        return
    runs = len(reached[CLASS_NAMES[0]])
    print(f"Survival parity ({P.REFERENCE_SKILL}, {runs} runs per class, "
          f"±{100 * P.SURVIVAL_TOLERANCE:g} percentage points from the mean, * outside)")
    rows = []
    failures = 0
    for gate, mean, odds, outside in survival_parity(reached):
        label = "victory" if gate == P.DEPTHS else f"cleared {gate}"
        failures += len(outside)
        rows.append([label, f"{mean:.1%}"] + [f"{odds[name]:.1%}" + ("*" if name in outside else "")
                                              for name in CLASS_NAMES])
    table(["milestone", "class mean"] + CLASS_NAMES, rows)
    print(f"Survival parity failed at {failures} class milestones." if failures else "Survival parity passed.")


def report_fit(floors, seed, rounds=3, runs=1000):
    """
    Sizes FLOOR's budget (a line from depth 1 to 24) and gatekeeper share to ATTRITION, the class mean at
    REFERENCE_SKILL without potions: packs cost in proportion to the budget they spend; traps, gauntlets and
    gatekeepers do not.
    Prints the attrition it reaches and the arrival odds of the reference hero against TARGETS.
    """
    target = P.ATTRITION
    floor = dict(budget=P.FLOOR["budget"], boss_budget_share=P.FLOOR["boss_budget_share"])
    ordinary = [d for d in range(1, P.DEPTHS + 1) if not M.is_gatekeeper_floor(d)]
    costs = class_attrition(CLASS_NAMES, floors, seed, floor)
    traps, gauntlets, boss = class_mean(costs, 1), class_mean(costs, 2), class_mean(costs, 3)  # budget-independent
    fixed = {d: traps[d] + gauntlets[d] for d in traps}
    for _ in range(rounds):
        packs = class_mean(costs, 0)
        need = [M.lerp(floor["budget"], d) * (target["floor"] - fixed[d]) / packs[d] for d in ordinary]
        slope, intercept = statistics.linear_regression(ordinary, need)
        share = floor["boss_budget_share"]
        shares = [share * max(0.0, target["gatekeeper_floor"] - fixed[d] - boss[d]) / packs[d] for d in GATEKEEPER_DEPTHS]
        floor = dict(budget=(round(intercept + slope, 1), round(intercept + slope * P.DEPTHS, 1)),
                     boss_budget_share=round(min(1.0, sum(shares) / len(shares)), 2))
        costs = class_attrition(CLASS_NAMES, floors, seed, floor, gatekeepers=False)
    packs = class_mean(costs, 0)
    changed = floor != {k: P.FLOOR[k] for k in floor}
    print(f"Attrition: {P.REFERENCE_SKILL} skill, class mean, no potions; targets: ordinary floor "
          f"{target['floor']:.0%}, gatekeeper floor {target['gatekeeper_floor']:.0%}\n")
    rng, rows = random.Random(seed), []
    with floor_settings(floor):
        for d in range(1, P.DEPTHS + 1):
            gatekeeper = boss.get(d, 0.0)
            monsters = sum(sum(len(p) for p in compose_floor(d, rng)) for _ in range(200)) / 200
            rows.append([d, "gatekeeper" if gatekeeper else "", f"{M.floor_budget(d):.1f}", f"{monsters:.1f}",
                         f"{packs[d]:.0%}", f"{traps[d]:.0%}", f"{gauntlets[d]:.1%}" if gauntlets[d] else "",
                         f"{gatekeeper:.0%}" if gatekeeper else "", f"{packs[d] + fixed[d] + gatekeeper:.0%}"])
    table(["depth", "", "budget", "monsters", "packs", "traps", "gauntlet", "gatekeeper", "attrition"], rows)
    print(f"\nFLOOR: budget={floor['budget']}, boss_budget_share={floor['boss_budget_share']}"
          + ("  (differs from params.py: set it, then `derive`)" if changed else ""))
    skills = list(P.SKILL)
    reached = dict(zip(skills, in_parallel(partial(survival_job, name="reference", runs=runs, seed=seed, floor=floor), skills)))
    depths = sorted({d for t in P.TARGETS.values() for d in t})
    print(f"\nArrival odds of the reference hero ({runs} runs) against TARGETS")
    table(["skill"] + [milestone(d) for d in depths],
          [[skill] + [f"{arrival(reached[skill], d):.0%}" + (f" / {P.TARGETS[skill][d]:.0%}" if d in P.TARGETS[skill] else "")
                      for d in depths] for skill in skills])


def report_survival(runs, seed, classes):
    jobs = list(itertools.product(P.SKILL, classes))
    results = dict(zip(jobs, in_parallel(partial(survival_job, runs=runs, seed=seed), *zip(*jobs))))
    print(f"Probability of reaching each floor and clearing the final floor ({runs} runs each)\n")
    shown = [d for d in (2, 3, 4, 5, 7, 10, 13, 16, 19, 22) if d < P.DEPTHS] + [P.DEPTHS, P.VICTORY]
    flagged = []
    for skill_name in P.SKILL:
        rows = []
        for name in classes:
            reached = results[skill_name, name]
            row = [name]
            for d in shown:
                row.append(f"{arrival(reached, d):.0%}")
            rows.append(row)
            for d, target in P.TARGETS.get(skill_name, {}).items():
                actual = arrival(reached, d)
                if abs(actual - target) > P.TARGET_TOLERANCE:
                    flagged.append(f"{skill_name} {name}: {milestone(d)} = {actual:.0%}, target {target:.0%}")
        print(f"{skill_name} (targets: " + ", ".join(f"{milestone(d)}: {p:.0%}" for d, p in P.TARGETS.get(skill_name, {}).items()) + ")")
        table(["class"] + [str(d) for d in shown[:-1]] + ["victory"], rows)
    print("Off difficulty target:" if flagged else "All difficulty targets met.")
    for f in flagged:
        print("  " + f)
    report_survival_parity({name: results[P.REFERENCE_SKILL, name] for name in classes})


# --- Content evaluation ------------------------------------------------------------------------------

def parse_range(text):
    lo, hi = (float(x) for x in text.split("-"))
    return lo, hi


def evaluate_weapon(args):
    d = M.tier_depth(args.tier)
    skill = P.SKILL[P.REFERENCE_SKILL]
    m = M.monster("standard", d)
    lo, hi = parse_range(args.damage)
    ref = M.hero("reference", d)
    budget = M.reference_weapon_hit(d)
    item = net_dps(lo, hi, args.cycle, m)
    reference = net_dps(*M.spread_range(budget, M.weapon_spread("sword_1h")), P.WEAPONS["sword_1h"]["cycle"], m)
    ratio = item / reference
    print(f"T{args.tier} on curve at depth {d}; reference sword {rng_range(budget, M.weapon_spread('sword_1h'))} "
          f"every {P.WEAPONS['sword_1h']['cycle']}s")
    print(f"Damage per second vs the standard monster: {item:.1f} ({ratio:.0%} of the reference sword)")
    if args.hands == 2:
        shielded = M.duel_cost(m, M.hero("knight", d), skill)
        print("Two-handed: compare its DPS share against the off-hand it gives up (shield or second weapon); "
              f"a knight's shield saves {1 - shielded / M.duel_cost(m, ref, skill):.0%} of the duel cost at this depth.")


def net_dps(lo, hi, cycle, m):
    return M.net_hit(lo, hi, m.armor) / cycle


def evaluate_armor(args):
    d = M.tier_depth(args.tier)
    target = M.slot_armor(args.slot, args.weight, d, found=False)
    print(f"T{args.tier} {args.weight} {args.slot} on curve at depth {d}: target {target:.1f} armor; "
          f"this piece has {args.armor:g} ({args.armor / target:.0%} of target)")
    m, skill = M.monster("standard", d), P.SKILL[P.REFERENCE_SKILL]
    base = M.hero("reference", d)
    with_piece = M.hero("reference", d)
    with_piece.armor += args.armor - (target if args.slot != "shield" else 0)
    print(f"Reference duel cost vs standard: {M.duel_cost(m, base, skill):.1%} -> {M.duel_cost(m, with_piece, skill):.1%}")


def evaluate_monster(args):
    lo, hi = parse_range(args.damage)
    m = M.Monster(archetype="custom", depth=args.depth, hp=args.hp, armor=args.armor, hit=(lo + hi) / 2,
                  cycle=args.cycle, kind=args.kind, speed=args.speed, guard=args.guard, darts=args.darts,
                  boss=args.boss, windup=args.windup)
    level = M.threat_level(m)
    print(f"Threat level {level:.1f}; XP {M.xp_reward(m):.0f}")
    for d in sorted({max(1, round(level) - 3), args.depth, min(P.DEPTHS, round(level) + 3)}):
        print(f"  at depth {d}: costs {M.cost_units(m, d):.2f} standard monsters, "
              f"{M.duel_cost(m, M.hero('reference', d), P.SKILL[P.REFERENCE_SKILL]):.1%} of the reference hero's health")


# --- Game content ---------------------------------------------------------------------------------------

def report_audit(categories, match):
    """Every authored value the model sets that is off its target, with each category's summary."""
    off_total = 0
    for g in C.collect(categories, match):
        print(f"## {g.name}\n")
        if g.rows:
            table(g.headers, g.rows)
        off = [v for v in g.values if v.off > P.AUDIT_TOLERANCE]
        off_total += len(off)
        if off:
            table(["item", "value", "now", "target", "off"],
                  [[v.item, v.key, *v.shown, f"{v.off:.0%}"] for v in off])
        for note in g.notes:
            print(f"- {note}")
        if g.notes:
            print()
    print(f"{off_total} values off target by more than {P.AUDIT_TOLERANCE:.0%}. `derive` writes the targets.")


def report_threat():
    """What the game measured of every monster, pack and gatekeeper phase, and what each is worth, dearest first."""
    if not (prices := X.prices()):
        print("Nothing measured yet; run `measure`.")
        return
    known, measured = X.parties(), X.load()
    print("Measured in the combat arena: damage per second on a hero without armor who never dodges or guards, standing")
    print("still (dps) and walking up to the monsters (closing), and the share of the reference hero's health a fight takes")
    print("at half, normal and double damage (+: unfinished). `cost` is that fight in standard fights at the party's depth;")
    print("`together` how much more a pack costs than its members met one at a time.\n")

    def together(key):
        scenes = known[key]["scenes"]
        alone = [prices.get(Path(scene).stem) for scene in scenes]
        if len(scenes) == 1 or None in alone:
            return ""
        growth = M.cost_growth()
        return f"{prices[key]['cost'] / sum(growth ** (a['level'] - prices[key]['depth']) for a in alone):.1f}x"

    rows = []
    for key, price in sorted(prices.items(), key=lambda item: -item[1]["cost"]):
        standing = measured[key]["phases"][0]
        fights = [f"{share:.0%}{'+' if fight['finished'] < 1 else ''}" for share, fight in zip(price["shares"], measured[key]["fights"])]
        rows.append([known[key]["names"][0], len(known[key]["scenes"]), f"{price['depth']:g}", f"{standing['dps']:.1f}",
                     f"{standing['error']:.0%}", f"{standing['closing']['dps']:.1f}", *fights, f"{price['cost']:.2f}",
                     together(key), f"{price['level']:.1f}"])
    table(["party", "size", "depth", "dps", "+-", "closing", "half", "normal", "double", "cost", "together", "threat level"], rows)
    print("Phases, by the share of health each starts at\n")
    table(["party", "from health", "dps", "+-", "closing", "damage by delivery, closing"],
          [[known[key]["names"][0], f"{phase['below']:.0%}", f"{phase['dps']:.1f}", f"{phase['error']:.0%}",
            f"{phase['closing']['dps']:.1f}",
            ", ".join(f"{kind} {part['dps']:.1f}" for kind, part in phase["closing"]["kinds"].items())]
           for key in prices if len(measured[key]["phases"]) > 1 for phase in measured[key]["phases"]])
    if outdated := X.stale():
        print(f"{len(outdated)} parties changed since they were measured; run `measure`.")


def report_supply(depths, seeds, samples, save=False):
    """
    Runs the game's loot supply probe headless and compares healing, food and gear per floor with SUPPLY, and reports the
    gold a floor holds, which shop prices are checked against (shops are bounded by stock, not modeled). With `save`,
    writes the weapons each depth drops to `weapon_supply.json` (params.WEAPON_SUPPLY).
    """
    import subprocess
    import tempfile
    from concurrent.futures import ThreadPoolExecutor
    first, _, last = depths.partition("-")
    folder = Path(tempfile.mkdtemp())

    def probe(depth: int) -> dict:
        # One engine per depth: a long multi-floor run in one process could abort in the engine, and depths run in parallel.
        out = folder / f"supply_{depth}.json"
        subprocess.run([str(X.GODOT), "--headless", "--path", str(R.ROOT), "res://scenes/debug/balance/loot_supply_probe.tscn",
                        "--", f"--supply-out={out}", f"--supply-depths={depth}", f"--supply-seeds={seeds}",
                        f"--supply-samples={samples}"], check=True, capture_output=True)
        return json.loads(out.read_text())

    report = {}
    with ThreadPoolExecutor(max_workers=4) as pool:
        for part in pool.map(probe, range(int(first), int(last or first) + 1)):
            report.update(part)
    if save:
        path = P.WEAPON_SUPPLY_PATH
        path.write_text(json.dumps(dict(seeds=seeds, samples=samples, depths=weapon_supply(report)), indent=1) + "\n")
        cpath = P.CRYSTAL_SUPPLY_PATH
        cpath.write_text(json.dumps(dict(seeds=seeds, samples=samples, depths=crystal_supply(report)), indent=1) + "\n")
        print(f"Wrote the weapon and crystal supplies of depths {depths} to {path.name} and {cpath.name}\n")
    s = P.SUPPLY
    print(f"Items per floor from the real loot generator ({seeds} floors per depth), against SUPPLY\n")
    rows = []
    for depth, items in sorted(report.items(), key=lambda pair: int(pair[0])):
        potions = {k.split(":")[1]: v for k, v in items.items() if k.startswith("potion.healing:")}
        attribute = sum(v for k, v in items.items() if k.split(":")[0] in C.ATTRIBUTE_POTIONS)
        heal = sum(v * M.potion_points(size) for size, v in potions.items()) / M.reference_hp(int(depth))
        gear = ", ".join(f"{k.split(':')[1]} {v:.1f}" for k, v in sorted(items.items()) if k.startswith("gear:"))
        rows.append([depth, f"{items.get('monsters', 0):.1f}", f"{sum(potions.values()):.2f}", f"{M.healing_potions(int(depth)):.2f}",
                     f"{heal:.0%}", f"{M.healing_share(int(depth)):.0%}", f"{attribute:.2f}",
                     f"{M.lerp(s['attribute_potions']['per_floor'], int(depth)):.2f}", f"{items.get('food', 0):.2f}",
                     f"{M.food_found(int(depth)):.2f}", f"{items.get('gold', 0):.0f}", f"{items.get('CrossbowBolt', 0):.1f}",
                     f"{M.bolts_found(int(depth)):.1f}", gear])
    table(["depth", "monsters", "healing potions", "model", "healing", "model", "attribute potions", "model", "food",
           "model", "gold", "bolts", "model",
           "gear"], rows)


def crystal_supply(report: dict) -> dict:
    """Crystal drops per depth merged as [element, quality, expected_count]."""
    supply = {}
    for depth, items in report.items():
        merged = {}
        for key, count in items.items():
            if not key.startswith("crystal|"):
                continue
            _, element, quality = key.split("|")
            entry = (element, quality)
            merged[entry] = merged.get(entry, 0.0) + count
        supply[depth] = [[element, quality, round(count, 4)] for (element, quality), count in sorted(merged.items())]
    return supply


def weapon_supply(report: dict) -> dict:
    """
    The probe's weapons per depth as [kind, mean hit per swing, expected count, tier, base]: each rolled weapon's mean
    damage times its combo's average damage scale and its base's speed (GRADES), so a quick base's small hits count at
    its kind's swing rate, merged by kind, mean, tier and base. Tier and base give what it asks (REQUIREMENTS).
    """
    supply = {}
    for depth, items in report.items():
        merged = {}
        for key, count in items.items():
            if not key.startswith("weapon|"):
                continue
            _, definition, mean, element, fraction = key.split("|")
            f = R.load(definition)
            kind = C.weapon_kind(f, f.main)
            if kind is None:
                continue
            per_swing = round(float(mean) * C.combo_scales(f, f.main)[0] * C.grade(f)[0], 3)
            entry = (kind, per_swing, int(f.get(f.main, "Tier", 1)), C.weapon_base(f), element, float(fraction))
            merged[entry] = merged.get(entry, 0.0) + count
        supply[depth] = [[kind, mean, round(count, 4), tier, base, element, bonus]
                         for (kind, mean, tier, base, element, bonus), count in sorted(merged.items())]
    return supply


def report_bot_classes(match, seeds, mana):
    """Every class kit against every encounter, played by the hero bot, and what the class move is worth to it."""
    report_worth(B.classes(match, seeds, mana))


def report_worth(fights):
    """What the class move is worth to each kit over `fights` (`bot.classes`), by floors and against gatekeepers."""
    for title, boss, floors in [("Ordinary packs", False, None), *[(f"Ordinary packs, floors {a}-{b}", False, (a, b)) for a, b in ((1, 5), (6, 15), (16, 25))],
                                ("Gatekeepers", True, None)]:
        chosen = [f for f in fights if f["boss"] == boss and (not floors or floors[0] <= f["depth"] <= floors[1])]
        if not chosen:
            continue
        print(f"\n{title} ({len({f['party'] for f in chosen})}): health lost per fight, without the class move and with it")
        table(["class", "with", "no L", "with L", "saved", "margin", "deaths", "with L", "seconds", "with L"],
              [[row["kit"][0], row["kit"][1], f"{row['plain']:.0%}", f"{row['moved']:.0%}", f"{row['saved']:.0%}", f"{row['margin']:.0%}",
                f"{row['died']:.0%}", f"{row['moved_died']:.0%}", f"{row['seconds']:.1f}", f"{row['moved_seconds']:.1f}"] for row in B.worth(chosen)])
    print("\nLosses over a full bar are deaths. `saved` is health a fight, `margin` its 95% margin over the fights. The bot is not validated"
          " against people: trust the move's worth to a kit more than one kit against another.")


def report_class_fights():
    """What the saved fights cost each class, by realm, and what its class move is worth."""
    if not (entries := F.load()):
        print("No fights saved yet; run `fights`.")
        return
    names = [kit[0] for kit in F.KITS]
    for title, boss in (("Ordinary packs", False), ("Gatekeepers", True)):
        rows = []
        for realm in W.realms():
            chosen = [e for e in entries if e["boss"] == boss and e["move"] and realm["first"] <= e["depth"] <= realm["last"]]
            by_class = {name: [min(1.0, fight[0]) for e in chosen if e["kit"][0] == name for fight in e["fights"]] for name in names}
            if not all(by_class.values()):
                continue
            means = {name: statistics.fmean(lost) for name, lost in by_class.items()}
            rows.append([realm["id"], len({e["party"] for e in chosen}), f"{statistics.fmean(means.values()):.0%}"]
                        + [f"{means[name]:.0%} ({statistics.fmean(x >= 1 for x in by_class[name]):.0%})" for name in names])
        print(f"\n{title}: health lost per fight with the class move, and the share of fights that took a full bar")
        table(["realm", "encounters", "mean"] + names, rows)
    print("\nThe class move, where each encounter first appears:")
    report_worth(F.with_and_without(entries))
    if outdated := F.missing():
        print(f"\n{len(outdated)} setups are missing or changed since they were fought; run `fights`.")


def report_bot(logs, seeds):
    """What the hero bot avoids: against recorded players when given their logs, else in every party, saved."""
    if logs:
        rows = B.check(logs, seeds)
        total = sum(row[1] for row in rows)
        miss = lambda guess: sum(row[1] * abs(guess(row) - row[2]) for row in rows) / total
        usual = min((row[2] for row in rows), key=lambda share: miss(lambda row: share))  # the best single guess
        table(["monster", "people", "avoided", "margin", "bot", "avoided"],
              [[name, n, f"{share:.0%}", f"{margin:.0%}", played, f"{bot:.0%}"] for name, n, share, margin, played, bot in rows])
        print(f"mean miss {miss(lambda row: row[5]):.1%}; the best single guess, {usual:.0%} for every monster, misses by "
              f"{miss(lambda row: usual):.1%}. Only recordings the bot was not tuned on can show that it is worth trusting.")
        return
    share = lambda value: "-" if value is None else f"{value:.0%}"
    table(["party", "attacks", "avoided", "health", "seconds", "won", "of flat"],
          [[party["names"][0], party["attacks"], share(party["avoided"]), share(party["taken"]), f"{party['seconds']:.1f}",
            share(party["finished"]), share(party["through"])]
           for party in sorted(B.measure(seeds).values(), key=lambda party: -(party["through"] or 0))])


def report_calibration(paths):
    """
    Measured avoidance per attack kind, hero efficiency, rear hits and crits, and how often monsters attacked while
    fighting, from traces, placed against the skill tiers and the model's attack rhythm. Traces of the crowd-control
    scenarios go to `crowd_control.report` instead.
    """
    import crowd_control as CC  # it builds on this module
    staged = [path for path in paths if CC.staged(path)]
    if staged:
        CC.report(staged)
    paths = [path for path in paths if path not in staged]
    if not paths:
        return
    traces = [T.read_trace(path) for path in paths]
    attacks = [a for t in traces for a in t["attacks"]]

    def nearest(value, field, kind=None, tried=()):
        # A tier's avoidance is taken at the wind-ups the player actually faced (REACTION).
        tiers = {name: (sum(min(0.95, s["avoid"][kind] * M.reaction(s, kind, a["windup"])) for a in tried) / len(tried) if kind
                        else s[field]) for name, s in P.SKILL.items()}
        return min(tiers, key=lambda name: abs(tiers[name] - value))

    rows = []
    for kind in ("melee", "ranged", "homing", "area"):
        tried = [a for a in attacks if not a["hero"] and a["kind"] == kind]
        if tried:
            avoided = 1 - sum(a["landed"] for a in tried) / len(tried)
            rows.append([f"monster {kind} avoided", len(tried), f"{avoided:.0%}", nearest(avoided, "avoid", kind, tried)])
    swings = [a for a in attacks if a["hero"]]
    if swings:
        efficiency = sum(a["landed"] for a in swings) / len(swings)
        rows.append(["hero attacks landed", len(swings), f"{efficiency:.0%}", nearest(efficiency, "efficiency")])
    print(f"Calibration from {len(paths)} trace(s); compare with SKILL in params.py\n")
    if not rows:
        print("No attacks recorded.")
        return
    table(["measure", "attacks", "share", "closest skill tier"], rows)

    bands = {}
    for a in attacks:
        if not a["hero"] and a["kind"] in P.REACTION["measured_at"] and a["windup"] is not None:
            bands.setdefault((a["kind"], round(a["windup"] * 10) / 10), []).append(a["landed"])
    if bands:
        print("\nMonster attacks avoided by wind-up, to fit REACTION (footwork and crowds mix in on floors)\n")
        table(["kind", "wind-up", "attacks", "avoided"] + list(P.SKILL),
              [[kind, f"{windup:.1f} s", len(landed), f"{1 - sum(landed) / len(landed):.0%}"]
               + [f"{min(0.95, s['avoid'][kind] * M.reaction(s, kind, windup)):.0%}" for s in P.SKILL.values()]
               for (kind, windup), landed in sorted(bands.items())])

    hits = [h for t in traces for h in t["hits"]]
    if hits:
        total = sum(h["damage"] for h in hits) or 1
        print(f"\nThe hero's {len(hits)} damaging hits (the model counts neither rear hits nor their bonus)\n")
        table(["hits", "share of hits", "share of damage"],
              [[name, f"{sum(h[name] for h in hits) / len(hits):.0%}",
                f"{sum(h['damage'] for h in hits if h[name]) / total:.0%}"] for name in ("rear", "critical")])

    crowds = [c for t in traces for c in t["crowds"] if c["near"] >= 2]
    if crowds:
        measured = sum(c["measured"] for c in crowds)
        print(f"\nMelee swings in a crowd of two or more monsters, to fit WEAPONS `cleave`: the chance each other monster "
              f"in the crowd is struck too. {measured} of {len(crowds)} crowds were counted within the swing's reach; the "
              f"rest are guessed from monsters that attacked within {T.CROWD_WINDOW:.0f} s, which reads high\n")
        by_style = {}
        for c in crowds:
            by_style.setdefault(".".join(c["style"].split(".")[:2]), []).append(c)
        rows = []
        for style, group in sorted(by_style.items()):
            others = sum(c["near"] - 1 for c in group)
            kind = T.weapon_kind(style)
            rows.append([style, len(group), f"{sum(c['near'] for c in group) / len(group):.1f}",
                         f"{sum(c['struck'] for c in group) / len(group):.2f}",
                         f"{sum(c['struck'] - 1 for c in group) / others:.2f}",
                         f"{P.WEAPONS[kind].get('cleave', 0):.2f}" if kind else "-"])
        table(["style", "swings", "crowd", "struck", "chance each", "model"], rows)

    archetypes = C.monster_archetypes()
    by_archetype = {}
    for f in (f for t in traces for f in t["fights"]):
        archetype = archetypes.get(f["name"])
        if archetype and f["end"] - f["start"] >= 1.0:
            by_archetype.setdefault(archetype, []).append(f)
    if by_archetype:
        print("\nMonster attacks while fighting, against the model's rhythm (uptime below 100% means the hero kept "
              "attacks from starting)\n")
        rows = []
        for archetype, group in sorted(by_archetype.items()):
            seconds = sum(f["end"] - f["start"] for f in group)
            count = sum(f["attacks"] for f in group)
            cycle = P.ARCHETYPES[archetype]["cycle"]
            rows.append([archetype, len(group), count, f"{seconds:.0f}", f"{seconds / max(count, 1):.1f}", f"{cycle:.1f}",
                         f"{count * cycle / seconds:.0%}"])
        table(["archetype", "monsters", "attacks", "seconds fighting", "seconds per attack", "model", "uptime"], rows)


def read_playtest(path):
    """Floors of a playtest log (the debug menu's Playtest tool): what each held and what the hero found, used, took and gained."""
    floors, floor = [], None
    for record in T.records(path):
        event, data, time = record["event"], record["data"], record["time"]
        hero = T.is_hero(record["actor"])
        if event == "floor.entered":
            floor = dict(depth=data["depth"], start=time, end=time, monsters=len(data["monsters"]), nests=data["nests"], kills=0, xp=0,
                         damage=0.0, healed=0.0, found=Counter(), used=Counter(), gear=[], level=None, max_health=None,
                         died=False, loose=Counter(item_label(i) for i in data["loose_items"]), chests=data["chests"])
            floors.append(floor)
            continue
        if floor is None:
            continue
        floor["end"] = time
        if event == "actor.died":
            floor["kills"] += 1
        elif event == "hero.xp":
            floor["xp"] += data["xp"]
        elif event == "damage.resolved" and hero and data["outcome"] == "Damaged":
            floor["damage"] += data["damage"]
        elif event == "health.healed" and hero:
            floor["healed"] += data["amount"] / data["max_health"]
        elif event == "item.picked_up":
            item = data["item"]
            floor["found"][item_label(item)] += item["quantity"]
            if item.get("tier") is not None:
                floor["gear"].append(gear_label(item))
        elif event == "item.consumed":
            floor["used"][item_label(data["item"])] += 1
        elif event == "hero.snapshot":
            if floor["level"] is None:
                floor["level"], floor["max_health"] = data["level"], data["max_health"]
            floor["level_out"] = data["level"]
            floor["died"] |= data["reason"] == "died"
    return floors


def gear_label(item):
    """Weapons, staves and armor by tier and kind, jewelry by type: `T2 weapon`, `ring.strength`."""
    if item["kind"] in ("Weapon", "MagicStaff", "Armor"):
        return f"T{item['tier']} {'staff' if item['kind'] == 'MagicStaff' else item['kind'].lower()}"
    return item.get("type_id") or item["kind"]


def item_label(item):
    """Potions by kind and size (`potion.healing:small`), other items by type."""
    if item.get("type_id"):
        return f"{item['type_id']}:{item['form']}" if item.get("form") else item["type_id"]
    return item["kind"]


def game_version(path) -> str:
    """The game version a log was recorded on; logs from before 2026-12-23 do not name it."""
    started = next((r["data"] for r in T.records(path) if r["event"] == "run.started"), {})
    if "save_version" not in started:
        return "unknown game version"
    return f"commit {started['commit'] or 'unknown'}, save version {started['save_version']}"


def report_playtest(paths):
    """Per-floor summary of recorded playtests against the model's expectations, then the measured skill profile."""
    rows = []
    for path in paths:
        for f in read_playtest(path):
            heal = sorted((k.split(":")[-1], n) for k, n in f["found"].items() if k.startswith("potion.healing"))
            used = sum(n for k, n in f["used"].items() if k.startswith("potion.healing"))
            health = f["max_health"] or 1
            level = f"{f['level']}" + (f"→{f['level_out']}" if f.get("level_out", f["level"]) != f["level"] else "")
            expected = M.healing_share(int(f["depth"]))
            planned = f"{f['monsters']}" + (f"+{f['nests']} nests" if f["nests"] else "")
            rows.append([f["depth"], f"{(f['end'] - f['start']) / 60:.1f}", f"{f['kills']}/{planned}", f["xp"],
                         level, f"{f['damage'] / health:.1f}", f"{f['healed']:.0%}", f"{expected:.0%}",
                         ", ".join(f"{n} {size}" for size, n in heal) or "-", used, ", ".join(f["gear"]) or "-",
                         "died" if f["died"] else ""])
    for path in paths:
        print(f"{Path(path).name}: {game_version(path)}")
    print(f"\nPlaytest from {len(paths)} log(s): damage and healing in the hero's max health on arrival\n")
    table(["depth", "minutes", "kills", "xp", "level", "damage taken", "healed", "model healing", "healing potions found",
           "used", "gear found", ""], rows)
    print()
    report_fights(paths)
    report_identities(paths)
    report_statuses(paths)
    report_calibration(paths)


def _actor_root(path: str) -> str:
    """The node path of the actor a node belongs to: the level's runtime child it sits under."""
    parts = path.split("/")
    return "/".join(parts[:parts.index("RuntimeWorld") + 2]) if "RuntimeWorld" in parts else path


def read_fights(path):
    """
    What each monster in a playtest log took and dealt: the hero's contacts on it (blocked ones included) from the first
    to its death, and its damage to the hero; plus the damage of floor traps, of gauntlets and of the hero's own supplies, such as
    spoiled food (each as damage and hits), and the first weapon the hero picked up. A
    monster is named by the ID its hits carry, else by its death; in logs from before hits named their source, one that
    never died goes by its node's name when that is a monster's.
    """
    fights, names = defaultdict(lambda: dict(contacts=0, first=None, died=None, dealt=0.0, hits=0, lingering=False)), {}
    by_id = C.monster_names()
    hazards, first_weapon, depth = dict(traps=[0.0, 0], gauntlets=[0.0, 0], supplies=[0.0, 0]), None, 0
    for record in T.records(path):
        event, data, time = record["event"], record["data"], record["time"]
        if event == "floor.entered":
            depth = data["depth"]
        elif event == "actor.died" and data.get("monster"):
            names[record["actor"]] = data["monster"]
            fights[record["actor"]]["died"] = time
        elif event == "item.picked_up" and data["item"]["kind"] == "Weapon" and first_weapon is None:
            first_weapon = dict(time=time, depth=depth, **data["item"])
        elif event == "damage.resolved":
            owner, target, damage = data.get("owner", ""), _actor_root(record["actor"]), data.get("damage") or 0.0
            if T.is_hero(owner + "/"):
                fight = fights[target]
                fight["contacts"] += 1
                fight["first"] = time if fight["first"] is None else fight["first"]
                if data.get("target_id") in by_id:
                    names[target] = by_id[data["target_id"]]
            elif T.is_hero(record["actor"]):
                if data.get("cause") == "Item" or "/FloorContent/" in owner:
                    hazard = hazards["supplies" if data.get("cause") == "Item" else "gauntlets" if "/Gauntlet/" in owner else "traps"]
                    hazard[0] += damage
                    hazard[1] += 1
                else:
                    # A lasting effect outlives its maker: without an owner, its ticks go by what it came from, and are
                    # no monster of their own.
                    source = _actor_root(owner) or data.get("source_id") or ""
                    fight = fights[source]
                    fight["lingering"] = not owner
                    if data.get("source_id") in by_id:
                        names[source] = by_id[data["source_id"]]
                    fight["dealt"] += damage
                    fight["hits"] += 1
    by_node = T.monsters_by_node()
    for actor, fight in fights.items():
        fight["name"] = names.get(actor) or by_node(actor)
    return list(fights.values()), hazards, first_weapon


def report_fights(paths):
    """Per monster type: hero hits to kill, time to kill and the damage it dealt; then trap and gauntlet damage and first
    weapons."""
    archetypes = C.monster_archetypes()
    by_name, hazards, weapons = defaultdict(list), defaultdict(lambda: [0.0, 0]), []
    for path in paths:
        fights, found, weapon = read_fights(path)
        for fight in fights:
            by_name[fight["name"]].append(fight)
        for kind, (damage, hits) in found.items():
            hazards[kind][0] += damage
            hazards[kind][1] += hits
        if weapon:
            weapons.append((Path(path).name, weapon))
    rows = []
    for name, fights in sorted(by_name.items(), key=lambda item: -sum(f["dealt"] for f in item[1])):
        killed = [f for f in fights if f["died"] is not None and f["contacts"]]
        contacts = [f["contacts"] for f in killed]
        seconds = [f["died"] - f["first"] for f in killed]
        dealt = sum(f["dealt"] for f in fights)
        if not killed and not dealt:
            continue  # props the hero struck, which neither die as monsters nor hit back
        rows.append([name, archetypes.get(name, "-"), len(killed),
                     f"{sum(contacts) / len(contacts):.1f} ({min(contacts)}-{max(contacts)})" if contacts else "-",
                     sum(1 for n in contacts if n == 1), f"{sum(seconds) / len(seconds):.1f}" if seconds else "-",
                     sum(f["hits"] for f in fights), f"{dealt:.1f}", f"{dealt / max(sum(not f['lingering'] for f in fights), 1):.1f}"])
    print("Monsters the hero fought: hero contacts to kill (blocked ones count), seconds from the first contact, and the "
          "damage they dealt\n")
    table(["monster", "archetype", "killed", "hits to kill", "one-hit kills", "seconds", "hits on hero", "damage dealt",
           "per monster"], rows)
    (traps, trap_hits), (gauntlets, gauntlet_hits) = hazards["traps"], hazards["gauntlets"]
    print(f"\nFloor traps: {trap_hits} hits, {traps:.1f} damage. Gauntlets: {gauntlet_hits} hits, {gauntlets:.1f} damage. "
          f"Own supplies: {hazards['supplies'][1]} hits, {hazards['supplies'][0]:.1f} damage.")
    for name, w in weapons:
        print(f"First weapon found ({name}): {w['name']} (T{w['tier']} {w['quality']}{', cursed' if w.get('cursed') else ''})"
              f" on depth {w['depth']} at {int(w['time'] // 60)}:{int(w['time'] % 60):02d}.")
    print()


def report_identities(paths):
    """
    Each hidden item type the hero found (potions, scrolls, jewelry), by its real name: how many were found and used,
    and how its identity came out. Then every cursed item the hero put on.
    """
    found, used, names, identified, cursed = Counter(), Counter(), {}, {}, []
    for path in paths:
        for record in T.records(path):
            event, data = record["event"], record["data"]
            item = data.get("item", {})
            if event == "item.picked_up" and item.get("type_id"):
                found[item["type_id"]] += item["quantity"]
                names.setdefault(item["type_id"], item["name"])
            elif event == "item.consumed" and item.get("type_id"):
                used[item["type_id"]] += 1
                names.setdefault(item["type_id"], item["name"])
            elif event == "item.identified":
                identified.setdefault(data["type_id"], data.get("by", "?"))
                names.setdefault(data["type_id"], data["name"])
            elif event == "item.equipped" and item.get("cursed"):
                cursed.append(item["name"])
    if not found and not identified:
        return
    print("Hidden item types: found, used and how each was identified (Use = drunk, eaten or read; Wear; Scroll)\n")
    rows = [[type_id, names.get(type_id, ""), found[type_id], used[type_id], identified.get(type_id, "never")]
            for type_id in sorted(set(found) | set(identified))]
    table(["type", "real name", "found", "used", "identified by"], rows)
    print(f"Cursed items put on: {', '.join(cursed) if cursed else 'none'}\n")


def report_statuses(paths):
    """
    Each timed effect on the hero (potions, food, venom, spells): how often it started or was refreshed, how long it
    lasted in all, how it ended, and the health poison took.
    """
    started, refreshed, seconds, poison = Counter(), Counter(), Counter(), Counter()
    conditions, ends, open_since = {}, defaultdict(Counter), defaultdict(list)
    for path in paths:
        for record in T.records(path):
            event, data, actor = record["event"], record["data"], record["actor"]
            if not T.is_hero(actor) or not event.startswith(("buff.", "status.tick")):
                continue
            name = data.get("buff", "")
            if event == "status.tick":
                poison[name] += data["amount"]
                continue
            if event in ("buff.applied", "buff.restored"):
                started[name] += 1
                conditions[name] = data.get("condition") or ""
                open_since[(path, name)].append(record["time"])
            elif event == "buff.refreshed":
                refreshed[name] += 1
            elif event == "buff.ended":
                ends[name][data.get("cause") or "?"] += 1
                if open_since[(path, name)]:
                    seconds[name] += record["time"] - open_since[(path, name)].pop(0)
    if not started:
        return
    print("Timed effects on the hero: starts, refreshes, time active, how they ended and poison taken\n")
    rows = [[name, conditions[name], started[name], refreshed[name], f"{seconds[name]:.0f}",
             ", ".join(f"{cause} {n}" for cause, n in sorted(ends[name].items())), f"{poison[name]:g}" if poison[name] else ""]
            for name in sorted(started)]
    table(["effect", "condition", "started", "refreshed", "seconds", "ended", "poison"], rows)


def derive(categories, match):
    """Write every target into its .tres file; git shows what changed."""
    groups = C.collect(categories, match)
    written = 0
    for g in groups:
        for v in g.values:
            if v.omitted_at is not None and v.target == v.omitted_at:
                written += v.file.unset(v.section, v.key)
            else:
                written += v.file.set(v.section, v.key, v.target)
        for note in g.notes:
            print(f"- {g.name}: {note}")
    changed = R.save_all()
    print(f"Wrote {written} values to {len(changed)} files:")
    for path in changed:
        print(f"  {R.to_res(path)}")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest="command")
    for name in ("progression", "monsters", "gear", "classes", "xp"):
        sub.add_parser(name)
    sl = sub.add_parser("spells", help="the Mage's realm cost with each spell as its class spell")
    sl.add_argument("--floors", type=int, default=200)
    sl.add_argument("--seed", type=int, default=1)
    oh = sub.add_parser("offhand", help="a class's realm cost with each off hand: shield, nothing, a wand of each spell")
    oh.add_argument("--cls", default="knight")
    oh.add_argument("--floors", type=int, default=200)
    oh.add_argument("--seed", type=int, default=1)
    pa = sub.add_parser("parity")
    pa.add_argument("--floors", type=int, default=200)
    pa.add_argument("--runs", type=int, default=300, help="full runs per class for survival parity")
    pa.add_argument("--seed", type=int, default=1)
    fi = sub.add_parser("fit", help="size the floor budget to ATTRITION and report arrival odds")
    fi.add_argument("--floors", type=int, default=100)
    fi.add_argument("--seed", type=int, default=1)
    s = sub.add_parser("survival")
    s.add_argument("--runs", type=int, default=300)
    s.add_argument("--seed", type=int, default=1)
    s.add_argument("--classes", default=",".join(["reference"] + CLASS_NAMES))
    w = sub.add_parser("weapon")
    w.add_argument("--tier", type=int, required=True)
    w.add_argument("--damage", required=True)
    w.add_argument("--cycle", type=float, default=0.5)
    w.add_argument("--hands", type=int, default=1)
    a = sub.add_parser("armor")
    a.add_argument("--tier", type=int, required=True)
    a.add_argument("--slot", choices=["body", "helmet", "shield"], required=True)
    a.add_argument("--armor", type=float, required=True)
    a.add_argument("--weight", choices=list(P.GEAR["weight"]), default="medium")
    m = sub.add_parser("monster")
    m.add_argument("--depth", type=int, required=True)
    m.add_argument("--hp", type=float, required=True)
    m.add_argument("--armor", type=float, default=0)
    m.add_argument("--damage", required=True)
    m.add_argument("--cycle", type=float, default=2.2)
    m.add_argument("--windup", type=float, default=0.35, help="seconds from an attack's start to its contact")
    m.add_argument("--kind", choices=["melee", "ranged", "homing"], default="melee")
    m.add_argument("--speed", type=float, default=2.8)
    m.add_argument("--guard", type=float, default=0.0)
    m.add_argument("--darts", type=int, default=1)
    m.add_argument("--boss", action="store_true")
    cal = sub.add_parser("calibrate")
    cal.add_argument("traces", nargs="+", help="combat-arena traces (--combat-log) or playtest logs")
    pt = sub.add_parser("playtest")
    pt.add_argument("logs", nargs="+", help="playtest logs from the debug menu's Playtest tool (user://playtests/)")
    sp = sub.add_parser("supply")
    sp.add_argument("--depths", default="1-3")
    sp.add_argument("--seeds", type=int, default=12)
    sp.add_argument("--samples", type=int, default=40)
    sp.add_argument("--save", action="store_true", help="write the weapons each depth drops to weapon_supply.json")
    me = sub.add_parser("measure", help="play the monsters, packs and gatekeeper phases that changed in the game and save what they deal")
    me.add_argument("--all", action="store_true", help="measure every party again, as after changing how monsters act in C#")
    me.add_argument("--match", action="append", help="only parties whose name or scene contains this text (repeatable)")
    me.add_argument("--seeds", type=int, default=X.SEEDS, help="runs per phase and per fight speed")
    bt = sub.add_parser("bot", help="let the hero bot fight every party and save what it avoids, or check it against playtests")
    bt.add_argument("--check", nargs="+", metavar="LOG", help="compare it with these playtest logs instead")
    bt.add_argument("--seeds", type=int, help="fights per party: 6, or 2 of each class setup")
    bt.add_argument("--mana", type=float, default=1.0, help="with --classes, the share of mana an ordinary fight starts with")
    bt.add_argument("--classes", nargs="*", metavar="ENCOUNTER",
                    help="play every class's kits, with and without the class move, against the encounters matching these texts (all by default)")
    fg = sub.add_parser("fights", help="let the hero bot fight every encounter as every class and save each fight")
    fg.add_argument("--all", action="store_true", help="fight everything again, as after changing how anyone fights in C#")
    fg.add_argument("--match", action="append", help="only encounters whose name or scene contains this text (repeatable)")
    fg.add_argument("--report", action="store_true", help="only show the saved fights")
    sub.add_parser("threat", help="the measured monsters and packs, and what each is worth")
    for name in ("audit", "derive"):
        c = sub.add_parser(name)
        c.add_argument("--only", default=",".join(C.CATEGORIES), help="categories: " + ", ".join(C.CATEGORIES))
        c.add_argument("--match", action="append", help="only resources whose path contains this text (repeatable)")
    args = parser.parse_args()
    match args.command:
        case None | "progression":
            report_progression()
        case "monsters":
            report_monsters()
        case "gear":
            report_gear()
        case "classes":
            report_classes()
        case "xp":
            report_xp()
        case "parity":
            report_parity(args.floors, args.seed, args.runs)
        case "spells":
            report_spells(args.floors, args.seed)
        case "offhand":
            report_offhand(args.cls, args.floors, args.seed)
        case "fit":
            report_fit(args.floors, args.seed)
        case "survival":
            report_survival(args.runs, args.seed, args.classes.split(","))
        case "weapon":
            evaluate_weapon(args)
        case "armor":
            evaluate_armor(args)
        case "monster":
            evaluate_monster(args)
        case "calibrate":
            report_calibration(args.traces)
        case "playtest":
            report_playtest(args.logs)
        case "supply":
            report_supply(args.depths, args.seeds, args.samples, args.save)
        case "measure":
            print(f"Measured {len(X.measure(args.match, args.all, args.seeds))} parties into {X.PATH.name}; `derive --only threat` writes what they are worth.")
        case "bot":
            if args.classes is not None:
                report_bot_classes(args.classes, args.seeds or 2, args.mana)
            else:
                report_bot(args.check, args.seeds or 6)
        case "fights":
            if not args.report:
                F.measure(args.match, args.all)
            report_class_fights()
        case "threat":
            report_threat()
        case "audit" | "derive":
            categories = [c.strip() for c in args.only.split(",")]
            unknown = set(categories) - set(C.CATEGORIES)
            if unknown:
                parser.error(f"unknown categories: {', '.join(sorted(unknown))}")
            (report_audit if args.command == "audit" else derive)(categories, args.match)


if __name__ == "__main__":
    main()
