"""
The spells as the game authors them (`scenes/magic/spells/*.tres` and the definition each spell scene carries), and what
one cast is worth in the model's currency: focus hits, the hit of the wand or staff that casts it. A cast's worth is
each contact's damage scale times the contacts `n` monsters take (a direct hit on each struck monster, its splash
share on the others), plus its burns, the monster-seconds its crowd control keeps monsters from attacking (a freeze, a
chill, a push, a wall), the harder hits on what it holds (the punish window), the damage its ward soaks and the missile
damage its mark adds and the damage a drain heals, at MAGIC's exchange rates, and an arcane spell, which nothing resists,
the share the four other elements lose to resistance besides (`sure`). `derive` prices every spell from that one
budget (`mana`) on the expected pack, `audit` compares it with one monster (`lone`), and the simulator casts the Mage's
spell through `strikes`.
"""
from __future__ import annotations

import functools
import math
from dataclasses import dataclass, field, replace

import params as P
import resources as R
import world as W

SPELLS_DIR = "scenes/magic/spells"
# The delivery strategies (TargetedDelivery, LingeringDelivery) the model prices, by class: a definition's `Delivery`
# value is its delivery's class, and the delivery's own properties join the definition's `values`. A delivery missing
# here is refused rather than priced as another.
PROJECTILE, TRAVELING, CHAIN, FALLING = "ProjectileDelivery", "TravelingStrikeDelivery", "ChainDelivery", "FallingStrikeDelivery"
FLAMES, SHARDS, WALL, STANDING_GROUND = ("SweepingFlameDelivery", "FallingShardDelivery", "RepellingWallDelivery",
                                      "StandingGroundDelivery")
DELIVERIES = (PROJECTILE, TRAVELING, CHAIN, FALLING, FLAMES, SHARDS, WALL, STANDING_GROUND)
# The spells with a node of their own rather than a delivery: Life Drain's tethered beams, Tempest's roaming tornadoes,
# and Possession, which only turns monsters.
DRAIN, WHIRLWIND, POSSESSION = ("LifeDrainDefinition", "WhirlwindDefinition", "PossessionDefinition")
AREA_KINDS = ("AreaDamageDefinition", "LingeringAreaDefinition", WHIRLWIND)
# Each effect class's amount (Effect.Amount): a lasting effect's seconds, a push's metres, a stagger's poise, a health
# change's points.
AMOUNTS = {"HealthEffect": "Points", "PushEffect": "Metres", "StaggerEffect": "Poise", "StateEffect": "Seconds",
           "HealthOverTime": "Seconds", "StatChange": "Seconds", "LookOnlyEffect": "Seconds"}
# What a state entry does, by its ActorState (StateEffect.cs): a freeze holds, a chill slows, the mark exposes, a
# possession turns the monster on its pack.
STATE_KINDS = {"Stunned": "freeze", "Slowed": "chill", "Vulnerable": "mark", "Possessed": "possess"}
# The entry kinds a cast's worth prices; `derive` notes any other, which adds nothing to the worth until it is priced.
PRICED = ("burn", "freeze", "chill", "mark", "push", "stagger", "possess")
# The `values` key of a derive trial's series for the entry its level rules dose (SPELL_LEVELS `dose`).
EFFECT = "effect"
# The element nothing resists (ResistanceRules never lists it), whose casts are priced at a premium (`Spell.sure`).
ARCANE = "Arcane"


@dataclass(frozen=True, eq=False)
class Entry:
    """
    One entry of a spell's effect list (Effect.cs) as the model prices it. `kind` is what it does: "burn" (a
    HealthOverTime ticking `hit_share` of the hit that lit it a second), "freeze", "chill", "mark", "push" or "stagger",
    else its class. It lands at `chance` for `amount` (seconds, metres or poise), or at a spell level for that level's
    `ladder` step (AmountByLevel). `file` and `section` are where `derive` writes its ladder.
    """
    kind: str
    chance: float
    amount: float
    ladder: tuple
    hit_share: float
    file: R.TextResource
    section: R.Section

    def at(self, level: int) -> float:
        """Its amount at spell `level` (Effect.AmountAt): the ladder's step, its last past the end, else its own."""
        return self.ladder[min(level, len(self.ladder)) - 1] if self.ladder and level >= 1 else self.amount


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
    entries: tuple = ()        # its effect list, in order (Entry)
    delivered: dict = field(default_factory=dict)  # value keys authored elsewhere -> (file, section, property)
    element: str = "None"      # its DamageElement, by name

    def target(self, key: str) -> tuple[R.TextResource, R.Section, str]:
        """Where `key` is authored: its delivery or standing-ground profile, else the combat definition."""
        return self.delivered.get(key, (self.combat_file, self.combat, key))

    def source(self, key: str) -> tuple[R.TextResource, R.Section]:
        """File and section where `key` is authored."""
        file, section, _ = self.target(key)
        return file, section

    @property
    def levels(self) -> int:
        v = self.values
        return len(v.get("DamageScaleByLevel") or v.get("CapacityScaleByLevel") or v.get("TargetsByLevel"))

    @property
    def aimed(self) -> bool:
        """
        Whether it strikes chosen monsters (TargetedSpellDefinition, Life Drain's beams) rather than everyone in an area.
        """
        return self.kind in ("TargetedSpellDefinition", DRAIN)

    def chosen(self, level: int) -> float:
        """How many monsters a spell that picks the nearest takes hold of at `level`: its beams or possessions."""
        return self.at("BeamsByLevel" if self.kind == DRAIN else "TargetsByLevel", level, 1)

    def ticks(self) -> float:
        """Ticks one of Life Drain's beams lands if it holds: one as it latches, then one every interval."""
        return 1 + math.floor(self.values["Duration"] / self.values["TickInterval"] + 1e-4)

    def at(self, key: str, level: int, default=0.0):
        series = self.values.get(key) or []
        return series[level - 1] if len(series) >= level else default

    def scale(self, level: int) -> float:
        """Damage per contact, in focus hits."""
        return self.at("DamageScaleByLevel", level)

    def of(self, kind: str) -> list[Entry]:
        """Its entries of `kind`."""
        return [e for e in self.entries if e.kind == kind]

    @property
    def effect(self) -> Entry | None:
        """The entry its level rules dose (SPELL_LEVELS `dose`): its first besides the mark."""
        return next((e for e in self.entries if e.kind != "mark"), None)

    def dose(self, entry: Entry, level: int) -> float:
        """`entry`'s amount at `level`: a derive trial's series for the dosed entry (EFFECT), else its own."""
        series = self.values.get(EFFECT) if entry is self.effect else None
        return series[level - 1] if series and len(series) >= level else entry.at(level)

    def amount(self, kind: str, level: int) -> float:
        """Its `kind` entries' amount at `level`, each times its chance: a push's metres, a stagger's poise."""
        return sum(e.chance * self.dose(e, level) for e in self.of(kind))

    def sure(self) -> float:
        """
        What an arcane cast is worth over the same cast of another element: the elements monsters resist lose
        `resisted`'s share of their damage and of their effects' doses on the average monster, which an
        arcane cast keeps, as nothing resists it. 1 for any other element, whose worth stays priced on a monster that
        neither resists it nor is weak to it. It scales only what resistance softens: a contact's damage and the seconds
        of its holds, chills and marks, never a push, a stagger, a wall, a burn (dosed by fire) or a ward's soak.
        """
        if self.element != ARCANE:
            return 1.0
        return 1 / (1 - resisted())

    @property
    def defense(self) -> bool:
        """Whether its worth is a defense the damage-first rule leaves whole: a ward's soak, Ice Wall's barrier."""
        return self.kind == "MagicGuardDefinition" or self.values.get("Delivery") == WALL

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
            area, share = v["Delivery"] == FALLING, v["SplashDamageScale"]
            splash = (area or v["SplashOnImpact"]) and share > 0
            others = near(v["HitRadius"] + r) * (n - 1) if splash else 0.0
            struck = min(shots, n)
            if area:  # Brimstone, Rockfall: each wave strikes up to `shots` monsters; the rest fall on empty ground
                waves = self.at("WavesByLevel", level, 1)
                return Strikes(struck * waves, struck * others * waves, share)
            direct, splashes = struck, struck * others
            for extra in range(1, int(shots - struck) + 1):
                # The fan beyond the pack: alternate sides of the aimed monster, one ScatterSpacing further out each pair.
                angle = math.radians((extra + 1) // 2 * v["ScatterSpacing"])
                offset = (P.ENGAGEMENT["ranged"] if distance is None else distance) * math.sin(angle)
                reach = P.MAGIC["projectile"] if v["Delivery"] == PROJECTILE else v["StrikeRadius"]
                if offset <= r + reach and (splash or v["Delivery"] == PROJECTILE):
                    direct += 1
                    splashes += others
                elif splash and offset <= r + v["HitRadius"]:
                    splashes += 1 + others
            return Strikes(direct, splashes, share)
        if k == "AreaDamageDefinition":
            waves = n * self.at("WavesByLevel", level, 1)
            if (v.get("HasGround") and not v.get("AppliesStatusOnly") and not v.get("HoldWhileInside")
                    and v.get("ZoneShape", 0) == 0):
                covered = self.zone_covered(level, n, r)
                tick = v.get("ZoneTickInterval") or 0.5
                ground_ticks = covered * (self.zone_dwell(level, r) / tick)
                share = v.get("ContactDamageShare", 1.0)
                total = waves + ground_ticks
                weighted_share = (waves + ground_ticks * share) / total if total > 0 else 1.0
                return Strikes(0, total, weighted_share)
            return Strikes(0, waves)
        if k == DRAIN:  # each beam ticks on its monster while it holds
            return Strikes(min(self.chosen(level), n) * self.ticks(), 0)
        if k == WHIRLWIND:
            return Strikes(0, n * self.at("CountByLevel", level, 1) * P.MAGIC["tornado_touches"])
        if k == "LingeringAreaDefinition":
            if v["Delivery"] == STANDING_GROUND:
                zd = self.at("ZoneDurationByLevel", level, 6.0)
                touches = n * P.MAGIC["fire_wall_touches"] * (0.5 + 0.5 * zd / 6.0)
                return Strikes(0, touches, v.get("ContactDamageShare", 1.0))
            if v["Delivery"] == SHARDS:
                share = min(1.0, ((v["ShardHitRadius"] + r) / self.at("RadiusByLevel", level)) ** 2)
                return Strikes(0, self.at("ShardsPerSecondByLevel", level) * self.duration * n * share)
            if v["Delivery"] == WALL:
                return Strikes(0, n * self.repels())
            return Strikes(0, n * P.MAGIC["serpent_touches"])
        return Strikes(0, 0)

    def life(self, level: int) -> float:
        """How long the spell's active field or standing ground persists."""
        if self.values.get("Delivery") == STANDING_GROUND:
            return self.at("ZoneDurationByLevel", level, self.duration)
        zone = self.at("ZoneDurationByLevel", level, 0.0) if self.values.get("HasGround") else 0.0
        return max(self.duration, zone)

    def zone_covered(self, level: int, n: float, radius: float) -> float:
        """Monsters of `n` covered by circular standing ground left by the cast."""
        if not self.values.get("HasGround") or self.values.get("ZoneShape", 0) != 0:
            return 0.0
        zr = min(self.at("ZoneRadiusByLevel", level, 0.0), P.MAGIC["spread"])
        if zr <= 0:
            return 0.0
        if self.aimed:
            zones = min(self.values.get("ZoneMaxPerCast") or 1, self.at("TargetsByLevel", level, 1))
            return min(n, zones * (1.0 + near(zr + radius) * max(0.0, n - 1.0)))
        return min(n, n * near(zr + radius))

    def zone_dwell(self, level: int, radius: float = None) -> float:
        """Expected seconds a covered monster spends inside circular standing ground (physical crossing scaled by lifetime)."""
        if not self.values.get("HasGround") or self.values.get("ZoneShape", 0) != 0:
            return 0.0
        zr = min(self.at("ZoneRadiusByLevel", level, 0.0), P.MAGIC["spread"])
        zd = self.at("ZoneDurationByLevel", level, 0.0)
        if zr <= 0 or zd <= 0:
            return 0.0
        r = P.ARCHETYPES["standard"]["radius"] if radius is None else radius
        return min(zd, (zr + r) / monster_speed() * (0.5 + P.MAGIC["zone_presence"] * zd))

    def contacts(self, level: int, n: float, radius: float = None) -> float:
        """Damaging contacts one cast lands on `n` monsters, in full hits."""
        return self.strikes(level, n, radius).hits

    def carriers(self, level: int, n: float, radius: float = None) -> float:
        """
        Contacts one cast lands on `n` monsters that carry its effects: an aimed spell's direct hits (a splash carries
        none), every contact of an area, a ward's reflected hits.
        """
        if self.kind == "MagicGuardDefinition":
            return self.reflections(level)
        if self.kind == POSSESSION:
            return min(self.chosen(level), n)
        strikes = self.strikes(level, n, radius)
        return strikes.direct if self.aimed else strikes.area

    def reached(self, level: int, n: float, radius: float = None) -> float:
        """
        Monsters of `n` one cast's effects reach: an aimed spell's struck ones (or its standing ground's covered
        monsters when `AppliesStatusOnly` is set), those a drain or a possession takes hold of, every one an area covers.
        """
        if self.kind in (DRAIN, POSSESSION):
            return min(self.chosen(level), n)
        base = min(self.strikes(level, n, radius).direct, n) if self.aimed else n
        if (self.values.get("HasGround") and self.values.get("AppliesStatusOnly")
                and self.values.get("ZoneShape", 0) == 0):
            r = P.ARCHETYPES["standard"]["radius"] if radius is None else radius
            return max(base, self.zone_covered(level, n, r))
        return base

    def repels(self) -> float:
        """How often one monster pressing on the Ice Wall is repelled over its life."""
        v = self.values
        return P.MAGIC["wall_presence"] * self.duration / (v["RepelSeconds"] + v["RepelPush"] / monster_speed())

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
        """
        Metres one cast pushes each monster it reaches: a ring's waves, the tornadoes' touches, the Ice Wall's repels, a
        ward's reflections.
        """
        push = self.amount("push", level)
        if self.kind == "AreaDamageDefinition":
            return push * self.at("WavesByLevel", level, 1)
        if self.kind == WHIRLWIND:
            return push * self.at("CountByLevel", level, 1) * P.MAGIC["tornado_touches"]
        if self.kind == "MagicGuardDefinition":
            return push * self.reflections(level)
        if self.values["Delivery"] == WALL:
            return self.repels() * self.values["RepelPush"]
        return 0.0

    def seconds(self, entry: Entry, level: int, n: float, radius: float = None) -> float:
        """
        Monster-seconds one cast's lasting `entry` keeps on `n` monsters where it lands: its dose on each monster a
        contact carrying it reaches, an aimed spell's struck monsters (a splash carries none), every monster an area
        reaches, a ward's attacker for each reflected hit. A repeat only refreshes, so a monster touched k times over the
        spell's life keeps it k doses at most, and no longer than that life and one dose.
        """
        dose = self.dose(entry, level)
        if self.kind == "MagicGuardDefinition":
            return self.reflections(level) * dose
        monsters = self.reached(level, n, radius)
        each = self.carriers(level, n, radius) / monsters if monsters else 0.0
        base = monsters * min(each * dose, self.life(level) + dose)
        if (self.values.get("HasGround") and self.values.get("AppliesStatusOnly")
                and self.values.get("ZoneShape", 0) == 0):
            if entry.kind == "mark" and self.values.get("ExcludeVulnerableMark"):
                return base
            if entry.kind != "mark":
                r = P.ARCHETYPES["standard"]["radius"] if radius is None else radius
                covered = self.zone_covered(level, n, r)
                dwell = self.zone_dwell(level, r)
                return max(base, covered * (dwell + dose))
        return base

    def dosed(self, kind: str, level: int, n: float, radius: float = None) -> float:
        """Monster-seconds one cast's `kind` entries keep on `n` monsters, each times its chance (`seconds`)."""
        return sum(e.chance * self.seconds(e, level, n, radius) for e in self.of(kind))

    def lasting(self, kind: str, level: int, n: float, radius: float = None) -> float:
        """Seconds one cast keeps each of `n` monsters it reaches in its `kind` entries: `dosed` over those it reaches."""
        reached = self.reached(level, n, radius)
        return self.dosed(kind, level, n, radius) / reached if reached else 0.0

    def burn(self, level: int, n: float, radius: float = None) -> float:
        """
        The burns one cast lights on `n` monsters, in focus hits: each burns its `hit_share` of the hit that lit it a
        second (HealthOverTime), a contact's hit or a ward's reflected hit, at its chance. Burns pass armor and never
        crit; a Vulnerable monster's burn is `raised`'s.
        """
        worth = 0.0
        for e in self.of("burn"):
            if self.kind == "MagicGuardDefinition":
                # Each reflected hit lights its own burn: over the ward's life, its whole reflection burns a dose long.
                reflected = self.at("CapacityScaleByLevel", level) * self.at("ReflectionByLevel", level)
                worth += e.chance * e.hit_share * reflected * self.dose(e, level)
            else:
                worth += e.chance * e.hit_share * self.scale(level) * self.seconds(e, level, n, radius)
        return worth

    def lit(self, level: int) -> float:
        """The burn one contact lights on one monster, in focus hits, at its chance: what the simulator deals per cast."""
        return sum(e.chance * e.hit_share * self.scale(level) * self.dose(e, level) for e in self.of("burn"))

    def held(self, level: int, n: float, archetype: str = "standard", sure: float = 1.0) -> float:
        """
        Seconds one cast holds the average one of `n` monsters of `archetype`: its freezes, which a gatekeeper never
        takes (StateEffect.Incapacitates), at `sure` (an arcane cast's premium), and its poise breaks.
        """
        frozen = 0.0 if archetype == "boss" else self.dosed("freeze", level, n, P.ARCHETYPES[archetype]["radius"]) / n
        return frozen * sure + self.breaks(level, n, archetype) * stagger_seconds(archetype)

    def marked(self, level: int) -> float:
        """
        Seconds one cast's mark keeps a monster it reaches Vulnerable, at its chance: one dose, as the missiles follow
        one mark at a time and a refresh only extends what they cannot all use (VULNERABLE `follow`).
        """
        return sum(e.chance * self.dose(e, level) for e in self.of("mark"))

    def stall(self, level: int, n: float, resists: bool = False, chill: bool = True, sure: float = 1.0) -> float:
        """
        Monster-seconds of attacks one cast prevents: its freeze and its possession as holds (`hold_seconds`; what a
        possessed monster does to its pack is not priced), its chill (MAGIC `chill` of each chilled second; the
        simulator plays the slow itself, without it), its push (`push_seconds`), a wall held. A gatekeeper `resists`
        them: it is never frozen or possessed, and never pushed (its poise pays instead: `breaks`). `sure` scales the
        dosed holds and chill, an arcane cast's premium (`sure`).
        """
        v, k = self.values, self.kind
        status = 0.0 if resists else hold_seconds(self.dosed("freeze", level, n) + self.dosed("possess", level, n))
        if chill:
            status += P.MAGIC["chill"] * self.dosed("chill", level, n)
        status *= sure
        if k in ("AreaDamageDefinition", WHIRLWIND):
            return status + (0.0 if resists else n * push_seconds(self.pushed(level)))
        if k == "MagicGuardDefinition" and not resists:
            # Each reflected hit pushes its attacker on its own, which walks back each time.
            return status + self.reflections(level) * sum(e.chance * push_seconds(self.dose(e, level))
                                                          for e in self.of("push"))
        if v.get("Delivery") == WALL:
            return status + n * P.MAGIC["wall_presence"] * self.duration
        return status

    def poise_worn(self, level: int, n: float, radius: float = None) -> float:
        """
        Poise one cast's stagger wears off each of `n` monsters: its dose on every contact that carries it, which for an
        aimed spell is its direct hits only (a splash carries no effect) and for a ward its reflected hits.
        """
        stagger = self.amount("stagger", level)
        return stagger * self.carriers(level, n, radius) / n if stagger else 0.0

    def breaks(self, level: int, n: float, archetype: str = "standard") -> float:
        """
        The share of a poise break one cast lands on each of `n` monsters of `archetype`: the poise its stagger wears,
        and a gatekeeper's resisted push (POISE `push` a metre), over the monster's meter (POISE `hits`), at most one.
        A monster without poise (a swarmer) is never broken: a stagger acts only on poise.
        """
        import model as M
        meter = M.monster_poise(archetype)
        if meter <= 0:
            return 0.0
        worn = self.poise_worn(level, n, P.ARCHETYPES[archetype]["radius"])
        push = self.pushed(level)
        if archetype == "boss":
            worn += push * P.POISE["push"]
        elif push > 0:
            # Monster-only wall slams convert push distance stopped by dungeon walls into poise damage.
            worn += max(0.0, push - travel(push)) * P.POISE["push"]
        return min(1.0, worn / meter)

    def control(self, level: int, n: float, archetype: str = "standard") -> float:
        """
        What one cast's crowd control is worth on `n` monsters of `archetype`, in focus hits: its `stall` at
        `stall_worth`, its poise breaks (`breaks`) at `break_worth`, and the harder hits on what it holds, which is
        Vulnerable meanwhile (`punish_worth`). A gatekeeper resists the freeze and the push. An arcane cast's holds are
        at its premium (`sure`).
        """
        sure = self.sure()
        return (self.stall(level, n, resists=archetype == "boss", sure=sure) * stall_worth(n)
                + break_worth(archetype, n, self.breaks(level, n, archetype))
                + punish_worth(self.held(level, n, archetype, sure)))

    def mark(self, level: int, n: float, archetype: str = "standard") -> float:
        """
        What one cast's mark adds in focus hits: the harder hits (`punish_worth`) of the seconds it keeps the average
        monster Vulnerable beyond what the cast's holds already do, as a freeze or a stagger is Vulnerable too and
        Vulnerable never counts twice. It does not grow with the pack, as the missiles strike one monster at a time. An
        arcane cast's mark is at its premium (`sure`).
        """
        sure = self.sure()
        held = self.held(level, n, archetype, sure)
        return punish_worth(max(held, sure * self.marked(level))) - punish_worth(held)

    def raised(self, level: int, n: float, radius: float = None) -> float:
        """
        The extra damage one cast deals `n` monsters it made Vulnerable, in focus hits: its mark or freeze lands with a
        monster's first contact, so each later contact on that monster and the burn the first one lit land VULNERABLE
        `damage` times harder, the burn while the Vulnerable seconds last. A ward's reflections and an aimed spell's
        splashes carry no mark here.
        """
        exposing = self.of("mark") + self.of("freeze")
        if not exposing or self.kind == "MagicGuardDefinition":
            return 0.0
        chance = max(e.chance for e in exposing)
        share = 1.0 if self.aimed else self.strikes(level, n, radius).share
        later = max(0.0, self.carriers(level, n, radius) - self.reached(level, n, radius)) * share
        vulnerable = max(self.seconds(e, level, n, radius) for e in exposing)
        burns = sum(e.chance * e.hit_share * self.scale(level) * min(self.seconds(e, level, n, radius), vulnerable)
                    for e in self.of("burn"))
        return (P.VULNERABLE["damage"] - 1) * chance * (later * self.scale(level) + burns)

    def damage(self, level: int, n: float, radius: float = None) -> float:
        """
        The damage one cast deals `n` monsters, in focus hits: its contacts, its burns, what its Vulnerable raises
        (`raised`), a ward's soak (`soak_worth`) and reflection, and what a drain heals (`heal_worth`); an arcane
        cast's contacts, and so its drain, at its premium (`sure`).
        """
        dealt = self.at("DamageScaleByLevel", level) * self.contacts(level, n, radius) * self.sure()
        worth = dealt + self.burn(level, n, radius) + self.raised(level, n, radius)
        if self.kind == DRAIN:
            worth += self.values["LifeStealFraction"] * dealt * heal_worth(level)
        if self.kind == "MagicGuardDefinition":
            worth += self.at("CapacityScaleByLevel", level) * (soak_worth(level) + self.at("ReflectionByLevel", level) * self.sure())
        return worth

    def value(self, level: int, n: float) -> float:
        """What one cast is worth on a pack of `n` standard monsters, in focus hits."""
        return self.damage(level, n) + self.control(level, n) + self.mark(level, n)

    def lone(self, level: int, archetype: str = "standard") -> float:
        """
        What one cast is worth on a single monster of `archetype`, in focus hits. A gatekeeper resists the freeze, and
        the push, which wears down its poise instead (`breaks`).
        """
        radius = P.ARCHETYPES[archetype]["radius"]
        return self.damage(level, 1, radius) + self.control(level, 1, archetype) + self.mark(level, 1, archetype)

    def mana(self, level: int) -> float:
        """Mana per cast: its worth on the expected pack (MAGIC `pack`) over the budget, in whole points."""
        return max(1.0, round(self.value(level, P.MAGIC["pack"]) / P.MAGIC["budget"]))


@functools.cache
def resistible() -> tuple[str, ...]:
    """The elements a monster can resist, those with a resistance stat (ResistanceRules): arcane never is."""
    stats = R.csharp_enum("StatType")
    return tuple(e for e in R.csharp_enum("DamageElement") if f"{e}Resistance" in stats)


def resistances(f, section) -> dict[str, float]:
    """A monster definition's resistance per element it resists (a weakness below zero), each withholding that share."""
    return {e: r for e in resistible() if (r := f.get(section, f"{e}Resistance", 0.0) or 0.0)}


@functools.cache
def resisted() -> float:
    """
    The share of a resistible element's damage and of its effects' doses lost to resistance on the average ordinary
    monster: each definition's resistance r to each element withholds r of both. Gatekeepers are left out, as the
    simulator fights them with their own (`model.monster`). Weaknesses are not credited back, by design and unmeasured:
    an element some monsters resist is worth less per mana than one nobody resists, whatever else is weak to it.
    """
    gatekeepers = {R.definition_of(scene)[0].path for n in range(1, len(W.realms()) + 1) if (scene := W.gatekeeper_scene(n))}
    found = [R.load(path) for path in R.monster_definitions() if path not in gatekeepers]
    withheld = sum(max(0.0, r) for f in found for r in resistances(f, f.main).values())
    return withheld / (len(found) * len(resistible())) if found else 0.0


def missile_rate(kind: str = None) -> float:
    """Focus hits a second the missiles of a focus `kind` (the Mage's) deal while they fire: its volley over its cycle."""
    w = P.WEAPONS[kind or P.CLASSES["mage"]["weapon"]]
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
    What keeping the monster the missiles strike Vulnerable for `seconds` (a mark, a freeze, a stagger) is worth in
    focus hits: every hit on it lands VULNERABLE `damage` times harder, and the missiles fire at it VULNERABLE `follow`
    of the time. It does not grow with the pack, as they strike one monster at a time.
    """
    return (P.VULNERABLE["damage"] - 1) * seconds * P.VULNERABLE["follow"] * missile_rate()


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
    return carry_seconds(distance) + distance / (speed or monster_speed())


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
def heal_worth(level: int) -> float:
    """
    What restoring one focus hit of health is worth in focus hits, where a focus of tier `level` is first worn: the
    monster-seconds of attacks it undoes (the health over a standard monster's damage a second on the expected Mage,
    `model.monster_dps`) at `stall_worth`, as crowd control is priced. A drain's heal is priced so, unmeasured.
    """
    import model as M
    depth = M.tier_depth(level)
    m = M.monster("standard", depth)
    seconds = _focus(level) / M.monster_dps(m, M.hero("mage", depth), P.SKILL[P.REFERENCE_SKILL])
    return seconds * stall_worth(P.MAGIC["pack"])


def soak_worth(level: int) -> float:
    """
    What a ward's soak of one focus hit is worth in focus hits, where a focus of tier `level` is first worn: MAGIC
    `soak` (its step for the tier) times the health it keeps (`heal_worth`).
    """
    soak = P.MAGIC["soak"]
    return soak[min(level, len(soak)) - 1] * heal_worth(level)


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


def monster_speed() -> float:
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
    steps, levels = rules["steps"] | base.get("steps", {}), range(1, s.levels + 1)
    notes = [f"its {e.kind} entry has no price in the model" for e in s.entries if e.kind not in PRICED]
    out: dict[str, list] = {}
    span = base.get("radius") or (rules["reach"] if s.values.get("RadiusByLevel") else None)
    if span:
        out["RadiusByLevel"] = R.Floats(step(_lerp(span, level, s.levels), steps["RadiusByLevel"]) for level in levels)
    if "zone_radius" in base:
        out["ZoneRadiusByLevel"] = R.Floats(
            step(_lerp(base["zone_radius"], level, s.levels), steps["ZoneRadiusByLevel"]) for level in levels)
    if "zone_duration" in base:
        out["ZoneDurationByLevel"] = R.Floats(
            step(base["zone_duration"] * (1 + rules["dose"] * (level - 1)), steps["ZoneDurationByLevel"]) for level in levels)
    if "density" in base:
        out["ShardsPerSecondByLevel"] = R.Floats(round(base["density"] * r * r) for r in out["RadiusByLevel"])
    doses = {key: [step(first * (1 + rules["dose"] * (level - 1)), steps[key]) for level in levels]
             for key, first in base.get("dose", {}).items()}
    hit = "CapacityScaleByLevel" if s.kind == "MagicGuardDefinition" else "DamageScaleByLevel"
    count_spec = base.get("count")
    count_key = count_spec[0] if count_spec else None
    count = count_spec[1] if count_spec else 0
    max_count = count_spec[2] if count_spec and len(count_spec) > 2 else None
    share = base.get("share", 1.0)
    share = share if isinstance(share, tuple) else (share,)
    band = base.get("band")
    series = {key: [] for key in [hit, *doses, *([count_key] if count_key else [])]}

    def band_cap(level: int) -> float:
        if not band:
            return cap_worth(level)
        curve = P.MAGIC["bands"][band]
        cap = curve[min(level, len(curve)) - 1] * _pool(level) * P.MAGIC["budget"]
        if band == "signature" and level == 1:
            cap = min(cap, P.MAGIC["signature_tier1_mana"] * P.MAGIC["budget"])
        return cap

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
        level_cap = band_cap(level)
        target = share[min(level, len(share)) - 1] * level_cap
        # No hit is smaller than the level before's, and none below one step, as a definition rejects a zero hit; a
        # ward's capacity only keeps the damage it absorbed.
        floor = series[hit][-1] if series[hit] else steps[hit]
        if s.kind == "MagicGuardDefinition" and level > 1:
            floor *= _focus(level - 1) / _focus(level)
        if level == 1:
            counts = [count]
        elif count_key:
            prev_n = series[count_key][-1]
            counts = [prev_n + 1, prev_n] if (max_count is None or prev_n < max_count) else [prev_n]
        else:
            counts = [0]
        for n in counts:
            dose = 1.0
            unit = trial(level, n, dose, 1.0)
            per = unit.damage(level, pack)
            rest = lambda d: (lambda t: t.control(level, pack) + t.mark(level, pack))(trial(level, n, d, 0.0))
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
        scale = max(floor, step(scale, steps[hit], down=True))
        done = trial(level, n, dose, scale)
        for key in series:
            series[key].append(done.values[key][level - 1])
        worth = done.value(level, pack)
        if worth > level_cap * 1.005:
            notes.append(f"level {level} is worth {worth / level_cap:.0%} of the cap, as its hit may not shrink")
        if not s.defense and done.damage(level, pack) < rules["damage"] * worth * 0.98:  # past rounding
            notes.append(f"level {level}: damage is {done.damage(level, pack) / worth:.0%} of its worth")
    for key, values in series.items():
        unit = steps.get(key)
        out[key] = R.Floats(step(v, unit) for v in values) if unit else [int(v) for v in values]
    return out, notes


def _lerp(span: tuple, level: int, levels: int) -> float:
    first, last = span
    return first + (last - first) * (level - 1) / max(1, levels - 1)


def step(value: float, unit: float, down: bool = False) -> float:
    """`value` rounded to whole `unit`s (`down`: never up)."""
    units = math.floor(value / unit + 1e-6) if down else round(value / unit)
    return round(units * unit, 4)


# The properties the model reads, from a definition or, for a key its delivery declares, the delivery.
_KEYS = ("TargetsByLevel", "DamageScaleByLevel", "WavesByLevel", "HitRadius", "SplashOnImpact", "SplashDamageScale",
         "StrikeRadius", "ScatterSpacing", "RelaysThroughCaster", "RadiusByLevel", "ShardsPerSecondByLevel",
         "ShardHitRadius", "RepelSeconds", "RepelPush", "CapacityScaleByLevel", "ReflectionByLevel", "BeamsByLevel",
         "CountByLevel", "Duration", "TickInterval", "LifeStealFraction")


def entries(f: R.TextResource, section: R.Section) -> tuple[Entry, ...]:
    """The effect list (`Effects`) a definition or bolt authors, as the model prices it (Entry)."""
    found = []
    for ref in f.get(section, "Effects") or []:
        ef, es = f.follow(ref)
        cls = ef.class_of(es)
        kind = cls
        if cls == "StateEffect":
            kind = STATE_KINDS.get(R.csharp_enum("ActorState")[ef.get(es, "State")], cls)
        elif cls == "HealthOverTime" and ef.get(es, "HitShare", 0.0) > 0:
            kind = "burn"
        elif cls in ("PushEffect", "StaggerEffect"):
            kind = cls.removesuffix("Effect").lower()
        amount = ef.get(es, AMOUNTS[cls], 0.0) if cls in AMOUNTS else 0.0
        found.append(Entry(kind=kind, chance=ef.get(es, "Chance", 1.0), amount=amount,
                           ladder=tuple(ef.get(es, "AmountByLevel") or ()), hit_share=ef.get(es, "HitShare", 0.0),
                           file=ef, section=es))
    return tuple(found)


def _timeline_duration(scene: R.TextResource) -> float:
    """Seconds the visual's timeline runs (`VisualEffectTimeline.Duration`), 0 without one."""
    timeline = next((s for s in scene.sections if s.kind == "node" and s.attrs.get("name") == "Timeline"), None)
    return scene.get(timeline, "Duration", 0.0) if timeline else 0.0


def _read_standing_ground(pf: R.TextResource, ps: R.Section, values: dict, delivered: dict):
    """Merge a StandingGroundProfile into spell values using non-colliding keys and track writable series."""
    values["HasGround"] = True
    values["ZoneShape"] = pf.get(ps, "Shape", 0)
    values["ZoneRadiusByLevel"] = pf.get(ps, "RadiusByLevel")
    values["ZoneDurationByLevel"] = pf.get(ps, "DurationByLevel")
    values["WidthByLevel"] = pf.get(ps, "WidthByLevel")
    values["ZoneDepth"] = pf.get(ps, "Depth", 1.25)
    values["ZoneTickInterval"] = pf.get(ps, "TickInterval", 0.5)
    values["ContactDamageShare"] = pf.get(ps, "ContactDamageShare", 1.0)
    values["AppliesStatusOnly"] = bool(pf.get(ps, "AppliesStatusOnly", False))
    values["HoldWhileInside"] = bool(pf.get(ps, "HoldWhileInside", False))
    values["GroundBorne"] = bool(pf.get(ps, "GroundBorne", True))
    values["ExcludeVulnerableMark"] = bool(pf.get(ps, "ExcludeVulnerableMark", False))
    values["ZoneMaxPerCast"] = int(pf.get(ps, "MaxPerCast", 1) or 1)
    for out_key, prop in (("ZoneRadiusByLevel", "RadiusByLevel"), ("ZoneDurationByLevel", "DurationByLevel"),
                          ("WidthByLevel", "WidthByLevel")):
        delivered[out_key] = (pf, ps, prop)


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
        values = {key: df.get(ds, key) for key in _KEYS}
        # A spell with a node of its own sets its life in its definition; the others run as long as their visual.
        duration = values["Duration"] if values["Duration"] is not None else \
            _timeline_duration(R.load(R.res_path(scene.ext_path(visual.id)))) if visual is not None else 0.0
        values["Delivery"], delivered = None, {}
        if isinstance(ref := df.get(ds, "Delivery"), R.Ref):
            xf, xs = df.follow(ref)
            values["Delivery"] = xf.class_of(xs)
            if values["Delivery"] not in DELIVERIES:
                raise ValueError(f"{path.stem}: the balance model does not price {values['Delivery']}")
            delivered = {key: (xf, xs, key) for key in _KEYS if xf.get(xs, key) is not None}
            values |= {key: xf.get(xs, key) for key in delivered}
            if values["Delivery"] == STANDING_GROUND and isinstance(pref := xf.get(xs, "Profile"), R.Ref):
                _read_standing_ground(*xf.follow(pref), values, delivered)
        if isinstance(gref := df.get(ds, "Ground"), R.Ref):
            _read_standing_ground(*df.follow(gref), values, delivered)
        spells[path.stem] = Spell(name=path.stem, title=f.get(f.main, "DisplayName") or path.stem, kind=df.script_class,
                                  values=values, duration=duration, file=f, section=f.main, combat_file=df, combat=ds,
                                  entries=entries(df, ds), delivered=delivered,
                                  element=R.csharp_enum("DamageElement")[f.get(f.main, "Element") or 0])
    return spells
