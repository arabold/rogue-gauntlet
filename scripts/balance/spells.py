"""
The spells as the game authors them (`scenes/magic/spells/*.tres` and the definition each spell scene carries), and what
one cast is worth in the model's currency: focus hits, the hit of the wand or staff that casts it. A cast's worth is
each contact's damage scale times the contacts `n` monsters take (a direct hit on each struck monster, its splash
share on the others), plus burns, the monster-seconds its crowd control keeps monsters from attacking, the damage its
ward soaks and the missile damage its mark adds, at MAGIC's exchange rates. `derive` prices every spell from that one
budget (`mana`) on the expected pack, `audit` compares it with one monster (`lone`), and the simulator casts the Mage's
spell through `strikes`.
"""
from __future__ import annotations

import functools
import math
from dataclasses import dataclass

import params as P
import resources as R

SPELLS_DIR = "scenes/magic/spells"
# TargetDeliveryKind and SpellTargetingKind (TargetedSpellDefinition.cs), LingeringAreaKind (LingeringAreaDefinition.cs).
FIREBALL, TRAVELING, CHAIN, ROCKFALL, METEOR = range(5)
SOLAR_FLARES, HAILSTORM, ICE_WALL = range(3)
AREA_KINDS = ("AreaDamageDefinition", "FrostNovaDefinition", "LingeringAreaDefinition")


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

    def fit(self, level: int) -> float:
        """
        The share of its authored damage a level keeps so one cast costs at most MAGIC `cap` of the Mage's pool at the
        depth the level drops: 1 when it fits. Crowd control and the mark are kept whole, so only the damage gives way.
        """
        damage = self.damage(level, P.MAGIC["pack"])
        room = cap_worth(level) - self.stall(level, P.MAGIC["pack"]) * P.MAGIC["stall"] - self.mark()
        return 1.0 if damage <= 0 else min(1.0, max(0.0, room / damage))

    def scale(self, level: int) -> float:
        """Damage per contact once fitted, in focus hits."""
        return self.at("DamageScaleByLevel", level) * self.fit(level)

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
        if k in ("AreaDamageDefinition", "FrostNovaDefinition"):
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

    def pushed(self, level: int) -> float:
        """Metres one cast pushes each monster it reaches: a ring's waves, the Ice Wall's repels."""
        if self.kind in ("AreaDamageDefinition", "FrostNovaDefinition"):
            return self.at("PushByLevel", level) * self.at("WavesByLevel", level, 1)
        if self.kind == "LingeringAreaDefinition" and self.values["Kind"] == ICE_WALL:
            return self.repels() * self.values["RepelPush"]
        return 0.0

    def stall(self, level: int, n: float, resists: bool = False) -> float:
        """
        Monster-seconds of attacks one cast prevents: a freeze, a push walked back, a wall held. A monster that
        `resists` knockback is never pushed (its poise pays instead: `lone`).
        """
        v, k = self.values, self.kind
        if k in ("AreaDamageDefinition", "FrostNovaDefinition"):
            pushed = 0.0 if resists else self.pushed(level) / _speed()
            return n * (pushed + self.at("FreezeSecondsByLevel", level))
        if k == "LingeringAreaDefinition" and v["Kind"] == ICE_WALL:
            return n * P.MAGIC["wall_presence"] * self.duration
        return 0.0

    def mark(self) -> float:
        """
        What one cast's mark is worth in focus hits: the extra damage of the missiles that follow it while the monsters
        it damaged stay exposed (EXPOSED). It does not grow with the pack, as the missiles strike one monster at a time.
        """
        seconds = self.values.get("ExposeSeconds") or 0.0
        return (P.EXPOSED["damage"] - 1) * seconds * P.EXPOSED["follow"] * missile_rate()

    def damage(self, level: int, n: float, radius: float = None) -> float:
        """
        The authored damage one cast deals `n` monsters, in focus hits: its contacts, a Fire Serpent's burns and a
        ward's soak and reflection.
        """
        v, magic = self.values, P.MAGIC
        contacts = self.contacts(level, n, radius)
        worth = self.at("DamageScaleByLevel", level) * contacts + contacts / magic["serpent_touches"] * self.burn(level)
        if self.kind == "MagicGuardDefinition":
            worth += self.at("CapacityScaleByLevel", level) * (magic["absorb"] + self.at("ReflectionByLevel", level))
        return worth

    def burn(self, level: int) -> float:
        """
        The authored burn each monster the Fire Serpent touches takes, in focus hits: the burn's whole duration after
        its last touch. Burns never crit; other spells have none.
        """
        v = self.values
        if self.kind != "LingeringAreaDefinition" or v["Kind"] != SOLAR_FLARES:
            return 0.0
        return self.at("BurnScaleByLevel", level) * v["BurnDuration"] / v["BurnTickSeconds"]

    def value(self, level: int, n: float) -> float:
        """What one cast is worth on a pack of `n` standard monsters once fitted, in focus hits."""
        return self.damage(level, n) * self.fit(level) + self.stall(level, n) * P.MAGIC["stall"] + self.mark()

    def lone(self, level: int, archetype: str = "standard") -> float:
        """
        What one cast is worth on a single monster of `archetype` once fitted, in focus hits. A gatekeeper resists the
        push, which wears down its poise instead: a share of a break's worth (`break_worth`).
        """
        boss = archetype == "boss"
        radius = P.ARCHETYPES[archetype]["radius"]
        worth = self.damage(level, 1, radius) * self.fit(level) + self.stall(level, 1, resists=boss) * P.MAGIC["stall"]
        if boss:
            worth += self.pushed(level) * P.POISE["push"] / (P.POISE["hits"]["boss"] * P.POISE["hit"]) * break_worth()
        return worth + self.mark()

    def mana(self, level: int) -> float:
        """Mana per cast: its worth on the expected pack (MAGIC `pack`) over the budget, in whole points."""
        return max(1.0, round(self.value(level, P.MAGIC["pack"]) / P.MAGIC["budget"]))


def missile_rate() -> float:
    """Focus hits a second the Mage's missiles deal while they fire: its focus's volley over the volley's cycle."""
    w = P.WEAPONS[P.CLASSES["mage"]["weapon"]]
    return w["darts"] * w["dart_scale"] / w["cycle"]


def break_worth() -> float:
    """
    A gatekeeper's poise break in focus hits: for POISE `stagger` seconds the missiles deal `staggered` times their
    damage and the gatekeeper does not attack (MAGIC `stall`).
    """
    return P.POISE["stagger"] * ((P.POISE["staggered"] - 1) * missile_rate() + P.MAGIC["stall"])


@functools.cache
def _pool(level: int) -> float:
    """The expected Mage's mana pool where a focus of tier `level` is first worn."""
    import model as M  # model builds heroes with spells, so it is loaded only when needed
    return M.hero("mage", M.tier_depth(level)).mana


def cap_worth(level: int) -> float:
    """The most one cast of `level` may be worth: MAGIC `cap` of the pool there, in focus hits at the budget."""
    return P.MAGIC["cap"] * _pool(level) * P.MAGIC["budget"]


def near(radius: float) -> float:
    """Share of a pack's other monsters standing within `radius` metres of one of them (MAGIC `spread`)."""
    return min(1.0, radius / P.MAGIC["spread"])


def _speed() -> float:
    """Metres a second a pushed or repelled monster walks back at: the standard monster's."""
    return P.ARCHETYPES["standard"]["speed"]


_KEYS = ("Delivery", "Targeting", "TargetsByLevel", "DamageScaleByLevel", "WavesByLevel", "HitRadius", "SplashOnImpact",
         "SplashDamageScale", "StrikeRadius", "ScatterSpacing", "RelaysThroughCaster", "RadiusByLevel", "PushByLevel",
         "FreezeSecondsByLevel", "ExposeSeconds", "Kind", "ShardsPerSecondByLevel", "ShardHitRadius", "RepelSeconds",
         "RepelPush", "BurnScaleByLevel", "BurnDuration", "BurnTickSeconds", "CapacityScaleByLevel", "ReflectionByLevel")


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
        spells[path.stem] = Spell(name=path.stem, title=f.get(f.main, "DisplayName") or path.stem, kind=df.script_class,
                                  values={key: df.get(ds, key) for key in _KEYS}, duration=duration, file=f, section=f.main,
                                  combat_file=df, combat=ds)
    return spells
