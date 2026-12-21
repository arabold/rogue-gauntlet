"""
Formulas of the balance model (docs/balance-model.md). Pure functions over `params`; the only game data they read is
the world atlas (`world.py`) and the spells (`spells.py`), which the game authors and the model prices.

One currency runs through everything: the hero's health. A monster's cost is the share of the hero's
maximum health it is expected to take before it dies; its threat level is the depth at which that cost
equals a standard monster's; its XP follows from its threat level.
"""
from __future__ import annotations

import functools
import math
from dataclasses import dataclass, field

import params as P
import resources as R
import spells as SP
import world as W


# --- Combat primitives (mirror the implemented rules) ---------------------------------------------

def lerp(pair, depth: float) -> float:
    """A `(depth 1, depth 24)` parameter at `depth`, held flat outside the run."""
    a, b = pair
    t = min(1.0, max(0.0, (depth - 1) / (P.DEPTHS - 1)))
    return a + (b - a) * t


def mitigate(hit: float, armor: float) -> float:
    """
    Mean damage of a physical hit through `armor`, as the game's `ArmorRules.Mitigate`: armor blocks a uniform roll in
    [0, armor], but the hit deals at least the minimum (a smaller hit deals itself).
    """
    floor = P.ARMOR["minimum"]
    if hit <= floor or armor <= 0:
        return max(0.0, hit)
    if hit >= floor + armor:
        return hit - armor / 2
    return floor + (hit - floor) ** 2 / (2 * armor)


def roll_armor(hit: float, armor: float, rng) -> float:
    """One physical hit through `armor`, rolled as the game does (`mitigate` is its mean)."""
    if hit <= 0:
        return 0.0
    return max(min(hit, P.ARMOR["minimum"]), hit - rng.uniform(0, armor)) if armor > 0 else hit


def net_hit(lo: float, hi: float, armor: float) -> float:
    """Mean damage of a hit rolled uniformly in [lo, hi] through `armor` (`mitigate`), in closed form."""
    lo, hi = max(0.0, lo), max(0.0, hi)
    if armor <= 0:
        return (lo + hi) / 2
    if hi - lo < 1e-9:
        return mitigate(lo, armor)
    floor = P.ARMOR["minimum"]
    knee = floor + armor  # above it the whole roll comes off; between floor and knee the minimum may hold
    pieces = (
        (0.0, floor, lambda h: h * h / 2),
        (floor, knee, lambda h: floor * h + (h - floor) ** 3 / (6 * armor)),
        (knee, float("inf"), lambda h: h * h / 2 - armor * h / 2),
    )
    total = sum(f(min(hi, b)) - f(max(lo, a)) for a, b, f in pieces if lo < b and hi > a)
    return total / (hi - lo)


def spread_range(mean: float, spread: float):
    return mean * (1 - spread), mean * (1 + spread)


def weapon_spread(kind: str) -> float:
    """How far a weapon kind's damage range reaches either side of its mean, as a share of it."""
    return P.WEAPONS[kind]["spread"]


# --- Hero ---------------------------------------------------------------------------------------

@dataclass
class Hero:
    name: str
    depth: float
    level: float
    hp: float
    armor: float
    weapon: str
    hit: float                 # mean hit of the main weapon before armor and crit
    crit: float
    cycle: float
    mana: float = 0.0
    mana_regen: float = 0.0
    mana_on_hit: float = 0.0   # mana each landed dart restores (MAGIC)
    spell: SP.Spell | None = None  # the class spell, which scales off the focus's hit
    spell_level: int = 1       # the focus's tier
    spell_hit: float = 0.0     # the hit of the focus that casts it (with crystal rarity applied)
    crystal_scale: float = 1.0 # expected SpellCrystal PowerScale (Normal/Magic/Rare) for the hero's spell element
    mana_scale: float = 1.0    # the cast's price over the spell's: more through an off-hand wand the hero cannot handle
    avoid_bonus: dict = field(default_factory=dict)
    speed: float = P.ENGAGEMENT["hero_speed"]   # movement speed in the class's armor
    opener: str | None = None  # the weapon kind of a ranged opener before closing in
    opener_hit: float = 0.0
    opener_cycle: float = 0.0
    elements: dict[str, float] = field(default_factory=dict)
    opener_elements: dict[str, float] = field(default_factory=dict)
    offhand: str | None = None  # "shield", an off-hand wand's spell, or None for an empty off hand

    @property
    def ranged(self) -> bool:
        return P.WEAPONS[self.weapon].get("ranged", False)

    @property
    def bolt_hit(self) -> float:
        """The crossbow hit a special bolt scales from: the main weapon's or the opener's; 0 without a crossbow."""
        return self.hit if self.weapon == "crossbow" else self.opener_hit if self.opener == "crossbow" else 0.0

    @functools.cached_property
    def spell_mana(self) -> float:
        """Mana one cast of the class spell costs at the focus's level, priced once (`hero` sets the spell)."""
        return self.spell.mana(self.spell_level) * self.mana_scale if self.spell else 0.0

    @property
    def heavy(self) -> float:
        """Seconds the main weapon's heavy attack (HEAVY) takes; 0 for ranged weapons, which have none."""
        return 0.0 if self.ranged else heavy_seconds(self.weapon)

    @property
    def shove(self) -> float:
        """
        Seconds the shove (SHOVE) of a ranged main hand with an empty off hand takes; 0 otherwise: a melee hero shoves
        too, but answers a pack with its heavy attack, so its shove stays unpriced, and an off-hand item takes the key.
        """
        return P.SHOVE["seconds"] if self.ranged and not self.offhand else 0.0


def focus_level(depth: float) -> int:
    """The spell level a focus casts at `depth`: the tier on curve there (a focus's tier is its spell's level)."""
    return max([1] + [t for t in range(1, 6) if tier_depth(t) <= depth])


def heavy_seconds(kind: str) -> float:
    """Seconds a melee kind's heavy attack takes: HEAVY's `swings` of the kind's swings."""
    return P.HEAVY["swings"] * P.WEAPONS[kind]["cycle"]


def level_at(depth: float) -> float:
    """Target level while playing `depth`: arrival level, one per cleared floor."""
    return min(P.LEVEL_CAP, max(1.0, depth))


def found_bonus(depth: float) -> float:
    return lerp(P.GEAR["found_bonus"], depth)


def reference_weapon_hit(depth: float) -> float:
    """Mean hit of a Normal reference sword on curve at `depth`."""
    base, growth = P.GEAR["weapon_hit"]
    return base * growth ** (depth - 1)


def _profile(cls: dict, key: str) -> float:
    return cls.get("profile", {}).get(key, P.ATTRIBUTES[key])


def attributes(cls: dict, level: float, depth: float = 0) -> dict:
    """`cls`'s attributes at `level`, with the attribute potions found before fighting on `depth` (none for 0)."""
    found = potion_attribute_points(depth) if depth else 0.0
    return {k: v + cls["growth"][k] * (level - 1) + found for k, v in cls["attrs"].items()}


@functools.cache
def potion_attribute_points(depth: float) -> float:
    """
    Points of each attribute the expected hero drank from the attribute potions found before fighting on `depth`: every
    earlier floor's and half of this floor's, each potion's attribute equally likely.
    """
    a = P.SUPPLY["attribute_potions"]
    sizes = a["sizes"].values()
    points = sum(s["points"] * s["weight"] for s in sizes) / sum(s["weight"] for s in sizes)
    whole = int(depth)
    found = sum(lerp(a["per_floor"], floor) for floor in range(1, whole)) + (depth - whole + 0.5) * lerp(a["per_floor"], depth)
    return found * points / 4


# --- Gear requirements ------------------------------------------------------------------------------

def potions_before(depth: float) -> float:
    """Points of each attribute the expected hero drank from the attribute potions of the floors before `depth`."""
    a = P.SUPPLY["attribute_potions"]
    sizes = a["sizes"].values()
    points = sum(s["points"] * s["weight"] for s in sizes) / sum(s["weight"] for s in sizes)
    whole = int(depth)
    found = sum(lerp(a["per_floor"], floor) for floor in range(1, whole)) + (depth - whole) * lerp(a["per_floor"], depth)
    return found * points / 4


def tier_at(depth: float) -> int:
    """The newest gear tier dropping at `depth`."""
    return max(t for t, (first, _) in enumerate(W.tier_bands(), 1) if first <= depth) if depth >= 1 else 1


@functools.cache
def expected_attribute(name: str, attr: str, depth: float, ring: bool = True) -> float:
    """
    Class `name`'s `attr` on arriving at `depth`: its levels (one a floor, past the level cap too, so a requirement keeps
    climbing past the last floor), the attribute potions drunk so far and, for the class's own attribute
    (REQUIREMENTS `own`) and with `ring`, `jewelry` of a ring of the tier before.
    """
    cls, r = P.CLASSES[name], P.REQUIREMENTS
    value = cls["attrs"][attr] + cls["growth"][attr] * (max(1.0, depth) - 1) + potions_before(depth)
    tier = tier_at(depth)
    if ring and r["own"].get(name) == attr and tier > 1:
        value += r["jewelry"] * jewelry_values("attribute", "ring", tier - 1)[0]
    return value


@functools.cache
def requirements(family: str, tier: int, power: float = 1.0) -> dict[str, int]:
    """
    What an item of `family` and `tier` asks per attribute: what the family's classes for that tier have on arriving at
    the depth where the item's `power` is on the curve, blended from the tier 1 class to the tier 5 one a quarter of the
    way per tier, rounded down. The curve grows by `weapon_hit`'s growth a floor, so 5% stronger asks about a floor later.
    """
    first = W.tier_bands()[tier - 1][0]
    depth = max(1.0, first + math.log(power) / math.log(P.GEAR["weapon_hit"][1]))
    share = (tier - 1) / 4
    out = {}
    for attr, (low, high) in P.REQUIREMENTS["families"].get(family, {}).items():
        value = (1 - share) * expected_attribute(low, attr, depth) + share * expected_attribute(high, attr, depth)
        out[attr] = max(0, math.floor(value + 1e-9))
    return out


def meets(name: str, needs: dict[str, int], depth: float, ring: bool = True) -> bool:
    """Whether class `name`'s expected hero on `depth` has what `needs` asks, its attributes rounded down as the game counts them."""
    return all(math.floor(expected_attribute(name, attr, depth, ring) + 1e-9) >= value for attr, value in needs.items())


def weapon_family(kind: str, base: str) -> str:
    """The requirement family of a weapon base: its kind, or the family its grade names (GRADES `family`)."""
    return P.GRADES.get(base, {}).get("family", kind)


def armor_grade(base: str, weight: str, tier: int) -> tuple[str, float]:
    """
    (requirement family, power) of an armor base at `tier`: its weight at the curve, or its grade's (GRADES); a magic
    robe below REQUIREMENTS `robe_tier` is a plain light piece.
    """
    g = P.GRADES.get(base, {})
    family = g.get("family", weight)
    if family == "robe" and tier < P.REQUIREMENTS["robe_tier"]:
        return weight, 1.0
    return family, g.get("power", 1.0)


def hero_hp(cls: dict, level: float, depth: float = 0) -> float:
    a = attributes(cls, level, depth)
    base = P.ATTRIBUTES["hp_base"] + P.ATTRIBUTES["hp_per_level"] * (level - 1)
    return base * (1 + _profile(cls, "hp_per_vit") * (a["VIT"] - 10))


def standard_hit(depth: float) -> float:
    """Mean hit of the standard monster: the reference hero dies in `hits_to_die` of them after armor."""
    ref = P.CLASSES["reference"]
    hp = hero_hp(ref, level_at(depth), depth)
    armor = slot_armor("body", ref["armor"], depth) + slot_armor("helmet", ref["armor"], depth)
    return hp / lerp(P.STANDARD["hits_to_die"], depth) + armor / 2  # the hero's armor blocks half its value per hit


def slot_armor(slot: str, weight: str, depth: float, found: bool = True) -> float:
    """Armor of one piece on curve at `depth`; `found` adds the expected quality and affix bonus."""
    mult = P.GEAR["weight"][weight]["armor"] if slot != "shield" else 1.0
    value = P.GEAR["slot_armor"][slot] * mult * reference_weapon_hit(depth)
    return value * (1 + found_bonus(depth)) if found else value


def weapon_hit(kind: str, power: float, cls: dict, depth: float) -> float:
    """Mean hit of a `kind` weapon of sword-equivalent `power` in the hands of `cls` at its level for `depth`."""
    w = P.WEAPONS[kind]
    a = attributes(cls, level_at(depth), depth)
    base = power * w["hit"]
    if "darts" in w:  # magic foci scale with Intelligence
        return base * (1 + _profile(cls, "spell_per_int") * (a["INT"] - 10))
    return base * (1 + _profile(cls, "damage_per_str") * (a["STR"] - 10))


@dataclass
class WeaponPower:
    """Expected physical power and the extra share of it dealt in each element across possible best weapons."""
    physical: float
    elements: dict[str, float]


def _best(kinds: frozenset, depth: int, name: str, worn: float) -> WeaponPower:
    """
    Rank drops by total hit on a neutral target. For each distinct power the chance of wielding it is the chance
    of no stronger drop times the chance of at least one such drop (Poisson). Split ties by their supply, keeping
    the winning roll's physical and elemental damage separate for armor, weaknesses and immunities.
    """
    keep = (1 - P.REQUIREMENTS["penalty"]) ** 2
    found = {}
    for floor in range(1, depth + 1):
        share = 1.0 if floor < depth else 0.5
        for kind, mean, count, tier, base, element, fraction in P.WEAPON_SUPPLY.get(floor, []):
            if kind not in kinds or count <= 0:
                continue
            power = mean / P.WEAPONS[kind]["hit"]
            needs = requirements(weapon_family(kind, base), tier, P.GRADES.get(base, {}).get("power", 1.0))
            if not meets(name, needs, depth):
                power *= keep
            total = power * (1 + fraction)
            if total > worn:
                found.setdefault(total, []).append((power, element, fraction, count * share))

    remaining, physical, extra = 1.0, 0.0, {}
    for total in sorted(found, reverse=True):
        rolls = found[total]
        count = sum(row[3] for row in rolls)
        chance = remaining * (1 - math.exp(-count))
        remaining -= chance
        for power, element, fraction, weight in rolls:
            contribution = power * chance * weight / count
            physical += contribution
            if fraction:
                extra[element] = extra.get(element, 0.0) + contribution * fraction
    physical += remaining * worn
    return WeaponPower(physical, {element: amount / physical for element, amount in extra.items()})


@functools.cache
def crystal_bonus(depth: int, element: str) -> float:
    """
    Expected SpellPowerScale (1.0 / 1.15 / 1.30) of the best `SpellCrystal` of `element` found by `depth`,
    over cumulative CRYSTAL_SUPPLY drops via Poisson survival (`Rare -> Magic -> Normal`).
    """
    if not P.CRYSTAL_SUPPLY or element in ("None", "", None):
        return 1.0
    scales = dict(sorted(P.CRYSTALS["power_scale"].items(), key=lambda kv: kv[1], reverse=True))
    counts = {q: 0.0 for q in scales}
    d = max(1, round(depth))
    for floor in range(1, d + 1):
        share = 1.0 if floor < d else 0.5
        for el, quality, count in P.CRYSTAL_SUPPLY.get(floor, []):
            if el == element and quality in counts and count > 0:
                counts[quality] += count * share
    remaining, expected = 1.0, 0.0
    for quality, scale in scales.items():
        if quality == "Normal":
            break
        chance = remaining * (1 - math.exp(-counts[quality]))
        expected += scale * chance
        remaining -= chance
    return expected + remaining * 1.00


@functools.cache
def expected_weapon(name: str, depth: int, opener: bool = False, kind: str = None) -> tuple[str, WeaponPower]:
    """
    The weapon kind the expected hero of class `name` wields on `depth` (its opener with `opener`) and that weapon's
    expected sword-equivalent power: the better of the worn starter and the best weapon of the class's `uses` found
    so far, after the penalty for one it cannot handle. A class that starts with a kind of other hands than its main one
    (the barbarian's one-handed axe) wields whichever hands' weapons do more in its fight (`fight_value`). A `kind` in
    place of the class's own weapon (the Mage's staff) is found among the class's `uses` of its hands only.
    """
    cls = P.CLASSES[name]
    worn = P.GEAR["starter"] * reference_weapon_hit(tier_depth(1))
    if kind:
        usable = frozenset(k for k in cls["uses"] if P.WEAPONS[k]["hands"] == P.WEAPONS[kind]["hands"])
        return kind, _best(usable, depth, name, worn)
    main = cls["opener"] if opener else cls["weapon"]
    start = main if opener else cls.get("starter", main)
    usable = [main] if opener else cls["uses"]
    hands = frozenset(k for k in usable if P.WEAPONS[k]["hands"] == P.WEAPONS[main]["hands"])
    if P.WEAPONS[start]["hands"] == P.WEAPONS[main]["hands"]:
        return main, _best(frozenset(usable), depth, name, worn)
    main_power = _best(hands, depth, name, worn)
    other_power = _best(frozenset(usable) - hands, depth, name, worn)
    if fight_value(main, main_power, depth) >= fight_value(start, other_power, depth):
        return main, main_power
    return start, other_power


def fight_value(kind: str, power: WeaponPower, depth: int) -> float:
    """
    What a `kind` weapon of sword-equivalent `power` does in a melee fight on `depth`: its damage a second through the
    standard monster's armor, and on each other monster of an engaged crowd its `cleave` share. Kinds of the same hands
    share damage a second at a power, but not across hands: power alone would pick a one-hander a tenth stronger over
    a two-hander that deals more.
    """
    w = P.WEAPONS[kind]
    armor = P.ARCHETYPES["standard"]["armor"] * reference_weapon_hit(depth)
    per_target = (net_hit(*spread_range(power.physical * w["hit"], w["spread"]), armor)
                  + power.physical * sum(power.elements.values()) * w["hit"]) / w["cycle"]
    return per_target * (1 + w.get("cleave", 0.0) * (P.ENGAGEMENT["melee_cap"] - 1))


def weapon_poise(kind: str, scale: float = 1.0) -> float:
    """Poise one hit of a weapon `kind` removes (one dart of a volley), times `scale`, to half a point."""
    w = P.WEAPONS[kind]
    share = w["hit"] * w.get("dart_scale", 1.0) * (P.POISE["blunt"] if kind.startswith("blunt") else 1.0)
    return round(P.POISE["hit"] * share * scale * 2) / 2


def monster_poise(archetype: str) -> float:
    """A monster's poise meter: its archetype's reference hits; zero means no poise."""
    return P.POISE["hits"][archetype] * P.POISE["hit"]


@functools.cache
def tier_depth(tier: int) -> int:
    """The depth a tier is on curve: its introduction (its realm's first floor) plus the lag before the expected hero wears it."""
    return W.tier_bands()[tier - 1][0] + P.GEAR["tier_lag"]


def reference_hp(depth: float) -> float:
    """Max health of the reference hero arriving at `depth` at the target level."""
    return hero_hp(P.CLASSES["reference"], level_at(depth), depth)


@functools.cache
def potion_points(size: str) -> int:
    """Health a healing potion of `size` restores: its share of the expected hero's health where the size arrives."""
    s = P.SUPPLY["potion_sizes"][size]
    return round(s["heal"] * reference_hp(s["intro"]) / 5) * 5


@functools.cache
def potion_sizes_at(depth: float) -> dict[str, float]:
    """The odds of each healing potion size among the potions found at `depth`."""
    sizes = {name: s["weight"] for name, s in P.SUPPLY["potion_sizes"].items()
             if s["intro"] <= depth and (not s["last"] or depth <= s["last"])}
    total = sum(sizes.values())
    return {name: w / total for name, w in sizes.items()}


def bolt_side_hits(kind: dict, radius: float) -> bool:
    """Whether a special bolt's side bolts (a triple's fan) also strike a lone monster of body `radius` it is aimed at."""
    fan = kind.get("fan", 0.0)
    return fan > 0 and P.ENGAGEMENT["ranged"] * math.sin(math.radians(fan)) <= radius + P.MAGIC["projectile"]


def bolt_hits(kind: dict, n: int, archetype: str = "standard") -> float:
    """
    Crossbow hits one special bolt of `kind` deals `n` monsters of `archetype` standing together, landing all: its own
    hit, and on the rest a triple's side bolts, a blast's splash or a piercing bolt's passes (BOLTS).
    """
    radius, others = P.ARCHETYPES[archetype]["radius"], n - 1
    if not others:
        return kind["scale"] * (3 if bolt_side_hits(kind, radius) else 1)
    rest = (min(kind.get("pack", 0.0), others) + kind.get("splash", 0.0) * SP.near(kind.get("radius", 0.0) + radius) * others
            + min(kind.get("pierce", 0), P.BOLTS["line"] * others))
    return kind["scale"] * (1 + rest)


def average_bolt(n: int, archetype: str = "standard") -> float:
    """`bolt_hits` of the average special bolt found, by the kinds' weights."""
    kinds = P.BOLTS["kinds"].values()
    return sum(k["weight"] * bolt_hits(k, n, archetype) for k in kinds) / sum(k["weight"] for k in kinds)


def bolts_found(depth: float) -> float:
    """Expected special crossbow bolts found on a floor at `depth` (BOLTS)."""
    return lerp(P.BOLTS["found"], depth)


def healing_potions(depth: float) -> float:
    """Expected healing potions found on a floor at `depth`; more deeper down, where each heals a smaller share."""
    return lerp(P.SUPPLY["healing_potions"], depth)


def food_found(depth: float) -> float:
    """Expected food found on a floor at `depth`; more deeper down, where floors hold more monsters."""
    return lerp(P.SUPPLY["food"], depth)


def potion_heal(depth: float) -> float:
    """Expected health one healing potion found at `depth` restores."""
    return sum(odds * potion_points(size) for size, odds in potion_sizes_at(depth).items())


def healing_share(depth: int) -> float:
    """Expected healing from the potions found on a floor at `depth`, as a share of the expected hero's health."""
    return healing_potions(depth) * potion_heal(depth) / reference_hp(depth)


def food_points(portion: str) -> int:
    """Health one food of `portion` restores: its share of a level 1 hero's health."""
    return max(1, round(P.SUPPLY["food_portions"][portion] * reference_hp(1)))


@functools.cache
def food_heal() -> float:
    """Expected health one food restores, with every portion equally likely."""
    portions = P.SUPPLY["food_portions"]
    return sum(food_points(portion) for portion in portions) / len(portions)


def poison_tick(points: float) -> int:
    """Whole points each poison tick takes, so the whole poison takes about `points`."""
    return max(1, round(points / P.STATUS["poison_ticks"]))


def poison_per_tick(size: str) -> int:
    """Points each tick of a poison potion of `size` takes: in all, a share of what the healing potion of its size gives."""
    return poison_tick(P.STATUS["poison"] * potion_points(size))


def food_poison_per_tick(portion: str) -> int:
    """Points each tick of spoiled food of `portion` takes: in all, a multiple of what it heals."""
    return poison_tick(P.STATUS["food_poison"] * food_points(portion))


def _ring_values(stat: str, tier: int) -> list[float]:
    """
    What a ring of `tier` gives of `stat` (`armor`, `health`, `damage` as low and high, `frailty` or `attribute`),
    before rounding: its share of that stat on curve at the tier's depth.
    """
    j = P.JEWELRY
    if stat == "attribute":
        first, per_tier = j["attribute"]
        return [first + per_tier * (tier - 1)]
    d = tier_depth(tier)
    if stat == "armor":
        return [j["armor"] * reference_weapon_hit(d)]
    if stat in ("health", "frailty"):
        return [j[stat] * reference_hp(d)]
    if stat == "damage":
        return [j["damage"] * end for end in spread_range(reference_weapon_hit(d), weapon_spread("sword_1h"))]
    raise ValueError(f"unknown jewelry stat {stat}")


def jewelry_values(stat: str, slot: str, tier: int) -> list[float]:
    """
    The modifier values of a jewelry piece of `tier` raising `stat`: a ring's, more for an amulet. Each tier gives at
    least a point more than the tier below, where small values would otherwise round to the same.
    """
    values = [value * P.JEWELRY["slots"][slot] for value in _ring_values(stat, tier)]
    if stat == "attribute":
        values = [round(value) for value in values]
    elif stat in ("health", "frailty"):
        values = [round(value) or (1 if stat == "health" else -1) for value in values]
    else:
        values = [max(1, round(value)) for value in values]
    if tier > 1:
        below = jewelry_values(stat, slot, tier - 1)
        values = [max(v, b) if b >= 0 else min(v, b) for v, b in zip(values, below)]
        if sum(map(abs, values)) <= sum(map(abs, below)):
            values[-1] += 1 if values[-1] >= 0 else -1
    return values


def hero(name: str, depth: float) -> Hero:
    """
    The expected hero of class `name` at `depth`. After a slash, `name` names its off hand in place of the class's own
    (`offhand`): `knight/frost_nova` holds a wand of Flash Freeze, `knight/shield` a shield and `knight/` nothing. After an
    at sign, its weapon kind in place of the class's own: `mage@staff` holds a staff in both hands. Every hero has a mana
    pool; a focus in the main hand casts the class spell, a wand in the off hand its own.
    """
    build = name
    name, slash, offhand = name.partition("/")
    name, _, kind = name.partition("@")
    cls = P.CLASSES[name]
    offhand = offhand if slash else cls.get("offhand")
    if kind and offhand and P.WEAPONS[kind]["hands"] == 2:
        raise ValueError(f"{build}: a two-handed {kind} leaves no hand for an off hand")
    level = level_at(depth)
    a = attributes(cls, level, depth)
    armor = slot_armor("body", cls["armor"], depth) + slot_armor("helmet", cls["armor"], depth)
    if offhand == "shield":
        armor += slot_armor("shield", "medium", depth)
    weight_avoid = P.GEAR["weight"][cls["armor"]]["avoid"]
    bonus = {k: weight_avoid for k in ("melee", "ranged", "homing", "area")}
    weapon, best = expected_weapon(name, round(depth), kind=kind or None)
    power = best.physical
    # The newest tier's armor, helmet and shield: each the hero cannot handle slows it by the penalty (EquipmentRequirements.cs).
    tier, penalty = tier_at(depth), P.REQUIREMENTS["penalty"]
    pieces = [cls["armor"], cls["armor"]] + (["shield"] if offhand == "shield" else [])
    unmet = sum(not meets(name, requirements(piece, tier), depth) for piece in pieces)
    h = Hero(name=build, depth=depth, level=level, hp=hero_hp(cls, level, depth),
             armor=armor, weapon=weapon, hit=weapon_hit(weapon, power, cls, depth), elements=best.elements,
             crit=_profile(cls, "crit_per_dex") * a["DEX"], cycle=P.WEAPONS[weapon]["cycle"], avoid_bonus=bonus,
             speed=P.ENGAGEMENT["hero_speed"] * (P.GEAR["weight"][cls["armor"]]["speed"] - penalty * unmet),
             offhand=offhand or None)
    h.mana = P.ATTRIBUTES["mana_base"] + _profile(cls, "mana_per_int") * a["INT"]
    h.mana_regen = h.mana * P.ATTRIBUTES["mana_regen"]
    focus = "darts" in P.WEAPONS[weapon]
    h.mana_on_hit = P.MAGIC["mana_on_hit"] if focus else 0.0
    spell = offhand if offhand and offhand != "shield" else cls.get("spell") if focus else None
    if spell:
        h.spell = SP.catalog()[spell]
        h.spell_level = focus_level(depth)
        h.crystal_scale = crystal_bonus(round(depth), h.spell.element)
        # An off-hand wand casts off its own hit, found alongside the main weapon at the same power.
        base_hit = h.hit if spell != offhand else weapon_hit("wand", power, cls, depth)
        h.spell_hit = base_hit * h.crystal_scale
        if spell == offhand and not meets(name, requirements("wand", tier), depth):
            h.mana_scale = 1 + penalty
    if "opener" in cls:
        h.opener = cls["opener"]
        _, opener = expected_weapon(name, round(depth), opener=True)
        h.opener_hit = weapon_hit(cls["opener"], opener.physical, cls, depth)
        h.opener_elements = opener.elements
        h.opener_cycle = P.WEAPONS[cls["opener"]]["cycle"]
    return h


# --- Monsters -----------------------------------------------------------------------------------

@dataclass
class Monster:
    archetype: str
    depth: float
    hp: float
    armor: float
    hit: float                 # mean hit per attack (all darts together)
    cycle: float
    kind: str
    speed: float
    guard: float = 0.0
    darts: int = 1
    status: tuple = (0.0, 0.0)
    support: dict | None = None
    phases: list = field(default_factory=list)
    area: float = 0.0
    boss: bool = False
    windup: float = 0.5        # seconds from an attack's start to its contact
    elemental: bool = False    # its blows carry an element (a ghost's touch), so they pass armor as missiles do
    resistances: dict = field(default_factory=dict)  # a gatekeeper's per element (its definition's); others none

    def share(self, element: str | None) -> float:
        """The share of a hit of `element` that lands (ResistanceRules.Share): all of a physical one (None)."""
        return 1 - self.resistances.get(element, 0.0)

    def bonus(self, elements: dict[str, float]) -> float:
        """Fraction added to the original hit after each weapon element meets its own resistance."""
        return sum(fraction * self.share(element) for element, fraction in elements.items())

    def struck(self, hit: float, spread: float, elements: dict[str, float]) -> float:
        """A weapon hit of mean `hit` landing: its physical part through armor, each element's extra share through its resistance."""
        return net_hit(*spread_range(hit, spread), self.armor) + hit * self.bonus(elements)


@functools.cache
def heaviest_hit(depth: float) -> float:
    """The largest average blow among the playable classes' weapons and openers at `depth` (a volley counts whole)."""
    def blow(h: Hero) -> float:
        w = P.WEAPONS[h.weapon]
        return max(h.hit * (w.get("darts", 1) * w.get("dart_scale", 1.0) + sum(h.elements.values())),
                   h.opener_hit * (1 + sum(h.opener_elements.values())))
    return max(blow(hero(name, depth)) for name in P.CLASSES if name != "reference")


def monster(archetype: str, depth: float) -> Monster:
    """
    Target stats of an archetype authored for `depth`. Health is sized in the expected reference hero's hits (its
    found weapon, `expected_weapon`), at least `min_hits` of the heaviest class blow for every archetype but the
    gatekeeper: the archetype's own, else the shared `STANDARD` one.
    """
    a = P.ARCHETYPES[archetype]
    ref_hit = hero("reference", depth).hit
    armor = a["armor"] * ref_hit
    per_swing = net_hit(*spread_range(ref_hit, weapon_spread("sword_1h")), armor)
    hp = a["hp"] * lerp(P.STANDARD["hits_to_kill"], depth) * per_swing
    if archetype != "boss":
        hp = max(hp, a.get("min_hits", P.STANDARD["min_hits"]) * heaviest_hit(depth))
    return Monster(archetype=archetype, depth=depth,
                   hp=hp,
                   armor=armor, hit=a["damage"] * standard_hit(depth), cycle=a["cycle"], kind=a["kind"],
                   speed=a["speed"], guard=a.get("guard", 0.0), darts=a.get("darts", 1),
                   status=a.get("status", (0.0, 0.0)), support=a.get("support"),
                   phases=a.get("phases", []), area=a.get("area", 0.0), boss=archetype == "boss", windup=a["windup"],
                   resistances=gatekeeper_resistances(realm_number(depth)) if archetype == "boss" else {})


@functools.cache
def gatekeeper_resistances(realm: int) -> dict[str, float]:
    """The resistances of the gatekeeper ending `realm`, the one its encounter catalog spawns (`world.gatekeeper_scene`)."""
    scene = W.gatekeeper_scene(realm)
    found = R.definition_of(scene) if scene else None
    return SP.resistances(*found) if found else {}


# --- Expected duel cost -----------------------------------------------------------------------------

def avoid(hero_: Hero, kind: str, skill: dict, speed: float = 0.0, windup: float | None = None) -> float:
    """
    Share of attempts avoided. Skill avoids an attack of `windup` seconds by the share of its reactions in time
    (`reaction`), and a melee monster of `speed` only by its `footwork` share; class and armor bonuses remove that share
    of the hits skill lets through, so a bonus is worth the same proportion at every skill level; a ranged hero kites a
    melee monster on top, the more the slower it is than the hero.
    """
    share = min(1.0, skill["avoid"][kind] * reaction(skill, kind, windup)
                * (footwork(hero_, speed) if kind == "melee" else 1.0))
    landed = (1 - share) * (1 - hero_.avoid_bonus.get(kind, 0.0))
    if kind == "melee" and hero_.ranged:
        landed *= 1 - skill["kite"] * max(0.0, 1 - speed / hero_.speed)
    return min(0.95, max(0.0, 1 - landed))


def reaction(skill: dict, kind: str, windup: float | None) -> float:
    """
    How much of the skill's measured avoidance holds against an attack of `windup` seconds: the share of its reactions
    that come in time (REACTION), against that share at the wind-up the avoidance was measured at. 1 for area attacks
    and without a wind-up.
    """
    measured = P.REACTION["measured_at"].get(kind)
    if windup is None or measured is None:
        return 1.0

    def in_time(seconds: float) -> float:
        return 0.5 * (1 + math.erf((seconds - skill["react"]) / (P.REACTION["spread"] * math.sqrt(2))))

    return in_time(windup) / in_time(measured)


def footwork(hero_: Hero, speed: float) -> float:
    """
    How much of the skill's melee avoidance works against a monster of `speed`: all of it against monsters at most
    ENGAGEMENT `footwork` of the hero's speed, fading to none against one as fast as the hero, which the hero cannot
    step away from.
    """
    full = P.ENGAGEMENT["footwork"]
    return min(1.0, max(0.0, (1 - speed / hero_.speed) / (1 - full)))


def landing_efficiency(h: Hero, skill: dict) -> float:
    """Share of the hero's attacks that land: skill's efficiency, homing projectiles recovering part of the misses."""
    eff = skill["efficiency"]
    return eff + (1 - eff) * P.HOMING_ASSIST if P.WEAPONS[h.weapon].get("homing") else eff


def hero_dps(h: Hero, m: Monster, skill: dict) -> float:
    """Sustained damage per second against `m`, including crits, efficiency and the monster's guard."""
    w = P.WEAPONS[h.weapon]
    spread = weapon_spread(h.weapon)
    eff = landing_efficiency(h, skill)
    if "darts" in w:
        dart = h.hit * w["dart_scale"]
        per_attack = w["darts"] * net_hit(*spread_range(dart, spread), m.armor * P.MAGIC_ARMOR_SHARE)
    else:
        per_attack = m.struck(h.hit, spread, h.elements)
    crits = 1 + h.crit * (P.CRIT_MULTIPLIER - 1)
    dps = per_attack * crits / h.cycle * eff * (1 - m.guard)
    if h.heavy:
        # One heavy, which breaks the guard, then swings until it is ready again.
        hv = P.HEAVY
        heavy = m.struck(h.hit * hv["scale"], spread, h.elements) * crits * eff
        dps = (heavy + dps * hv["cooldown"]) / (h.heavy + hv["cooldown"])
    if h.spell:
        level = h.spell_level
        dps = rotation_dps(h, dps, h.spell.scale(level) * h.spell.contacts(level, 1) * h.spell_hit * crits * eff * (1 - m.guard),
                           w.get("darts", 1) * eff * (1 - m.guard))
    return dps


def rotation_dps(h: Hero, weapon_dps: float, cast_damage: float, darts_landed: float) -> float:
    """
    Damage per second of a focus's rotation: missiles while the pool is short, a cast whenever it holds one. A cast
    outdamages a volley, so the hero spends every point it gains: the casting share of the time `x` keeps the casts'
    mana equal to regeneration plus the landed darts' `mana_on_hit`. `weapon_dps` is the missiles' damage per second
    when they fire all the time, `cast_damage` one cast's and `darts_landed` the darts one volley lands.
    """
    cost, cast = h.spell_mana, P.MAGIC["cast"]
    gained = darts_landed * h.mana_on_hit / h.cycle          # mana a second while firing missiles
    x = min(1.0, max(0.0, (h.mana_regen + gained) / (cost / cast + gained)))
    return (1 - x) * weapon_dps + x / cast * cast_damage


def uptime(m: Monster) -> float:
    """Share of its attack cycles a monster actually starts while fighting (ENGAGEMENT `uptime`)."""
    return P.ENGAGEMENT["uptime"] if m.kind == "melee" and not m.boss else 1.0


def monster_dps(m: Monster, h: Hero, skill: dict) -> float:
    """
    Damage per second the hero takes, counting only the attacks that start (`uptime`). Elemental damage (a caster's
    missiles, an elemental blow, a gatekeeper's area attacks) meets only `MAGIC_ARMOR_SHARE` of the hero's armor, like
    the hero's own magic. The hero's resistances are not modeled: gear is worn for its armor, so they stay small.
    """
    spread = P.STANDARD["spread"]
    per_dart = m.hit / m.darts
    magic_armor = h.armor * P.MAGIC_ARMOR_SHARE
    landed = m.darts * net_hit(*spread_range(per_dart, spread), magic_armor if m.kind == "homing" or m.elemental else h.armor)
    chance, extra = m.status
    landed += chance * extra * per_dart * m.darts
    direct = landed * (1 - m.area) * (1 - avoid(h, m.kind, skill, m.speed, m.windup))
    area = net_hit(*spread_range(m.hit, spread), magic_armor) * m.area * (1 - avoid(h, "area", skill))
    return (direct + area) * uptime(m) / m.cycle


def _blow_odds(h: Hero, m: Monster, skill: dict):
    """
    How the hero's landed blows against `m` add up: the chance a swing lands, and the chance the monster is still
    alive after `k` landed blows. One blow follows its roll (weapon range, crit); several add up as a normal sum.
    """
    lands = landing_efficiency(h, skill) * (1 - m.guard)
    mean = hero_dps(h, m, skill) * h.cycle / lands          # a landed blow, with crits and the class spell
    crit, mult, spread = h.crit, P.CRIT_MULTIPLIER, weapon_spread(h.weapon)
    base = mean / (1 + crit * (mult - 1))
    sd = base * math.sqrt((1 + spread ** 2 / 3) * (1 - crit + crit * mult ** 2) - (1 + crit * (mult - 1)) ** 2)

    def roll_below(x: float, scale: float) -> float:
        return min(1.0, max(0.0, (x / scale - (1 - spread)) / (2 * spread)))

    def alive_after(blows: int, hp: float) -> float:
        if hp <= 0:
            return 0.0
        if blows == 0:
            return 1.0
        if blows == 1:
            return (1 - crit) * roll_below(hp, base) + crit * roll_below(hp, base * mult)
        z = (hp - blows * mean) / (sd * math.sqrt(blows))
        return 0.5 * (1 + math.erf(z / math.sqrt(2)))

    return lands, alive_after


def duel_cost(m: Monster, h: Hero, skill: dict) -> float:
    """
    Share of the hero's max health lost killing `m` alone. Blows land one at a time: the hero's first `strike` seconds
    after the two meet, then one per swing that lands; the monster's first its `windup` after, then one per attack
    cycle. The hero takes only the attacks that land before the monster dies, so a monster felled by the first blow
    costs nothing. A ranged hero gets the shots while a melee monster closes in; a melee hero walks up to a shooter.
    """
    e = P.ENGAGEMENT
    lands, alive_after = _blow_odds(h, m, skill)
    hp, first = m.hp, e["strike"]
    if h.ranged and m.kind == "melee":
        first -= e["gap"] / m.speed
    elif not h.ranged and m.kind != "melee":
        first += e["gap"] / e["close_speed"]
    elif h.opener_hit and m.kind == "melee":
        shots = e["gap"] / m.speed / h.opener_cycle * skill["efficiency"]
        hp -= shots * m.struck(h.opener_hit, weapon_spread(h.opener), h.opener_elements)

    def alive_at(t: float) -> float:
        if t < first:
            return 1.0 if hp > 0 else 0.0
        blows = lands * (1 + (t - first) / h.cycle)
        k = int(blows)
        lo = alive_after(k, hp)
        return lo + (blows - k) * (alive_after(k + 1, hp) - lo)

    attacks = 0.0
    for k in range(1000):
        alive = alive_at(m.windup + k * m.cycle)
        attacks += alive
        if alive < 1e-5:
            break
    return attacks * monster_dps(m, h, skill) * m.cycle / h.hp


@functools.cache
def standard_cost(depth: float, hero_name: str = "reference", skill_name: str = P.REFERENCE_SKILL) -> float:
    return duel_cost(monster("standard", depth), hero(hero_name, depth), P.SKILL[skill_name])


def support_cost(m: Monster, h: Hero, skill: dict) -> float:
    """
    Health share a healer adds by keeping one standard ally alive longer: what it heals while it lives,
    burned through again at the hero's damage, while that ally keeps attacking.
    """
    if not m.support:
        return 0.0
    ally = monster("standard", h.depth)
    alive = m.hp / hero_dps(h, m, skill)
    healed = m.support["heal"] * ally.hp * max(1.0, alive / m.support["cycle"])
    return monster_dps(ally, h, skill) * healed / hero_dps(h, ally, skill) / h.hp


def cost_units(m: Monster, depth: float) -> float:
    """Budget cost of `m` at `depth`, in standard monsters (reference hero and skill)."""
    skill = P.SKILL[P.REFERENCE_SKILL]
    h = hero("reference", depth)
    return (duel_cost(m, h, skill) + support_cost(m, h, skill)) / standard_cost(depth)


def threat_level(m: Monster) -> float:
    """
    The depth at which `m` costs the reference hero as much as a standard monster does. Outside the run's
    depths the hero stops growing, so levels beyond them extrapolate with the run's average cost growth.
    """
    first, last = cost_units(m, 1), cost_units(m, P.DEPTHS)
    growth = math.log(cost_growth())
    if first <= 1:
        return 1 + math.log(first) / growth
    if last >= 1:
        return P.DEPTHS + math.log(last) / growth
    lo, hi = 1.0, float(P.DEPTHS)
    while hi - lo > 1e-4:  # threat levels are authored to 0.01
        mid = (lo + hi) / 2
        if cost_units(m, mid) > 1:
            lo = mid
        else:
            hi = mid
    return (lo + hi) / 2


@functools.cache
def cost_growth() -> float:
    """Per-depth factor by which a fixed monster gets cheaper as the expected hero grows."""
    skill = P.SKILL[P.REFERENCE_SKILL]
    m = monster("standard", 1)
    first, last = hero("reference", 1), hero("reference", P.DEPTHS)
    return (duel_cost(m, first, skill) / duel_cost(m, last, skill)) ** (1 / (P.DEPTHS - 1))


def xp_reward(m: Monster) -> float:
    xp = P.XP["standard_xp"] * P.XP["growth"] ** (threat_level(m) - 1)
    return xp * (P.XP["boss_multiplier"] if m.boss else 1.0)


# --- Floors and the XP ladder ---------------------------------------------------------------------

def eligible_packs(depth: int):
    return [p for p in P.PACKS if p["first"] <= depth and (p["last"] == 0 or depth <= p["last"])]


def group_factor(size: int) -> float:
    """
    How much more a pack costs than its members fought alone. The hero kills members one by one while the rest keep
    attacking, so the k-th member to fall attacks through k kills: (N + 1) / 2 for N similar members. Simulated
    packs of swarmers, fodder and mixed melee follow it within 10%; packs with a healer or shooter come out lower.
    """
    return (size + 1) / 2


def authored_depth(depth: int) -> float:
    """
    The depth the ordinary monsters of a floor at `depth` are authored for. Monsters don't level: a realm authors its
    monsters once, for its middle floor, and they keep those stats on every floor of the realm. Its first floor
    therefore holds fewer, relatively stronger monsters, and its last more, weaker ones. A gatekeeper is authored for
    its own floor.
    """
    first, last = realm_depths(depth)
    return (first + last) / 2


def realm_depths(depth: int) -> tuple[int, int]:
    """The first and last depth of the realm holding `depth` (`params.REALMS`); below the last realm, the last realm's."""
    first = 1
    for floors in P.REALMS:
        if depth < first + floors:
            return first, first + floors - 1
        first += floors
    return first - P.REALMS[-1], first - 1


def curse_penalty(stat: str, tier: int) -> list[tuple[int, int]]:
    """
    The strongest and weakest roll of each modifier of a curse penalty on `stat` (`armor`, `health`, `attribute`, or
    `damage` as its low and high end) at `tier`, as positive points: up to `CURSES["penalty"]` (for damage
    `CURSES["damage_penalty"]`) times what a ring of that tier gives, down to `CURSES["floor"]` of it.
    """
    c = P.CURSES
    penalty = c["damage_penalty"] if stat == "damage" else c["penalty"]
    strongest = [max(1, round(penalty * ring)) for ring in _ring_values(stat, tier)]
    return [(s, max(1, round(c["floor"] * s))) for s in strongest]


@functools.cache
def archetype_units(archetype: str, depth: float) -> float:
    """Budget cost of one ordinary monster of `archetype` on a floor at `depth`, in standard monsters."""
    return cost_units(monster(archetype, authored_depth(depth)), depth)


def archetype_xp(archetype: str, depth: float) -> float:
    """XP of one ordinary monster of `archetype` on a floor at `depth`: the one authored for its realm."""
    return _authored_xp(archetype, authored_depth(depth))


@functools.cache
def _authored_xp(archetype: str, depth: float) -> float:
    return xp_reward(monster(archetype, depth))


def party(pack) -> list[str]:
    """The archetypes a model pack spawns: its members, then the escort its leader brings (`params.PACKS` `escort`)."""
    return [*pack["members"], *pack.get("escort", [])]


def gatekeeper_escort(depth: int) -> list[str]:
    """The archetypes that spawn around the gatekeeper of the realm holding `depth` (`params.GATEKEEPER_ESCORTS`)."""
    return P.GATEKEEPER_ESCORTS.get(realm_number(depth), [])


def realm_number(depth: int) -> int:
    """The realm holding `depth`, from 1 (`params.REALMS`); below the last realm, the last."""
    first = 1
    for number, floors in enumerate(P.REALMS, 1):
        if depth < first + floors:
            return number
        first += floors
    return len(P.REALMS)


def pack_units(pack, depth: float) -> float:
    """Budget cost of a pack at `depth`, its escort included, in standard monsters."""
    members = party(pack)
    return group_factor(len(members)) * sum(archetype_units(a, depth) for a in members)


def health_line(share: float) -> tuple[int, float]:
    """A trap's authored damage on depth 1 and per depth (`Trap.Damage`, `DamagePerDepth`): a line through `share` of the
    reference hero's health on depths 1 and 24."""
    first, last = (share * reference_hp(d) for d in (1, P.DEPTHS))
    return round(first), round((last - first) / (P.DEPTHS - 1), 2)


def line_damage(line: tuple[float, float], depth: float) -> float:
    """A hit on `depth` before armor from an authored damage line, as the game's `TrapDamage.At` computes it."""
    first, per_depth = line
    return max(1, round(first + per_depth * (round(depth) - 1)))


def trap_line() -> tuple[int, float]:
    """A spike plate's damage line (`SpikeBurst`): TRAPS `damage` of the reference hero's health."""
    return health_line(P.TRAPS["damage"])


def trap_damage(depth: float) -> float:
    """A spike plate's spring on `depth` before armor."""
    return line_damage(trap_line(), depth)


def launcher_line(scale: float = 1.0) -> tuple[int, float]:
    """A wall launcher's damage line (`WallLauncher`): LAUNCHERS `damage` of the reference hero's health, times `scale`
    (a fireball's `fire_scale`)."""
    return health_line(P.LAUNCHERS["damage"] * scale)


def launcher_damage(depth: float) -> float:
    """A dart's hit on `depth` before armor."""
    return line_damage(launcher_line(), depth)


def launcher_share(depth: float) -> float:
    """Share of a floor's trap slots that hold plate traps on `depth`."""
    l = P.LAUNCHERS
    return l["chance"] * l["lane_fit"] if depth >= l["first_depth"] else 0.0


def trap_cost(h: Hero) -> float:
    """Expected share of `h`'s max health a floor's traps take: spike plates, and plate traps whose shot lands."""
    t, share = P.TRAPS, launcher_share(h.depth)
    spring = ((1 - share) * mitigate(trap_damage(h.depth), h.armor)
              + share * P.LAUNCHERS["hits"] * mitigate(launcher_damage(h.depth), h.armor))
    return t["per_floor"] * t["triggers"] * spring / h.hp


def hazard_line(kind: str) -> tuple[int, float]:
    """A gauntlet hazard's damage line (`TrapHazard`) for `kind` (dart, fireball or blade): HAZARDS `damage` of the
    reference hero's health; a fireball deals LAUNCHERS `fire_scale` of a dart's."""
    damage = P.HAZARDS["damage"]
    return health_line(damage["dart"] * P.LAUNCHERS["fire_scale"] if kind == "fireball" else damage[kind])


def hazard_hit(kind: str, h: Hero) -> float:
    """A gauntlet hazard's mean hit on `h` after armor; armor never absorbs a fireball."""
    hit = line_damage(hazard_line(kind), h.depth)
    return hit if kind == "fireball" else mitigate(hit, h.armor)


def gauntlet_depths() -> list[int]:
    """Depths that can hold a gauntlet: the ordinary floors from HAZARDS `first_depth`."""
    return [d for d in range(P.HAZARDS["first_depth"], P.DEPTHS + 1) if not is_gatekeeper_floor(d)]


def gauntlet_cost(h: Hero) -> float:
    """
    Expected share of `h`'s max health the gauntlet of a floor at `h`'s depth takes: the chance the floor holds one (a
    run's `per_run` spread over the floors that can), times a crossing's hits, each a hit of a room's hazard.
    """
    g, floors = P.HAZARDS, gauntlet_depths()
    if h.depth not in floors:
        return 0.0
    hit = sum(n * hazard_hit(kind, h) for kind, n in g["rooms"].items()) / sum(g["rooms"].values())
    return g["per_run"] / len(floors) * g["hits"] * hit / h.hp


def is_gatekeeper_floor(depth: int) -> bool:
    """The last floor of each realm holds its gatekeeper."""
    return depth == realm_depths(depth)[1]


def floor_budget(depth: int) -> float:
    """Standard fights a floor spends on packs; a gatekeeper floor spends a share and keeps the rest for it."""
    budget = lerp(P.FLOOR["budget"], depth)
    return budget * P.FLOOR["boss_budget_share"] if is_gatekeeper_floor(depth) else budget


@functools.cache
def expected_floor_xp(depth: int) -> float:
    packs = eligible_packs(depth)
    xp_per_unit = sum(p["weight"] * sum(archetype_xp(a, depth) for a in party(p)) for p in packs)
    units = sum(p["weight"] * pack_units(p, depth) for p in packs)
    xp = floor_budget(depth) * xp_per_unit / units * P.FLOOR["clear_share"]
    if is_gatekeeper_floor(depth):
        xp += xp_reward(monster("boss", depth)) + sum(archetype_xp(a, depth) for a in gatekeeper_escort(depth))
    return xp


@functools.cache
def xp_ladder():
    """XP to advance from each level, `a * g^(L-1)`, fitted so cleared floors land the target levels."""
    cumulative, total = {}, 0.0
    for d in range(1, P.DEPTHS + 1):
        total += expected_floor_xp(d)
        cumulative[d] = total
    (d1, l1), (d2, l2) = sorted(P.XP["level_by_depth"].items())

    def cum(level, a, g):  # XP needed to reach `level` from level 1
        return a * (g ** (level - 1) - 1) / (g - 1)

    target_ratio = cumulative[d2] / cumulative[d1]
    lo, hi = 1.0001, 2.0
    for _ in range(80):
        g = (lo + hi) / 2
        if cum(l2, 1, g) / cum(l1, 1, g) < target_ratio:
            lo = g
        else:
            hi = g
    g = (lo + hi) / 2
    a = cumulative[d2] / cum(l2, 1, g)
    need = [round(a * g ** (lvl - 1)) for lvl in range(1, P.LEVEL_CAP)]
    return need, cumulative


def levels_by_depth(need, cumulative):
    """
    Level on arrival at each depth when every floor above was cleared as expected. The ladder rounds each level's XP to
    whole points, so a level counts as reached when the expected XP falls short of it by no more than that rounding.
    """
    out, total_need = {}, [0]
    for n in need:
        total_need.append(total_need[-1] + n)
    for d in range(1, P.DEPTHS + 2):
        xp = cumulative.get(d - 1, 0.0)
        out[d] = 1 + sum(1 for level, t in enumerate(total_need[1:], 1) if t <= xp + 0.5 * level)
    return out
