"""
The spells as the game authors them (`scenes/magic/spells/*.tres` and the definition each spell scene carries), and what
one cast is worth in the model's currency: focus hits, the hit of the wand or staff that casts it. A cast's worth is
each contact's damage scale times the contacts `n` monsters take (a direct hit on each struck monster, its splash
share on the others), plus its burns, the monster-seconds its crowd control keeps monsters from attacking (a freeze, a
chill, a push, a wall), the harder hits on what it holds (the punish window), the damage its ward soaks and the missile
damage its mark adds, at MAGIC's exchange rates. `derive` prices every spell from that one
budget (`mana`) on the expected pack, `audit` compares it with one monster (`lone`), and the simulator casts the Mage's
spell through `strikes`.
"""
from __future__ import annotations

import functools
import math
from dataclasses import dataclass, replace

import params as P
import resources as R

SPELLS_DIR = "scenes/magic/spells"
# TargetDeliveryKind and SpellTargetingKind (TargetedSpellDefinition.cs), LingeringAreaKind (LingeringAreaDefinition.cs),
# ContactEffect (SpellContactDefinition.cs).
FIREBALL, TRAVELING, CHAIN, ROCKFALL, METEOR = range(5)
SOLAR_FLARES, HAILSTORM, ICE_WALL = range(3)
NO_EFFECT, STAGGER, PUSH, STATUS = range(4)
AREA_KINDS = ("AreaDamageDefinition", "LingeringAreaDefinition")
BURN = "scenes/buffs/burn.tres"


@dataclass(frozen=True)
class Strikes:
    """The contacts one cast lands: `direct` full hits on struck monsters, landing as projectiles, and `area` contacts
    of `share` of the hit each (splashes, rings, shards, touches)."""
    direct: float
    area: float
    share: float = 1.0

    @property
    def hits(self) -> float:
        """The contacts in full hits."""
        return self.direct + self.area * self.share


@dataclass(frozen=True)
class Spell:
    name: str                  # the SpellDefinition file's stem, e.g. "fireball"
    title: str
    kind: str                  # its definition's script class
    values: dict               # the definition's properties, with the script's defaults
    duration: float            # seconds its visual runs (a lingering area's life)
    file: R.TextResource       # the SpellDefinition, which holds the mana
    section: R.Section
    combat_file: R.TextResource  # the definition its scene casts with, which holds the damage
    combat: R.Section

    @property
    def levels(self) -> int:
        return len(self.values.get("DamageScaleByLevel") or self.values.get("CapacityScaleByLevel"))

    @property
    def aimed(self) -> bool:
        """Whether it strikes chosen monsters (TargetedSpellDefinition) rather than everyone in an area."""
        return self.kind == "TargetedSpellDefinition"

    def at(self, key: str, level: int, default=0.0):
        series = self.values.get(key) or []
        return series[level - 1] if len(series) >= level else default

    def scale(self, level: int) -> float:
        """Damage per contact, in focus hits."""
        return self.at("DamageScaleByLevel", level)

    @property
    def defense(self) -> bool:
        """Whether its worth is a defense the damage-first rule leaves whole: a ward's soak, Ice Wall's barrier."""
        return self.kind == "MagicGuardDefinition" or (self.kind == "LingeringAreaDefinition"
                                                       and self.values["Kind"] == ICE_WALL)

    def strikes(self, level: int, n: float, radius: float = None, distance: float = None) -> Strikes:
        """
        The contacts one cast lands on `n` monsters of body `radius` standing together, aimed from `distance` metres
        (ENGAGEMENT `ranged`): a standard monster's by default.
        """
        v, k = self.values, self.kind
        r = P.ARCHETYPES["standard"]["radius"] if radius is None else radius
        if k == "TargetedSpellDefinition":
            shots = self.at("TargetsByLevel", level, 1)
            if v["Delivery"] == CHAIN:
                # Each return through the caster uses up a hop and makes every monster eligible again.
                return Strikes(shots - shots // (n + 1) if v["RelaysThroughCaster"] else min(shots, n), 0)
            area, share = v["Targeting"] == 1, v["SplashDamageScale"]
            splash = (area or v["SplashOnImpact"]) and share > 0
            others = near(v["HitRadius"] + r) * (n - 1) if splash else 0.0
            struck = min(shots, n)
            if area:  # Meteor, Rockfall: each wave strikes up to `shots` monsters; the rest fall on empty ground
                waves = self.at("WavesByLevel", level, 1)
                return Strikes(struck * waves, struck * others * waves, share)
            direct, splashes = struck, struck * others
            for extra in range(1, int(shots - struck) + 1):
                # The fan beyond the pack: alternate sides of the aimed monster, one ScatterSpacing further out each pair.
                angle = math.radians((extra + 1) // 2 * v["ScatterSpacing"])
                offset = (P.ENGAGEMENT["ranged"] if distance is None else distance) * math.sin(angle)
                reach = P.MAGIC["projectile"] if v["Delivery"] == FIREBALL else v["StrikeRadius"]
                if offset <= r + reach and (splash or v["Delivery"] == FIREBALL):
                    direct += 1
                    splashes += others
                elif splash and offset <= r + v["HitRadius"]:
                    splashes += 1 + others
            return Strikes(direct, splashes, share)
        if k == "AreaDamageDefinition":
            return Strikes(0, n * self.at("WavesByLevel", level, 1))
        if k == "LingeringAreaDefinition":
            if v["Kind"] == HAILSTORM:
                share = min(1.0, ((v["ShardHitRadius"] + r) / self.at("RadiusByLevel", level)) ** 2)
                return Strikes(0, self.at("ShardsPerSecondByLevel", level) * self.duration * n * share)
            if v["Kind"] == ICE_WALL:
                return Strikes(0, n * self.repels())
            return Strikes(0, n * P.MAGIC["serpent_touches"])
        return Strikes(0, 0)

    def contacts(self, level: int, n: float, radius: float = None) -> float:
        """Damaging contacts one cast lands on `n` monsters, in full hits."""
        return self.strikes(level, n, radius).hits

    def repels(self) -> float:
        """How often one monster pressing on the Ice Wall is repelled over its life."""
        v = self.values
        return P.MAGIC["wall_presence"] * self.duration / (v["RepelSeconds"] + v["RepelPush"] / _speed())

    def reflections(self, level: int) -> float:
        """
        Hits a ward reflects before it breaks, each carrying its effect: its capacity over a standard monster's blow
        where a focus of tier `level` is first worn; 0 for any other spell.
        """
        if self.kind != "MagicGuardDefinition":
            return 0.0
        import model as M
        return self.at("CapacityScaleByLevel", level) * _focus(level) / M.monster("standard", M.tier_depth(level)).hit

    def pushed(self, level: int) -> float:
        """Metres one cast pushes each monster it reaches: a ring's waves, the Ice Wall's repels, a ward's reflections."""
        push = self.at("DoseByLevel", level) if self.values["ContactEffect"] == PUSH else 0.0
        if self.kind == "AreaDamageDefinition":
            return push * self.at("WavesByLevel", level, 1)
        if self.kind == "MagicGuardDefinition":
            return push * self.reflections(level)
        if self.kind == "LingeringAreaDefinition" and self.values["Kind"] == ICE_WALL:
            return self.repels() * self.values["RepelPush"]
        return 0.0

    @property
    def status(self) -> str | None:
        """The status its contacts set (ContactEffect Status): "freeze", "chill" or "burn"; None for any other effect."""
        return self.values["Status"] if self.values["ContactEffect"] == STATUS else None

    def dosed(self, level: int, n: float, radius: float = None) -> float:
        """
        Monster-seconds one cast's status lasts on `n` monsters: its dose on each monster a contact carrying it reaches,
        an aimed spell's struck monsters (a splash carries none), every monster an area reaches, a ward's attacker for
        each reflected hit. A repeat only refreshes, so a monster touched k times over the spell's life keeps it k doses
        at most, and no longer than that life and one dose.
        """
        if not self.status:
            return 0.0
        dose = self.at("DoseByLevel", level)
        if self.kind == "MagicGuardDefinition":
            return self.reflections(level) * dose
        strikes = self.strikes(level, n, radius)
        monsters = min(strikes.direct, n) if self.aimed else n
        each = (strikes.direct if self.aimed else strikes.area) / monsters if monsters else 0.0
        return monsters * min(each * dose, self.duration + dose)

    def burn(self, level: int, n: float, radius: float = None) -> float:
        """
        The burns one cast lights on `n` monsters, in focus hits: each burns its `HitShare` of the hit that lit it a
        second (BurnBuff), a contact's hit or a ward's reflected hit. Burns pass armor and never crit.
        """
        if self.status != "burn":
            return 0.0
        share = self.values["HitShare"]
        if self.kind == "MagicGuardDefinition":
            # Each reflected hit lights its own burn: over the ward's life, its whole reflection burns a dose long.
            v = self.at("CapacityScaleByLevel", level) * self.at("ReflectionByLevel", level)
            return share * v * self.at("DoseByLevel", level)
        return share * self.scale(level) * self.dosed(level, n, radius)

    def held(self, level: int, n: float, archetype: str = "standard") -> float:
        """Seconds one cast holds the average one of `n` monsters of `archetype`: its freeze and its poise breaks."""
        frozen = self.dosed(level, n, P.ARCHETYPES[archetype]["radius"]) / n if self.status == "freeze" else 0.0
        return frozen + self.breaks(level, n, archetype) * stagger_seconds(archetype)

    def stall(self, level: int, n: float, resists: bool = False) -> float:
        """
        Monster-seconds of attacks one cast prevents: its freeze as a hold (`hold_seconds`), its chill (MAGIC `chill`
        of each chilled second), its push (`push_seconds`), a wall held. A monster that `resists` knockback is never
        pushed (its poise pays instead: `breaks`).
        """
        v, k = self.values, self.kind
        status = {"freeze": P.MAGIC["freeze"], "chill": P.MAGIC["chill"]}.get(self.status, 0.0) * self.dosed(level, n)
        if k == "AreaDamageDefinition":
            return status + (0.0 if resists else n * push_seconds(self.pushed(level)))
        if k == "MagicGuardDefinition" and v["ContactEffect"] == PUSH and not resists:
            # Each reflected hit pushes its attacker on its own, which walks back each time.
            return self.reflections(level) * push_seconds(self.at("DoseByLevel", level))
        if k == "LingeringAreaDefinition" and v["Kind"] == ICE_WALL:
            return status + n * P.MAGIC["wall_presence"] * self.duration
        return status

    def poise_worn(self, level: int, n: float, radius: float = None) -> float:
        """
        Poise one cast's stagger wears off each of `n` monsters: its dose on every contact that carries it, which for an
        aimed spell is its direct hits only (a splash carries no effect) and for a ward its reflected hits.
        """
        if self.values["ContactEffect"] != STAGGER:
            return 0.0
        if self.kind == "MagicGuardDefinition":
            carried = self.reflections(level)
        else:
            strikes = self.strikes(level, n, radius)
            carried = strikes.direct if self.aimed else strikes.area
        return self.at("DoseByLevel", level) * carried / n

    def breaks(self, level: int, n: float, archetype: str = "standard") -> float:
        """
        The share of a poise break one cast lands on each of `n` monsters of `archetype`: the poise its stagger wears,
        and a gatekeeper's resisted push (POISE `push` a metre), over the monster's meter (POISE `hits`), at most one.
        A monster without poise (a swarmer) is never broken: a stagger acts only on poise.
        """
        meter = P.POISE["hits"][archetype] * P.POISE["hit"]
        if meter <= 0:
            return 0.0
        worn = self.poise_worn(level, n, P.ARCHETYPES[archetype]["radius"])
        if archetype == "boss":
            worn += self.pushed(level) * P.POISE["push"]
        return min(1.0, worn / meter)

    def control(self, level: int, n: float, archetype: str = "standard") -> float:
        """
        What one cast's crowd control is worth on `n` monsters of `archetype`, in focus hits: its `stall` at
        `stall_worth`, its poise breaks (`breaks`) at `break_worth`, and the harder hits on what it holds
        (`punish_worth`). A gatekeeper resists the push.
        """
        return (self.stall(level, n, resists=archetype == "boss") * stall_worth(n)
                + break_worth(archetype, n, self.breaks(level, n, archetype))
                + punish_worth(self.held(level, n, archetype)))

    def mark(self) -> float:
        """
        What one cast's mark is worth in focus hits: the extra damage of the missiles that follow it while the monsters
        it damaged stay exposed (EXPOSED). It does not grow with the pack, as the missiles strike one monster at a time.
        """
        seconds = self.values.get("ExposeSeconds") or 0.0
        return (P.EXPOSED["damage"] - 1) * seconds * P.EXPOSED["follow"] * missile_rate()

    def damage(self, level: int, n: float, radius: float = None) -> float:
        """
        The damage one cast deals `n` monsters, in focus hits: its contacts, its burns and a ward's soak (`soak_worth`)
        and reflection.
        """
        worth = self.at("DamageScaleByLevel", level) * self.contacts(level, n, radius) + self.burn(level, n, radius)
        if self.kind == "MagicGuardDefinition":
            worth += self.at("CapacityScaleByLevel", level) * (soak_worth(level) + self.at("ReflectionByLevel", level))
        return worth

    def value(self, level: int, n: float) -> float:
        """What one cast is worth on a pack of `n` standard monsters, in focus hits."""
        return self.damage(level, n) + self.control(level, n) + self.mark()

    def lone(self, level: int, archetype: str = "standard") -> float:
        """
        What one cast is worth on a single monster of `archetype`, in focus hits. A gatekeeper resists the push, which
        wears down its poise instead (`breaks`).
        """
        radius = P.ARCHETYPES[archetype]["radius"]
        return self.damage(level, 1, radius) + self.control(level, 1, archetype) + self.mark()

    def mana(self, level: int) -> float:
        """Mana per cast: its worth on the expected pack (MAGIC `pack`) over the budget, in whole points."""
        return max(1.0, round(self.value(level, P.MAGIC["pack"]) / P.MAGIC["budget"]))


def missile_rate() -> float:
    """Focus hits a second the Mage's missiles deal while they fire: its focus's volley over the volley's cycle."""
    w = P.WEAPONS[P.CLASSES["mage"]["weapon"]]
    return w["darts"] * w["dart_scale"] / w["cycle"]


def stall_worth(n: float) -> float:
    """
    What one monster-second of crowd control is worth in focus hits against `n` monsters. Killing them one at a time,
    a focus hit shortens the fight by 1/h seconds (h = `missile_rate`) for the (n + 1) / 2 monsters still standing on
    average, while a monster-second takes one monster's attacks away: 2h / (n + 1), the whole h against one monster.
    """
    return 2 * missile_rate() / (n + 1)


def break_worth(archetype: str = "boss", n: float = 1, share: float = 1.0) -> float:
    """
    What one cast that lands `share` of a break on each of `n` monsters of `archetype` gains from them, in focus hits:
    each break holds a monster's attacks for its stagger (POISE `stagger`, `break_hold`) at `stall_worth`. The punish
    window it opens is `punish_worth`'s.
    """
    return n * share * break_hold(stagger_seconds(archetype)) * stall_worth(n)


def punish_worth(seconds: float) -> float:
    """
    What holding the monster the missiles strike for `seconds` (a freeze, a stagger) is worth in focus hits: every hit
    on it lands POISE `staggered` times harder (the punish window), and the missiles fire at it EXPOSED `follow` of the
    time, as the mark's extra damage is priced. It does not grow with the pack, as they strike one monster at a time.
    """
    return (P.POISE["staggered"] - 1) * seconds * P.EXPOSED["follow"] * missile_rate()


@functools.cache
def burn_share() -> float:
    """The share of the hit that lit it a burn deals each second (burn.tres's HitShare)."""
    f = R.load(R.ROOT / BURN)
    return f.get(f.main, "HitShare")


def stagger_seconds(archetype: str) -> float:
    """Seconds a poise break staggers a monster of `archetype` (POISE `stagger`, the standard monster's by default)."""
    stagger = P.POISE["stagger"]
    return stagger.get(archetype, stagger["standard"])


def travel(push: float) -> float:
    """
    Metres a push of `push` carries a monster before a wall, prop or closed door stops it: the free run behind monsters
    on generated floors is exponential with mean MAGIC `room`, so a push of p carries room·(1 - e^(-p/room)).
    """
    room = P.MAGIC["room"]
    return room * (1 - math.exp(-push / room)) if push > 0 else 0.0


def push_seconds(push: float, speed: float = None) -> float:
    """
    Monster-seconds of attacks a push of `push` metres takes from one monster: the time its `travel` carries it
    (`carry_seconds`) and walks it back at `speed` (the standard monster's by default).
    """
    distance = travel(push)
    return carry_seconds(distance) + distance / (speed or _speed())


def carry_seconds(distance: float) -> float:
    """Seconds a push carries a monster `distance` metres, slowing at MAGIC `deceleration`: d = a·t² / 2."""
    return math.sqrt(2 * distance / P.MAGIC["deceleration"]) if distance > 0 else 0.0


def hold_seconds(seconds: float) -> float:
    """Monster-seconds of attacks a freeze of `seconds` takes from one monster: MAGIC `freeze` of them."""
    return P.MAGIC["freeze"] * seconds


def break_hold(seconds: float) -> float:
    """Monster-seconds of attacks a stagger of `seconds` takes from one monster: POISE `hold` of them."""
    return P.POISE["hold"] * seconds


@functools.cache
def _pool(level: int) -> float:
    """The expected Mage's mana pool where a focus of tier `level` is first worn."""
    import model as M  # model builds heroes with spells, so it is loaded only when needed
    return M.hero("mage", M.tier_depth(level)).mana


@functools.cache
def soak_worth(level: int) -> float:
    """
    What a ward's soak of one focus hit is worth in focus hits, where a focus of tier `level` is first worn: MAGIC
    `soak` times the monster-seconds of attacks it takes away (the soak over a standard monster's damage a second on the
    expected Mage, `model.monster_dps`) at `stall_worth`, as crowd control is priced.
    """
    import model as M
    depth = M.tier_depth(level)
    m = M.monster("standard", depth)
    seconds = _focus(level) / M.monster_dps(m, M.hero("mage", depth), P.SKILL[P.REFERENCE_SKILL])
    return P.MAGIC["soak"] * seconds * stall_worth(P.MAGIC["pack"])


@functools.cache
def _focus(level: int) -> float:
    """The expected Mage's focus hit where a focus of tier `level` is first worn."""
    import model as M
    return M.hero("mage", M.tier_depth(level)).spell_hit


def cap_worth(level: int) -> float:
    """The most one cast of `level` may be worth: MAGIC `cap` of the pool there, in focus hits at the budget."""
    return P.MAGIC["cap"] * _pool(level) * P.MAGIC["budget"]


def near(radius: float) -> float:
    """Share of a pack's other monsters standing within `radius` metres of one of them (MAGIC `spread`)."""
    return min(1.0, radius / P.MAGIC["spread"])


def _speed() -> float:
    """Metres a second a pushed or repelled monster walks back at: the standard monster's."""
    return P.ARCHETYPES["standard"]["speed"]


def derive(s: Spell) -> tuple[dict[str, list], list[str]]:
    """
    The level series `derive` writes for `s`, and notes on the levels that miss a rule. They come from its base
    (params.SPELL_LEVELS) and the level rules (SPELL_RULES) alone, never from the series written before, so a run
    repeats itself. Level by level: the reach and the doses follow the rules, an extra wave, target or hop is taken when
    the cast still fits its share of the cap with no smaller hit than the level before, and the damage per contact fills
    the rest, the dose giving way first where damage would fall below SPELL_RULES `damage` of the worth.
    """
    base, rules, pack = P.SPELL_LEVELS[s.name], P.SPELL_RULES, P.MAGIC["pack"]
    steps, levels, notes = rules["steps"], range(1, s.levels + 1), []
    out: dict[str, list] = {}
    span = base.get("radius") or (rules["reach"] if s.values.get("RadiusByLevel") else None)
    if span:
        out["RadiusByLevel"] = R.Floats(_step(_lerp(span, level, s.levels), steps["RadiusByLevel"]) for level in levels)
    if "density" in base:
        out["ShardsPerSecondByLevel"] = R.Floats(round(base["density"] * r * r) for r in out["RadiusByLevel"])
    doses = {key: [_step(first * (1 + rules["dose"] * (level - 1)), steps[key]) for level in levels]
             for key, first in base.get("dose", {}).items()}
    hit = "CapacityScaleByLevel" if s.kind == "MagicGuardDefinition" else "DamageScaleByLevel"
    count_key, count = base.get("count", (None, 0))
    share = base.get("share", 1.0)
    share = share if isinstance(share, tuple) else (share,)
    series = {key: [] for key in [hit, *doses, *([count_key] if count_key else [])]}

    def trial(level, n, dose, scale):
        """`s` with its levels so far and level `level` at count `n`, the dose share `dose` and hit `scale`."""
        now = {key: values + [None] for key, values in series.items()}
        now[hit][-1] = scale
        for key in doses:
            low = series[key][-1] if series[key] else 0.0
            now[key][-1] = low + (doses[key][level - 1] - low) * dose
        if count_key:
            now[count_key][-1] = n
        return replace(s, values=s.values | out | now)

    for level in levels:
        target = share[min(level, len(share)) - 1] * cap_worth(level)
        # No hit is smaller than the level before's; a ward's capacity only keeps the damage it absorbed.
        floor = series[hit][-1] if series[hit] else 0.0
        if s.kind == "MagicGuardDefinition" and level > 1:
            floor *= _focus(level - 1) / _focus(level)
        counts = [count] if level == 1 else [series[count_key][-1] + 1, series[count_key][-1]] if count_key else [0]
        for n in counts:
            dose = 1.0
            unit = trial(level, n, dose, 1.0)
            per = unit.damage(level, pack)
            rest = lambda d: (lambda t: t.control(level, pack) + t.mark())(trial(level, n, d, 0.0))
            if not s.defense and rest(1.0) > (1 - rules["damage"]) * target and doses:
                # The dose gives way, down to the level before's, until the damage is its share of the worth.
                lo, hi = 0.0, 1.0
                for _ in range(30):
                    mid = (lo + hi) / 2
                    lo, hi = (mid, hi) if rest(mid) <= (1 - rules["damage"]) * target else (lo, mid)
                dose = lo
            scale = (target - rest(dose)) / per if per > 0 else 0.0
            if n == counts[-1] or scale >= floor:
                break
        scale = max(floor, _step(scale, steps[hit], down=True))
        done = trial(level, n, dose, scale)
        for key in series:
            series[key].append(done.values[key][level - 1])
        worth = done.value(level, pack)
        if worth > cap_worth(level) * 1.005:
            notes.append(f"level {level} is worth {worth / cap_worth(level):.0%} of the cap, as its hit may not shrink")
        if not s.defense and done.damage(level, pack) < rules["damage"] * worth * 0.98:  # past rounding
            notes.append(f"level {level}: damage is {done.damage(level, pack) / worth:.0%} of its worth")
    for key, values in series.items():
        unit = steps.get(key)
        out[key] = R.Floats(_step(v, unit) for v in values) if unit else [int(v) for v in values]
    return out, notes


def _lerp(span: tuple, level: int, levels: int) -> float:
    first, last = span
    return first + (last - first) * (level - 1) / max(1, levels - 1)


def _step(value: float, unit: float, down: bool = False) -> float:
    """`value` rounded to whole `unit`s (`down`: never up)."""
    units = math.floor(value / unit + 1e-6) if down else round(value / unit)
    return round(units * unit, 4)


_KEYS = ("Delivery", "Targeting", "TargetsByLevel", "DamageScaleByLevel", "WavesByLevel", "HitRadius", "SplashOnImpact",
         "SplashDamageScale", "StrikeRadius", "ScatterSpacing", "RelaysThroughCaster", "RadiusByLevel", "ContactEffect",
         "DoseByLevel", "Status", "ExposeSeconds", "Kind", "ShardsPerSecondByLevel", "ShardHitRadius", "RepelSeconds",
         "RepelPush", "CapacityScaleByLevel", "ReflectionByLevel")


def _status(df: R.TextResource, ref) -> tuple[str | None, float]:
    """
    What a contact definition's `Status` is, by the buff it names: "burn" (a BurnBuff, with its HitShare), else "freeze"
    or "chill" by its condition (frozen.tres, chilled.tres).
    """
    if not isinstance(ref, R.Ref):
        return None, 0.0
    bf, bs = df.follow(ref)
    if bf.script_class == "BurnBuff":
        return "burn", bf.get(bs, "HitShare")
    condition = bf.get(bs, "Condition")
    name = bf.ext_path(condition.id).rsplit("/", 1)[-1] if isinstance(condition, R.Ref) else ""
    return {"frozen.tres": "freeze", "chilled.tres": "chill"}.get(name), 0.0


def _timeline_duration(scene: R.TextResource) -> float:
    """Seconds the visual's timeline runs (`VisualEffectTimeline.Duration`), 0 without one."""
    timeline = next((s for s in scene.sections if s.kind == "node" and s.attrs.get("name") == "Timeline"), None)
    return scene.get(timeline, "Duration", 0.0) if timeline else 0.0


@functools.cache
def catalog() -> dict[str, Spell]:
    """Every spell definition the game holds, by file stem."""
    spells = {}
    for path in sorted((R.ROOT / SPELLS_DIR).glob("*.tres")):
        f = R.load(path)
        if f.script_class != "SpellDefinition":
            continue
        scene = R.load(R.res_path(f.ext_path(f.get(f.main, "SpellScene").id)))
        df, ds = scene.follow(scene.get(scene.root, "Definition"))
        visual = scene.get(scene.root, "VisualScene")
        duration = _timeline_duration(R.load(R.res_path(scene.ext_path(visual.id)))) if visual is not None else 0.0
        values = {key: df.get(ds, key) for key in _KEYS}
        values["Status"], values["HitShare"] = _status(df, values["Status"])
        spells[path.stem] = Spell(name=path.stem, title=f.get(f.main, "DisplayName") or path.stem, kind=df.script_class,
                                  values=values, duration=duration, file=f, section=f.main, combat_file=df, combat=ds)
    return spells
