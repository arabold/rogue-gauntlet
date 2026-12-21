"""
The game's authored content in balance-model terms: every value the model sets, paired with its target, and where the
content owns a choice (encounter pacing), how far it drifts from the model's plan. `simulate.py audit` reports the pairs
that differ and the drift, and `simulate.py derive` writes the targets. How each kind of content
maps to the model is described under "Game content" in docs/balance-model.md.
"""
from __future__ import annotations

import functools
import re
from collections import Counter, defaultdict
from dataclasses import dataclass, field, replace

import model as M
import params as P
import resources as R
import spells as SP
import world as W

CATEGORIES = ("monsters", "encounters", "weapons", "spells", "armor", "jewelry", "curses", "classes", "supplies",
              "statuses", "traps", "loot")


@dataclass
class Value:
    """One authored value the model sets."""
    item: str
    file: R.TextResource
    section: R.Section
    key: str
    current: float
    target: float
    exact: bool = False  # counts, such as weights and depths, are off by any difference
    omitted_at: float | None = None  # derive removes the property instead of writing this value, its default

    @property
    def off(self) -> float:
        """Relative difference from the target (absolute when the target is zero); the largest one for a list."""
        if isinstance(self.target, R.Raw) or self.exact:
            return 0.0 if self.current == self.target else 1.0
        if isinstance(self.target, list):
            current = self.current if isinstance(self.current, list) else []
            if len(current) != len(self.target):
                return 1.0
            return max((_relative(c, t) for c, t in zip(current, self.target)), default=0.0)
        return _relative(self.current, self.target)

    @property
    def shown(self) -> tuple[str, str]:
        """Current and target value as the audit prints them."""
        def text(value):
            if isinstance(value, R.Raw):
                return value.text if len(value.text) <= 40 else value.text[:37] + "..."
            return f"{len(value)} entries" if isinstance(value, list) else f"{value:g}"
        return text(self.current), text(self.target)

    @property
    def location(self):
        return self.file.path, self.section.start, self.key


@dataclass
class Group:
    """One category of content: the values the model sets, a summary table and notes that need a person."""
    name: str
    headers: list[str] = field(default_factory=list)
    rows: list[list] = field(default_factory=list)
    values: list[Value] = field(default_factory=list)
    notes: list[str] = field(default_factory=list)

    def add(self, item: str, file: R.TextResource, section: R.Section, key: str, target, exact: bool = False,
            omitted_at: float | None = None):
        if isinstance(target, R.Raw):
            self.values.append(Value(item, file, section, key, R.Raw(file.raw(section, key) or ""), target))
            return
        current = file.get(section, key)
        current = current if isinstance(current, list) else float(current or 0)
        self.values.append(Value(item, file, section, key, current, target, exact, omitted_at))

    def note(self, text: str):
        if text not in self.notes:
            self.notes.append(text)


def _relative(current: float, target: float) -> float:
    return abs(current) if target == 0 else abs(current - target) / abs(target)


def snap(value: float, unit: float, minimum: float = 0.0) -> float:
    """`value` rounded to whole `unit`s (`spells.step`), at least `minimum`."""
    return max(minimum, SP.step(value, unit))


def _selected(path, match) -> bool:
    return not match or any(m in str(path) for m in match)


def collect(categories=CATEGORIES, match=None) -> list[Group]:
    groups = [{"monsters": monsters, "encounters": encounters, "weapons": weapons, "spells": spells, "armor": armor,
               "jewelry": jewelry,
               "curses": curses, "classes": classes, "supplies": supplies, "statuses": statuses,
               "traps": traps, "loot": loot}[c](match) for c in categories]
    _merge_shared(groups)
    return groups


def _merge_shared(groups):
    """
    A resource shared by several items (a staff's missiles, a combat profile) appears once. When the items want
    different values for it, it keeps its value and gets a note instead.
    """
    targets, seen = {}, set()
    for g in groups:
        for v in g.values:
            targets.setdefault(v.location, set()).add(tuple(v.target) if isinstance(v.target, list) else v.target)  # Raw is hashable
    for g in groups:
        conflicts = {v.location for v in g.values if len(targets[v.location]) > 1}
        for path, _, key in sorted(conflicts):
            g.note(f"{R.to_res(path)} {key}: shared by items with different targets; left alone")
        unique = []
        for v in g.values:
            if v.location not in conflicts and v.location not in seen:
                seen.add(v.location)
                unique.append(v)
        g.values = unique


# --- Monsters -------------------------------------------------------------------------------------

def archetype_names() -> list[str]:
    """`MonsterArchetype`'s members in declaration order, which is how Godot stores them, checked against the model."""
    names = R.csharp_enum("MonsterArchetype")
    missing = [n for n in names[1:] if n.lower() not in P.ARCHETYPES]
    if missing:
        raise SystemExit(f"MonsterArchetype: params.ARCHETYPES has no {', '.join(missing)}")
    return [n.lower() for n in names]


def _archetype(file: R.TextResource, definition: R.Section) -> str:
    """A monster definition's archetype as the model names it; `none` if unset."""
    return archetype_names()[file.get(definition, "Archetype", 0)]


def _definitions(match=None):
    """Every monster definition outside the templates: its file, display name and archetype (`none` if unset)."""
    for path in R.monster_definitions():
        if not _selected(path, match):
            continue
        d = R.load(path)
        yield d, d.get(d.main, "DisplayName") or path.stem, _archetype(d, d.main)


def _damaging_actions(file: R.TextResource, definition: R.Section):
    behavior = file.get(definition, "Behavior")
    if not isinstance(behavior, R.Ref):
        return []
    bf, b = file.follow(behavior)
    combat = bf.get(b, "Combat")
    if not isinstance(combat, R.Ref):
        return []
    cf, c = bf.follow(combat)
    actions = [cf.follow(ref) for ref in cf.get(c, "Actions", [])]
    return [(f, a) for f, a in actions if (f.get(a, "MaxDamage") or 0) > 0]


def _volley(file: R.TextResource, action: R.Section) -> tuple[int, float]:
    """Projectiles per attack and the share of the action's damage each deals."""
    attack = file.get(action, "Attack")
    if not isinstance(attack, R.Ref):
        return 1, 1.0
    af, a = file.follow(attack)
    if not af.get(a, "IsRanged"):
        return 1, 1.0
    return int(af.get(a, "ProjectileCount", 1)), float(af.get(a, "ProjectileDamageScale", 1.0))


def _elemental(file: R.TextResource, action: R.Section) -> bool:
    """Whether the action's attack or spell carries an element, which passes armor."""
    attack = file.get(action, "Attack")
    if isinstance(attack, R.Ref):
        af, a = file.follow(attack)
        return int(af.get(a, "Element", 0) or 0) != 0
    spell = file.get(action, "Spell")
    if isinstance(spell, R.Ref):
        sf, s = file.follow(spell)
        return int(sf.get(s, "Element", 0) or 0) != 0
    return False


# AttackThreatRules.MinimumWindUp (common/combat/DamageContext.cs): seconds from start to contact an attack's threat tier
# needs to stay readable. The game rejects a shorter one, so `derive` never sets a primary attack's wind-up below it.
TIER_WINDUP = dict(normal=0.25, heavy=0.5, unblockable=0.6)


def _minimum_windup(file: R.TextResource, action: R.Section) -> float:
    """The shortest wind-up the action's attack tier allows, plus tracking lead for long aim locks."""
    attack = file.get(action, "Attack")
    if not isinstance(attack, R.Ref):
        return TIER_WINDUP["normal"]
    af, a = file.follow(attack)
    raw = af.get(a, "DefenseTraits")  # a number, or the C# default spelled as flag names
    traits = int(raw) if isinstance(raw, (int, float)) else sum(
        bit for name, bit in (("Dodgeable", 1), ("Guardable", 2), ("Parryable", 4), ("BreaksGuard", 8)) if name in str(raw))
    if traits & (2 | 4) == 0:
        tier_windup = TIER_WINDUP["unblockable"]
    else:
        tier_windup = TIER_WINDUP["heavy"] if traits & 8 else TIER_WINDUP["normal"]
    aim_lock = float(af.get(a, "ProjectileAimLockDuration", 0) or 0)
    return max(tier_windup, aim_lock + 0.5) if aim_lock >= 0.5 else tier_windup


THREAT_PROFILE = "res://scenes/levels/encounters/threat_profile.tres"


def _threat_profile(g: Group, match):
    """The constants the game turns threat levels into XP, floor budgets and horde caps with."""
    f = R.load(THREAT_PROFILE)
    if not _selected(f.path, match):
        return
    s = f.main
    first, last = P.FLOOR["budget"]
    for key, value in {"StandardXp": P.XP["standard_xp"], "XpGrowth": P.XP["growth"],
                       "GatekeeperXpMultiplier": P.XP["boss_multiplier"], "CostGrowth": round(M.cost_growth(), 4),
                       "FirstFloorBudget": first, "LastFloorBudget": last, "LastDepth": P.DEPTHS,
                       "GatekeeperFloorShare": P.FLOOR["boss_budget_share"], "MaximumMonsters": P.FLOOR["max_monsters"],
                       "SlotShare": P.FLOOR["slot_share"], "MaximumAliveMonsters": P.FLOOR["max_alive"]}.items():
        g.add("Threat profile", f, s, key, value)


def monster_archetypes() -> dict[str, str]:
    """Each monster's archetype by display name, as traces name monsters."""
    return {name: archetype for _, name, archetype in _definitions() if archetype != "none"}


def monsters(match=None) -> Group:
    g = Group("Monsters", headers=["monster", "archetype", "sized for depth", "threat stored", "threat now",
                                   "threat derived", "XP derived"])
    _threat_profile(g, match)
    for d, name, archetype in _definitions(match):
        s = d.main
        if archetype == "none":
            g.note(f"{name}: no archetype; choose one and a balance depth in its definition")
            continue
        depth = float(d.get(s, "BalanceDepth", 1.0))
        attacks = _damaging_actions(d, s)
        if not attacks:
            g.note(f"{name}: no damaging action in its combat profile")
            continue

        pf, primary = attacks[0]
        target = replace(M.monster(archetype, depth), elemental=_elemental(pf, primary))
        darts, dart_scale = _volley(pf, primary)
        lo, hi = M.spread_range(target.hit / darts / dart_scale, P.STANDARD["spread"])
        lo, hi = snap(lo, 0.5, 0.5), snap(hi, 0.5, 0.5)
        cooldown = snap(target.cycle, 0.05)
        duration = pf.get(primary, "Duration")
        share = _contact_share(d, pf.get(primary, "Style"))
        windup_now = windup = target.windup
        if share:
            # The clip plays over Duration, so its contact lands at the archetype's wind-up, or the attack tier's minimum
            # when that is longer; within 0.02 s of the authored Duration the authored timing stands. Threat prices the
            # wind-up the monster ends up with, since quick tells are avoided less (REACTION).
            windup_now = duration * share
            windup = max(target.windup, _minimum_windup(pf, primary))
            if abs(windup / share - duration) > 0.02:
                duration = round(windup / share, 2)
            windup = duration * share
            g.add(f"{name}: {pf.get(primary, 'resource_name') or primary.id}", pf, primary, "Duration", duration)
        else:
            g.note(f"{name}: no attack animation binding for style {pf.get(primary, 'Style')!r}; wind-up not derived")
        # A monster moves at its authored share of the archetype's pace, and that speed sets its footwork and threat.
        speed = round(target.speed * float(d.get(s, "SpeedScale", 1.0)), 1)
        derived = replace(target, hp=float(max(1, round(target.hp))), armor=snap(target.armor, 0.5),
                          hit=(lo + hi) / 2 * dart_scale * darts, cycle=max(cooldown, duration),
                          speed=speed, darts=darts, windup=windup)
        old_lo, old_hi, old_cooldown = pf.get(primary, "MinDamage"), pf.get(primary, "MaxDamage"), pf.get(primary, "Cooldown")
        now = replace(target, hp=d.get(s, "MaxHealth"), armor=d.get(s, "Armor"),
                      hit=(old_lo + old_hi) / 2 * dart_scale * darts, cycle=max(old_cooldown, pf.get(primary, "Duration")),
                      speed=d.get(s, "MoveSpeed"), darts=darts, windup=windup_now)
        threat = M.threat_level(derived)

        g.add(name, d, s, "MaxHealth", derived.hp)
        g.add(name, d, s, "Armor", derived.armor)
        g.add(name, d, s, "MoveSpeed", derived.speed)
        g.add(name, d, s, "ThreatLevel", round(threat, 2))
        damage_scale = (lo + hi) / (old_lo + old_hi)
        g.add(f"{name}: {pf.get(primary, 'resource_name') or primary.id}", pf, primary, "Cooldown", cooldown)
        for f, a in attacks:
            # Signature attacks keep their authored cooldowns, which set how often they come around.
            label = f"{name}: {f.get(a, 'resource_name') or a.id}"
            new_lo, new_hi = (lo, hi) if a is primary else (snap(f.get(a, "MinDamage") * damage_scale, 0.5),
                                                              snap(f.get(a, "MaxDamage") * damage_scale, 0.5, 0.5))
            g.add(label, f, a, "MinDamage", new_lo)
            g.add(label, f, a, "MaxDamage", new_hi)
            attack = f.get(a, "Attack")
            if isinstance(attack, R.Ref):
                g.add(label, *f.follow(attack), "Commit", P.POISE["commit"])
        _poise(g, d, name, archetype)
        radius, typical = _body_radius(d), P.ARCHETYPES[archetype]["radius"]
        if radius is not None and abs(radius - typical) > P.RADIUS_TOLERANCE:
            g.note(f"{name}: a {radius:.2f} m body, where spells are priced on a {typical:.2f} m {archetype}")
        g.rows.append([name, archetype, f"{depth:g}", f"{d.get(s, 'ThreatLevel', 1.0):.1f}",
                       f"{M.threat_level(now):.1f}", f"{threat:.1f}",
                       f"{M.xp_reward(derived):.0f}"])
    return g


def _poise_definitions(definition: R.TextResource):
    """The poise definitions of the scenes whose root saves `definition`."""
    return [f for f in _scene_resources().get(definition.path, []) if f.script_class == "PoiseDefinition"]


def _contact_share(definition: R.TextResource, style: str) -> float | None:
    """The share of its clip at which an attack of `style` makes contact, from the monster's attack animation profile."""
    for f in _scene_resources().get(definition.path, []):
        if f.script_class == "AttackAnimationProfile":
            for ref in f.get(f.main, "Bindings", []):
                bf, b = f.follow(ref)
                if bf.get(b, "Style") == style:
                    return bf.get(b, "ContactStart")
    return None


@functools.cache
def _monster_scenes() -> dict:
    """Each monster definition's path, with the scenes whose root saves it in path order (templates aside)."""
    index = defaultdict(list)
    for scene in sorted(R.ROOT.glob("scenes/enemies/*/*.tscn")):
        found = None if "templates" in scene.parts else R.definition_of(scene)
        if found is not None:
            index[found[0].path].append(scene)
    return index


@functools.cache
def _scene_resources() -> dict:
    """Each monster definition's path, with the resource files its scenes reference."""
    return {path: [f for scene in scenes for f in _resources(scene)] for path, scenes in _monster_scenes().items()}


def _inheritance(scene) -> list[R.TextResource]:
    """A scene and the scenes it inherits from, most derived first."""
    chain = [R.load(scene)]
    while (base := re.search(r'ExtResource\("([^"]+)"\)', chain[-1].root.attrs.get("instance", ""))) \
            and (path := chain[-1].ext_path(base.group(1))).endswith(".tscn"):
        chain.append(R.load(path))
    return chain


_SHAPES = ("CapsuleShape3D", "CylinderShape3D", "SphereShape3D")


def _body_radius(definition: R.TextResource) -> float | None:
    """EnemyBase.BodyRadius of the scene whose root saves `definition`: its BodyShape's capsule, cylinder or sphere
    radius times the node's horizontal scale, or DefaultBodyRadius. None when no scene saves it."""
    scenes = _monster_scenes().get(definition.path)
    if not scenes:
        return None
    chain = _inheritance(scenes[0])
    raw = next((f.raw(f.root, "BodyShape") for f in chain if f.raw(f.root, "BodyShape")), None)
    path = re.fullmatch(r'NodePath\("([^"]*)"\)', raw or "")
    if not path:
        return 0.5
    parent, _, name = path.group(1).rpartition("/")
    nodes = [(f, s) for f in chain for s in f.sections if s.kind == "node"
             and s.attrs.get("name") == name and s.attrs.get("parent") == (parent or ".")]
    shape = next(((f, f.raw(s, "shape")) for f, s in nodes if f.raw(s, "shape")), None)
    if shape is None:
        return 0.5
    sf, section = shape[0].follow(R.parse_value(shape[1]))
    if section.attrs.get("type") not in _SHAPES:
        return 0.5
    radius = float(sf.raw(section, "radius") or 0.5)
    transform = next((f.raw(s, "transform") for f, s in nodes if f.raw(s, "transform")), None)
    if transform:
        m = [float(v) for v in transform[transform.index("(") + 1:-1].split(",")]
        radius *= max(sum(v * v for v in m[0:3]) ** 0.5, sum(v * v for v in m[6:9]) ** 0.5)
    return radius


def _resources(scene) -> list:
    """The resource files a monster scene references, with those of the monster scene it inherits from: the giant
    spider and the sewer rat keep their base's animation and combat resources."""
    f = R.load(scene)
    found = [R.load(s.attrs["path"]) for s in f.sections
             if s.kind == "ext_resource" and s.attrs.get("path", "").endswith(".tres")]
    base = re.search(r'ExtResource\("([^"]+)"\)', f.root.attrs.get("instance", ""))
    if base and (path := f.ext_path(base.group(1))).endswith(".tscn") and R.definition_of(path) is not None:
        found += _resources(path)
    return found


def _poise(g: Group, definition: R.TextResource, name: str, archetype: str):
    """A monster's poise meter from its archetype, growing after each break."""
    poise = M.monster_poise(archetype)
    for pf in _poise_definitions(definition):
        if not poise:
            g.note(f"{name}: the model gives {archetype}s no poise, but {R.to_res(pf.path)} gives it some")
            continue
        g.add(f"{name}: poise", pf, pf.main, "MaxPoise", poise)
        g.add(f"{name}: poise", pf, pf.main, "BreakGrowth", P.POISE["growth"])
        g.add(f"{name}: poise", pf, pf.main, "BreakMemory", P.POISE["memory"])


# --- Encounters -----------------------------------------------------------------------------------

ENCOUNTER_CATALOG = "res://scenes/levels/encounters/encounter_catalog.tres"


def _placements():
    """Every pack placement in the encounter catalog by the realm tag it requires: (pack file, placement section, members)."""
    catalog = R.load(ENCOUNTER_CATALOG)
    placed = defaultdict(list)
    for ref in catalog.get(catalog.main, "Packs", []):
        pf, ps = catalog.follow(ref)
        members = pf.get(ps, "Members", [])
        for placement in pf.get(ps, "Placements", []):
            lf, ls = pf.follow(placement)
            for tag in lf.get(ls, "Requires", []):
                tf, ts = lf.follow(tag)
                if int(tf.get(ts, "Kind", 0)) == 1:  # WorldTagKind.Realm
                    placed[tf.get(ts, "Id")].append((pf, ls, members))
    return placed


def _escort(scene: str) -> list[str]:
    """The monster scenes that spawn around the monster in `scene` (its definition's `Escort`)."""
    found = R.definition_of(scene)
    return list(found[0].get(found[1], "Escort", []) or []) if found else []


def _party(scenes) -> list[str]:
    """A pack's member scenes, each followed by its escort, as the game spawns them; an escort's own escort is ignored."""
    return [path for scene in scenes for path in [scene, *_escort(scene)]]


def _member(scene: str) -> tuple[str, str]:
    """A pack member's name and archetype."""
    found = R.definition_of(scene)
    if found is None:
        return R.load(scene).path.stem, "none"
    df, d = found
    return df.get(d, "DisplayName") or df.path.stem, _archetype(df, d)


def _authored_for(realm: str, scene: str, depth: float) -> str | None:
    """A note when the monster in `scene` is not authored (`BalanceDepth`) for the depth the model plans for it."""
    found = R.definition_of(scene)
    if found is None:
        return None
    df, d = found
    authored = float(df.get(d, "BalanceDepth", 1.0))
    if abs(authored - depth) > 1e-6:
        name = df.get(d, "DisplayName") or df.path.stem
        return f"{realm}: {name} is authored for depth {authored:g}; the model plans its realm's monsters for {depth:g}"
    return None


def _placement_weight(file: R.TextResource, section: R.Section, floor: int, floors: int) -> float:
    """
    A pack placement's draw weight on its realm's `floor` (`PlacementProfile`): its `Weight` from `FirstFloor` to
    `LastFloor`, then over `FadeFloors` floors falling in even steps toward its `AfterwardsWeight` share, which it keeps
    below; times its `RunChance`, the share of runs that hold it.
    """
    first, last = int(file.get(section, "FirstFloor", 1)), int(file.get(section, "LastFloor", 0)) or floors
    if floor < first:
        return 0.0
    weight = float(file.get(section, "Weight", 1.0)) * float(file.get(section, "RunChance", 1.0))
    if floor <= last:
        return weight
    after, fade, k = float(file.get(section, "AfterwardsWeight", 0.0)), int(file.get(section, "FadeFloors", 0)), floor - last - 1
    return weight * (after + (1 - after) * (fade - k) / (fade + 1) if k < fade else after)


def _mix(weighted) -> dict[str, float]:
    """Each archetype's share of the monsters a floor draws, from one (weight, archetypes) pair per pack."""
    counts = Counter()
    for weight, archetypes in weighted:
        for archetype in archetypes if weight > 0 else []:
            counts[archetype] += weight
    total = sum(counts.values())
    return {archetype: n / total for archetype, n in counts.items()} if total else {}


def _shown_mix(mix: dict[str, float]) -> str:
    return ", ".join(f"{archetype} {share:.0%}" for archetype, share in sorted(mix.items(), key=lambda item: -item[1]))


def encounters(match=None) -> Group:
    """
    Each realm's floors as the encounter catalog stages them, against the model's packs (`params.PACKS`). The catalog
    owns pacing: each pack's placements (`MonsterPack.Placements`) set its weight, window, fade and afterwards share, and
    the pack its residence. The model keeps costs, budgets and XP, which it plans from its own packs. So the audit sets
    no values and `derive` leaves the packs alone: floor by floor, it compares the archetype mix the realm's own
    placements draw (weight times members, escorts included) with the mix of the model's eligible packs, and notes the
    floors where an archetype's share drifts by more than AUDIT_TOLERANCE. Packs returning from earlier realms are capped
    (`EncounterCatalog.ReturningShare`) and left out, as the model leaves them out; residents count at their weight,
    though they fill their lairs first. A realm's monsters must be authored for its middle floor, and its gatekeeper
    (`Realm.Encounters`) for its last, with the escort `params.GATEKEEPER_ESCORTS` plans.
    """
    g = Group("Encounters", headers=["realm", "depth", "catalog draws", "model draws", "drift"])
    placed = _placements()
    if (floors := [realm["last"] - realm["first"] + 1 for realm in W.realms()]) != P.REALMS:
        g.note(f"the atlas's realms have {floors} floors; params.REALMS plans {P.REALMS}")
    for number, realm in enumerate(W.realms(), 1):
        name, first, last = realm["id"], realm["first"], realm["last"]
        selected = _selected(realm["file"].path, match)
        entries = [entry for entry in placed[realm["tag"]] if selected or _selected(entry[0].path, match)]
        if not selected and not entries:
            continue
        if not placed[realm["tag"]]:
            g.note(f"{name}: no pack is placed here; its floors use the development fallback")
            continue
        scenes = sorted({path for _, _, members in entries for path in members})
        notes = [_authored_for(name, path, M.authored_depth(first)) for path in scenes]
        if scene := W.gatekeeper_scene(number):
            notes.append(_authored_for(name, scene, last))
            escort = sorted(_member(path)[1] for path in _escort(scene))
            if escort != sorted(planned := P.GATEKEEPER_ESCORTS.get(number, [])):
                notes.append(f"{name}: its gatekeeper's escort ({', '.join(escort) or 'none'}) is not the model's "
                             f"({', '.join(planned) or 'none'}); change its Escort or params.GATEKEEPER_ESCORTS")
        for note in filter(None, notes):
            g.note(note)
        parties = [(pf, ls, [_member(path)[1] for path in _party(paths)]) for pf, ls, paths in entries]
        drifting = []
        for depth in range(first, last + 1):
            floor = depth - first + 1
            catalog = _mix((_placement_weight(pf, ls, floor, last - first + 1), archetypes) for pf, ls, archetypes in parties)
            model = _mix((p["weight"], M.party(p)) for p in M.eligible_packs(depth))
            drift, archetype = max(((abs(catalog.get(a, 0) - model.get(a, 0)), a) for a in {*catalog, *model}), default=(0.0, ""))
            g.rows.append([name, depth, _shown_mix(catalog), _shown_mix(model), f"{drift:.0%} {archetype}"])
            if drift > P.AUDIT_TOLERANCE:
                drifting.append(f"{floor} ({drift:.0%} {archetype})")
        if drifting:
            g.note(f"{name}: its mix drifts from the model's on floor{'s' if len(drifting) > 1 else ''} "
                   f"{', '.join(drifting)}; tune the placements, or params.PACKS so the model's costs and XP plan them")
    return g


# --- Weapons --------------------------------------------------------------------------------------

STYLE_KINDS = {"sword.1h": "sword_1h", "sword.2h": "sword_2h", "axe.1h": "axe_1h", "axe.2h": "axe_2h",
               "blunt.1h": "blunt_1h", "blunt.2h": "blunt_2h", "spear.2h": "spear_2h", "dagger.1h": "dagger",
               "crossbow": "crossbow"}
WEAPON_CLASSES = ("Weapon", "RangedWeapon", "MagicStaff")


def weapon_kind(file: R.TextResource, section: R.Section) -> str | None:
    if file.script_class == "MagicStaff":
        return "staff" if file.get(section, "IsTwoHanded") else "wand"
    style = file.get(section, "AttackStyle") or ""
    return next((kind for prefix, kind in STYLE_KINDS.items() if style.startswith(prefix)), None)


def weapon_base(file: R.TextResource) -> str:
    """A weapon's or armor piece's base: its file stem without a tier variant's `_t<tier>` suffix, which names its grade (GRADES)."""
    return re.sub(r"_t\d$", "", file.path.stem)


def grade(file: R.TextResource) -> tuple[float, float]:
    """(speed, power) of a weapon's base (params.GRADES), 1 where none is set."""
    g = P.GRADES.get(weapon_base(file), {})
    return g.get("speed", 1.0), g.get("power", 1.0)


def _is_wooden(file: R.TextResource, section: R.Section) -> bool:
    """Whether a weapon rolls on the wooden weapon table."""
    table = file.get(section, "RollTable")
    return isinstance(table, R.Ref) and table.kind == "ExtResource" and file.ext_path(table.id).endswith("/wooden_weapon.tres")


def combo_scales(file: R.TextResource, section: R.Section) -> tuple[float, float]:
    """Average damage and duration scale over a combo's steps; (1, 1) without a combo."""
    combo = file.get(section, "PrimaryCombo")
    if not isinstance(combo, R.Ref):
        return 1.0, 1.0
    cf, c = file.follow(combo)
    steps = [cf.follow(ref) for ref in cf.get(c, "Steps", [])]
    if not steps:
        return 1.0, 1.0
    return (sum(f.get(s, "DamageScale", 1.0) for f, s in steps) / len(steps),
            sum(f.get(s, "DurationScale", 1.0) for f, s in steps) / len(steps))


def _missiles(file: R.TextResource, section: R.Section):
    """The attack definitions of a staff's missile set."""
    missiles = file.get(section, "Missiles")
    if not isinstance(missiles, R.Ref):
        return []
    mf, m = file.follow(missiles)
    out = []
    for key in m.props:
        ref = mf.get(m, key)
        if isinstance(ref, R.Ref) and ref.kind == "ExtResource" and mf.ext_path(ref.id).endswith(".tres"):
            af, a = mf.follow(ref)
            if af.script_class == "AttackDefinition":
                out.append((af, a))
    return out


REQUIREMENT_KEYS = {"STR": "RequiredStrength", "DEX": "RequiredDexterity", "INT": "RequiredIntelligence"}


def _add_requirements(g: Group, label: str, f: R.TextResource, s: R.Section, needs: dict[str, int]):
    """Writes what an item asks per attribute (REQUIREMENTS), leaving out what it does not ask."""
    for attr, key in REQUIREMENT_KEYS.items():
        g.add(label, f, s, key, needs.get(attr, 0), exact=True, omitted_at=0)


def _add_material_element(g: Group, label: str, f: R.TextResource, s: R.Section, tier: int, table: dict,
                          element_key: str, amount_key: str):
    """Writes the element a base's material carries (`table["bases"]`) and its `base_per_tier` for each tier above the first."""
    if element := table["bases"].get(weapon_base(f)):
        g.add(label, f, s, element_key, R.csharp_enum("DamageElement").index(element))
        g.add(label, f, s, amount_key, round(table["base_per_tier"] * (tier - 1), 2))


def item_family(f: R.TextResource, s: R.Section) -> tuple[str, str, float] | None:
    """(kit, requirement family, power) of a weapon, armor piece or shield, the kit being its kind, weight or "shield"."""
    tier = int(f.get(s, "Tier", 1))
    if f.script_class in WEAPON_CLASSES and (kind := weapon_kind(f, s)):
        return kind, M.weapon_family(kind, weapon_base(f)), grade(f)[1]
    if f.script_class == "Armor" and (slot := SLOT_FLAGS.get(f.get(s, "ValidSlots", 0))):
        kit = "shield" if slot == "shield" else _weight(f, s)
        return kit, *M.armor_grade(weapon_base(f), kit, tier)
    return None


def item_needs(f: R.TextResource, s: R.Section) -> dict[str, int]:
    """What a weapon, armor piece or shield asks per attribute (REQUIREMENTS); nothing for other items."""
    graded = item_family(f, s)
    return M.requirements(graded[1], int(f.get(s, "Tier", 1)), graded[2]) if graded else {}


@functools.cache
def _armor_bases() -> frozenset[str]:
    return frozenset(re.sub(r"_t\d$", "", path.stem) for path in R.ROOT.glob("scenes/items/armor/**/*.tres"))


@functools.cache
def gear_by_kit() -> dict[tuple[str, int], list[tuple[str, dict[str, int]]]]:
    """Every weapon, armor piece and shield by (kit, tier), as (name, what it asks)."""
    found = {}
    for path in sorted(R.ROOT.glob("scenes/items/weapons/**/*.tres")) + sorted(R.ROOT.glob("scenes/items/armor/**/*.tres")):
        f = R.load(path)
        if graded := item_family(f, f.main):
            found.setdefault((graded[0], int(f.get(f.main, "Tier", 1))), []).append(
                (f.get(f.main, "Name") or path.stem, item_needs(f, f.main)))
    return found


def _own_gear_gaps(name: str, cls: dict) -> list[str]:
    """
    The tiers at which class `name` finds none of its own kit's bases it handles on arriving without a ring of its
    attribute: its weapon, opener, armor weight and shield (REQUIREMENTS: every class keeps its own gear).
    """
    families = P.REQUIREMENTS["families"]
    kits = [cls["weapon"], cls.get("opener"), cls["armor"], "shield" if cls.get("offhand") == "shield" else None]
    gaps = []
    for kit in filter(None, kits):
        # A weapon counts beside the kinds asking alike (two-handed swords, axes, mauls and spears).
        alike = [k for k in P.WEAPONS if families.get(k) == families[kit]] if kit in P.WEAPONS else [kit]
        for tier, (first, _) in enumerate(W.tier_bands(), 1):
            bases = [b for k in alike for b in gear_by_kit().get((k, tier), [])]
            if bases and not any(M.meets(name, needs, first, ring=False) for _, needs in bases):
                gaps.append(f"{kit} T{tier} (least {min(bases, key=lambda b: sum(b[1].values()))[1]})")
    return gaps


def _shown_needs(needs: dict[str, int]) -> str:
    return " ".join(f"{attr} {value}" for attr, value in needs.items())


def weapons(match=None) -> Group:
    """
    Each weapon's damage range and timing: its kind's at its tier's curve, through its base's grade (GRADES), which
    trades hit size for speed at the same damage a second.
    """
    g = Group("Weapons", headers=["weapon", "kind", "tier", "grade", "damage", "derived", "seconds", "derived", "requires"])
    bases = set()
    for path in sorted(R.ROOT.glob("scenes/items/weapons/**/*.tres")):
        if not _selected(path, match):
            continue
        f = R.load(path)
        s = f.main
        if f.script_class not in WEAPON_CLASSES:
            continue
        name = f.get(s, "Name") or path.stem
        kind = weapon_kind(f, s)
        if kind is None:
            g.note(f"{name}: attack style {f.get(s, 'AttackStyle')!r} matches no weapon kind in params.WEAPONS")
            continue
        tier, w = int(f.get(s, "Tier", 1)), P.WEAPONS[kind]
        bases.add(weapon_base(f))
        speed, power = grade(f)
        damage_scale, duration_scale = combo_scales(f, s)
        material = P.GEAR["wooden"] if _is_wooden(f, s) and not w.get("ranged") else 1.0
        per_hit = material * power / speed  # a graded base's hit at the same damage a second, times its power
        mean = M.reference_weapon_hit(M.tier_depth(tier)) * w["hit"] * per_hit / damage_scale
        lo, hi = (snap(x, 1, 1) for x in M.spread_range(mean, M.weapon_spread(kind)))  # whole points, as players read them
        # A weapon that holds its aim refires before its shot ends and skips its raise (the delay) between shots.
        refire = w.get("refire")
        fixed = 0.0 if refire else f.get(s, "Delay", 0.0)
        cycle = w["cycle"] / speed
        perform = round((cycle - fixed) / (refire or 1.0) / duration_scale, 2)
        label = f"{name} (T{tier})"
        needs = M.requirements(M.weapon_family(kind, weapon_base(f)), tier, power)
        _add_requirements(g, label, f, s, needs)
        _add_material_element(g, label, f, s, tier, P.WEAPON_ELEMENTS, "InnateElement", "BaseElementalDamage")
        g.add(label, f, s, "DamageMin", lo)
        g.add(label, f, s, "DamageMax", hi)
        g.add(label, f, s, "PerformDuration", perform)
        g.add(label, f, s, "PoiseDamage", M.weapon_poise(kind, per_hit))
        g.add(label, f, s, "Knockback", round(P.POISE["knockback"].get(kind, 0.0) * per_hit, 2))
        if not w.get("ranged"):
            # The heavy attack takes HEAVY's `swings` of the base's swings, its delay included.
            heavy = M.heavy_seconds(kind) / speed - f.get(s, "SecondaryDelay", 0.0)
            g.add(label, f, s, "SecondaryPerformDuration", round(heavy, 2))
        for af, a in _missiles(f, s):
            g.add(f"{label}: {af.path.stem}", af, a, "ProjectileDamageScale", w["dart_scale"])
            g.add(f"{label}: {af.path.stem}", af, a, "PoiseDamage", M.weapon_poise(kind))
            g.add(f"{label}: {af.path.stem}", af, a, "Knockback", 0.0)
            g.add(f"{label}: {af.path.stem}", af, a, "ManaOnHit", P.MAGIC["mana_on_hit"])
            if af.get(a, "ProjectileCount", 1) != w["darts"]:
                g.note(f"{af.path.stem}: {af.get(a, 'ProjectileCount', 1)} missiles, the model assumes {w['darts']}")
        if (w["hands"] == 2) != bool(f.get(s, "IsTwoHanded")):
            g.note(f"{name}: IsTwoHanded disagrees with the model's {kind} ({w['hands']} hands)")
        g.rows.append([name, kind, tier, f"{speed:g}x{power:g}" if (speed, power) != (1.0, 1.0) else "",
                       f"{f.get(s, 'DamageMin'):g}-{f.get(s, 'DamageMax'):g}", f"{lo:g}-{hi:g}",
                       f"{fixed + f.get(s, 'PerformDuration') * (refire or 1.0) * duration_scale:.2f}", f"{cycle:.2f}",
                       _shown_needs(needs)])
    for base in sorted((set(P.GRADES) | set(P.RESISTANCE["bases"]) | set(P.WEAPON_ELEMENTS["bases"])) - bases) if match is None else []:
        if base not in _armor_bases():
            g.note(f"params.GRADES, WEAPON_ELEMENTS or RESISTANCE names {base}, which no weapon or armor file is named after")
    return g


# --- Spells ---------------------------------------------------------------------------------------

def spells(match=None) -> Group:
    """
    Each spell's level series, built from its base and the level rules (`spells.derive`), and its mana per level from
    what a cast is worth (spells.py). The worth columns split a cast's worth on the expected pack into damage, effect
    and mark; the lone columns give its worth on one standard monster and on a gatekeeper as a share of that, and the
    notes name every level below MAGIC `lone`.
    """
    g = Group("Spells", headers=["spell", "mana", "derived", "damage", "effect", "mark", "lone standard",
                                 "lone gatekeeper"])
    pack = P.MAGIC["pack"]
    for s in SP.catalog().values():
        if not (_selected(s.file.path, match) or _selected(s.combat_file.path, match)):
            continue
        if s.name not in P.SPELL_LEVELS:
            g.note(f"{s.title}: no base in params.SPELL_LEVELS, so its levels stay as authored")
        else:
            series, notes = SP.derive(s)
            for key, values in series.items():
                if key == SP.EFFECT:  # the dosed entry's own ladder
                    if s.effect is None:
                        g.note(f"{s.title}: params.SPELL_LEVELS doses an effect, but it lists none")
                        continue
                    g.add(s.title, s.effect.file, s.effect.section, "AmountByLevel", values)
                elif key in SP.PRICED and key != "mark":
                    matches = [e for e in (*s.entries, *s.ground_entries) if e.kind == key]
                    if not matches:
                        g.note(f"{s.title}: params.SPELL_LEVELS doses {key}, but it lists none")
                        continue
                    for e in matches:
                        g.add(s.title, e.file, e.section, "AmountByLevel", values)
                else:
                    g.add(s.title, *s.target(key), values)
            for note in notes:
                g.note(f"{s.title} {note}")
            s = replace(s, values=s.values | series)  # priced on the series as written, so one run settles the mana
        levels = range(1, s.levels + 1)
        mana = R.Floats(s.mana(level) for level in levels)
        g.add(s.title, s.file, s.section, "ManaCostByLevel", mana)
        current = s.file.get(s.section, "ManaCostByLevel") or []
        worth = [s.value(level, pack) for level in levels]
        parts = [[part / w for part, w in zip(values, worth)] for values in (
            [s.damage(level, pack) for level in levels], [s.control(level, pack) for level in levels],
            [s.mark(level, pack) for level in levels])]
        lone = {archetype: [s.lone(level, archetype) / w for level, w in zip(levels, worth)]
                for archetype in ("standard", "boss")}
        floor = P.MAGIC["lone"]["aimed" if s.aimed else "area"] if s.aimed or s.kind in SP.AREA_KINDS else None
        if floor is not None:
            for archetype, label in (("standard", "a standard monster"), ("boss", "a gatekeeper")):
                low = [f"{level} ({share:.0%})" for level, share in zip(levels, lone[archetype]) if share < floor]
                if low:
                    g.note(f"{s.title}: on {label} below {floor:.0%} of its pack worth at level {', '.join(low)}")
        g.rows.append([s.title, " ".join(f"{m:g}" for m in current), " ".join(f"{m:g}" for m in mana)]
                      + [" ".join(f"{share:.0%}" for share in part) for part in parts]
                      + [" ".join(f"{share:.0%}" for share in lone[a]) for a in ("standard", "boss")])
    return g


# --- Armor ----------------------------------------------------------------------------------------

SLOT_FLAGS = {1 << 0: "helmet", 1 << 1: "body", 1 << 9: "shield"}  # EquipmentSlot in Inventory.cs


HURTBOX = "res://scenes/components/HurtBoxComponent.cs"


def _weight(file: R.TextResource, section: R.Section) -> str:
    return R.csharp_enum("ArmorWeight")[file.get(section, "Weight")].lower()


def armor(match=None) -> Group:
    """Body armor and helmets by slot, weight and tier; shields by tier. Body armor also gets its weight's speed."""
    g = Group("Armor", headers=["armor", "slot", "weight", "tier", "armor", "derived", "requires"])
    authored = R.script_default(HURTBOX, "MinimumDamage")
    if abs(authored - P.ARMOR["minimum"]) > 1e-6:
        g.note(f"HurtBoxComponent.MinimumDamage is {authored:g}; params.ARMOR['minimum'] is {P.ARMOR['minimum']:g}")
    for path in sorted(R.ROOT.glob("scenes/items/armor/**/*.tres")):
        if not _selected(path, match):
            continue
        f = R.load(path)
        s = f.main
        if f.script_class != "Armor":
            continue
        name = f.get(s, "Name") or path.stem
        slot = SLOT_FLAGS.get(f.get(s, "ValidSlots", 0))
        if slot is None:
            g.note(f"{name}: slot {f.get(s, 'ValidSlots')} has no armor target")
            continue
        tier = int(f.get(s, "Tier", 1))
        weight = "medium" if slot == "shield" else _weight(f, s)
        base = weapon_base(f)
        family, power = M.armor_grade(base, "shield" if slot == "shield" else weight, tier)
        target = max(1, round(M.slot_armor(slot, weight, M.tier_depth(tier), found=False) * power))
        g.add(f"{name} (T{tier})", f, s, "ArmorPoints", target)
        needs = M.requirements(family, tier, power)
        _add_requirements(g, f"{name} (T{tier})", f, s, needs)
        _add_material_element(g, f"{name} (T{tier})", f, s, tier, P.RESISTANCE, "ResistedElement", "BaseResistance")
        if slot == "body":
            g.add(f"{name} (T{tier})", f, s, "SpeedModifier", P.GEAR["weight"][weight]["speed"])
            g.add(f"{name} (T{tier})", f, s, "DodgeDistanceModifier", P.GEAR["weight"][weight]["dodge"])
        g.rows.append([name, slot, "" if slot == "shield" else weight, tier, f.get(s, "ArmorPoints"), target, _shown_needs(needs)])
    return g


# --- Classes --------------------------------------------------------------------------------------

ATTRIBUTE_KEYS = {"STR": "BaseStrength", "DEX": "BaseDexterity", "VIT": "BaseVitality", "INT": "BaseIntelligence"}
HERO_SHEET = "res://scenes/player/resources/player_stats.tres"


def _profile_values(cls: dict) -> dict:
    """A class's stat profile: how its attributes pay off and how much each grows per level."""
    growth = cls["growth"]
    return {"HealthPercentPerVitality": M._profile(cls, "hp_per_vit"),
            "PhysicalDamagePercentPerStrength": M._profile(cls, "damage_per_str"),
            "MagicDamagePercentPerIntelligence": M._profile(cls, "spell_per_int"),
            "ManaPerIntelligence": M._profile(cls, "mana_per_int"),
            "CritChancePerDexterity": M._profile(cls, "crit_per_dex"),
            "StrengthPerLevel": growth["STR"], "DexterityPerLevel": growth["DEX"],
            "VitalityPerLevel": growth["VIT"], "IntelligencePerLevel": growth["INT"]}


def _kit_misses(file: R.TextResource, section: R.Section, cls: dict) -> list[str]:
    """The class's starting items that ask more than it has at level 1, with what each asks."""
    misses = []
    for ref in file.get(section, "StartingItems", []):
        sf, slot = file.follow(ref)
        item = sf.get(slot, "Item")
        if isinstance(item, R.Ref):
            itf, it = sf.follow(item)
            needs = item_needs(itf, it)
            if any(cls["attrs"][attr] < value for attr, value in needs.items()):
                misses.append(f"{itf.get(it, 'Name') or itf.path.stem} ({_shown_needs(needs)})")
    return misses


def _kit_kinds(file: R.TextResource, section: R.Section) -> set[str]:
    kinds = set()
    for ref in file.get(section, "StartingItems", []):
        sf, slot = file.follow(ref)
        item = sf.get(slot, "Item")
        if isinstance(item, R.Ref):
            itf, it = sf.follow(item)
            if itf.script_class in WEAPON_CLASSES and (kind := weapon_kind(itf, it)):
                kinds.add(kind)
    return kinds


LEVELING = "res://scenes/player/resources/leveling_profile.tres"
# The expected hero per depth, which the Hero debug tool's Upgrade to match floor turns the hero into.
EXPECTED_HERO = "res://scenes/ui/debug/expected_hero_profile.tres"


def classes(match=None) -> Group:
    g = Group("Classes", headers=["class", "STR", "DEX", "VIT", "INT", "health", "derived", "starting weapons"])
    a = P.ATTRIBUTES
    if any("hp_per_vit" in c.get("profile", {}) for c in P.CLASSES.values()):
        raise SystemExit("params.CLASSES: per-class hp_per_vit needs a per-class BaseMaxHealth the game lacks")
    sheet = R.load(HERO_SHEET)
    hs = sheet.main
    if _selected(sheet.path, match):
        g.add("Hero sheet", sheet, hs, "BaseMaxHealth", a["hp_base"])
        g.add("Hero sheet", sheet, hs, "BaseMaxMana", a["mana_base"])
        g.add("Hero sheet", sheet, hs, "ManaRegenRate", a["mana_regen"])
        g.add("Hero sheet", sheet, hs, "BaseCritChance", 0.0)
        g.add("Hero sheet", sheet, hs, "BaseSpeed", P.ENGAGEMENT["hero_speed"])
        pf, p = sheet.follow(sheet.get(hs, "Profile"))
        for key, value in _profile_values(P.CLASSES["reference"]).items():
            g.add("Default profile", pf, p, key, value)
    leveling = R.load(LEVELING)
    if _selected(leveling.path, match):
        need, _ = M.xp_ladder()
        g.add("XP ladder", leveling, leveling.main, "XpToNextLevel", [int(n) for n in need])
        g.add("XP ladder", leveling, leveling.main, "HealthPerLevel", a["hp_per_level"])
    expected = R.load(EXPECTED_HERO)
    if _selected(expected.path, match):
        depths = range(1, P.DEPTHS + 1)
        g.add("Expected hero", expected, expected.main, "LevelByDepth", [int(M.level_at(d)) for d in depths])
        g.add("Expected hero", expected, expected.main, "AttributePointsByDepth",
              R.Floats(round(M.potion_attribute_points(d), 2) for d in depths))
    base_health = sheet.get(hs, "BaseMaxHealth")
    for path in sorted(R.ROOT.glob("scenes/player/classes/class_*.tres")):
        if not _selected(path, match):
            continue
        f = R.load(path)
        s = f.main
        name, cls = f.get(s, "DisplayName") or path.stem, P.CLASSES.get(f.get(s, "Id"))
        if cls is None:
            g.note(f"{name}: no class {f.get(s, 'Id')!r} in params.CLASSES")
            continue
        for attr, key in ATTRIBUTE_KEYS.items():
            g.add(name, f, s, key, float(cls["attrs"][attr]))
        g.add(name, f, s, "StartingWeaponScale", P.GEAR["starter"])
        pf, p = f.follow(f.get(s, "StatProfile"))
        for key, value in _profile_values(cls).items():
            g.add(f"{name} profile", pf, p, key, value)
        if misses := _kit_misses(f, s, cls):
            g.note(f"{name}: starts with gear it cannot handle: {', '.join(misses)}")
        if gaps := _own_gear_gaps(f.get(s, "Id"), cls):
            g.note(f"{name}: arrives at a tier without a ring of its attribute and handles none of its own: {', '.join(gaps)}")
        kinds = _kit_kinds(f, s)
        expected = {cls.get("starter", cls["weapon"])} | ({cls["opener"]} if "opener" in cls else set())
        if not expected <= kinds:
            g.note(f"{name}: starts with {', '.join(sorted(kinds)) or 'no weapon'}; "
                   f"the model expects {', '.join(sorted(expected))}")
        vitality = f.get(s, "BaseVitality") - 10
        health = base_health * max(0.0, 1 + pf.get(p, "HealthPercentPerVitality") * vitality)
        g.rows.append([name] + [f"{f.get(s, k):g}" for k in ATTRIBUTE_KEYS.values()]
                      + [f"{health:.0f}", f"{M.hero_hp(cls, 1):.0f}", ", ".join(sorted(kinds))])
    return g


# --- Jewelry --------------------------------------------------------------------------------------

# The stat each tiered jewelry type raises, by the type's name after its slot (`ring.protection`). Types not listed
# change speed or damage by a percentage, which needs no tiers: they are tier 0 and drop at every depth.
JEWELRY_STATS = {"strength": "attribute", "dexterity": "attribute", "vitality": "attribute", "mind": "attribute",
                 "health": "health", "protection": "armor", "savagery": "damage", "frailty": "frailty"}


def jewelry(match=None) -> Group:
    """Tiered jewelry's modifier values from its stat, slot and `Tier`; untiered jewelry gets tier 0."""
    g = Group("Jewelry", headers=["piece", "tier", "values", "derived"])
    for path in sorted(R.ROOT.glob("scenes/items/jewelry/*/*.tres")):
        if not _selected(path, match):
            continue
        f = R.load(path)
        slot, _, kind = (f.get(f.main, "TypeId") or "").partition(".")
        name = f"{f.get(f.main, 'Name') or path.stem}"
        stat = JEWELRY_STATS.get(kind)
        if stat is None:
            g.add(name, f, f.main, "Tier", 0)
            continue
        tier = int(f.get(f.main, "Tier", 1))
        modifiers = [f.follow(ref) for ref in f.get(f.main, "IntrinsicModifiers", [])]
        targets = M.jewelry_values(stat, slot, tier)
        if len(modifiers) != len(targets):
            g.note(f"{R.to_res(path)}: {len(modifiers)} modifiers, the model sizes {len(targets)}; left alone")
            continue
        for (mf, modifier), target in zip(modifiers, targets):
            g.add(f"{name} (T{tier})", mf, modifier, "Value", float(target))
        current = "/".join(f"{mf.get(m, 'Value', 0.0):g}" for mf, m in modifiers)
        g.rows.append([name, f"T{tier}", current, "/".join(f"{v:g}" for v in targets)])
    return g


# --- Curses ---------------------------------------------------------------------------------------

ITEM_POLICY = "res://scenes/items/dungeon_item_policy.tres"
# The stat each tiered curse lowers, by file name (`frailty_3.tres`); the percentage curses are untiered.
CURSE_STATS = {"brittleness": "armor", "clumsiness": "attribute", "weakness": "attribute", "frailty": "health",
               "dread": "damage"}
CURSE_PERCENTS = {"lethargy": "speed_percent"}


def curses(match=None) -> Group:
    """
    The share of cursed drops, and every curse penalty's range and where its tier is introduced (its placement): the
    game's affix ladder (`AffixFamily`) climbs past weaker tiers on its own, so a tier's band has no end.
    """
    g = Group("Curses", headers=["penalty", "tier", "depths", "derived"])
    policy = R.load(ITEM_POLICY)
    if _selected(policy.path, match):
        g.add("Cursed drops", policy, policy.main, "CurseChance", P.CURSES["chance"])
    bands = W.tier_bands()
    for path in sorted(R.ROOT.glob("scenes/items/affixes/curses/*.tres")):
        if not _selected(path, match):
            continue
        f = R.load(path)
        kind, _, tier = path.stem.partition("_")
        modifiers = [f.follow(ref) for ref in f.get(f.main, "Modifiers", [])]
        if kind in CURSE_PERCENTS:
            weakest, strongest = P.CURSES[CURSE_PERCENTS[kind]]
            ranges = [(strongest, weakest)] * len(modifiers)
            tier, (low, high) = 0, (1, 0)
        elif kind in CURSE_STATS:
            tier = int(tier)
            ranges = M.curse_penalty(CURSE_STATS[kind], tier)
            low, high = bands[tier - 1]
        else:
            g.note(f"{R.to_res(path)}: no model for this curse; left alone")
            continue
        label = f"{kind} (T{tier})" if tier else kind
        if len(modifiers) != len(ranges):
            g.note(f"{R.to_res(path)}: {len(modifiers)} modifiers, the model sizes {len(ranges)}; left alone")
            continue
        placement = f.get(f.main, "Placement")
        if isinstance(placement, R.Ref):
            pf, ps = f.follow(placement)
            from_tier, from_floor = W.tier_floor(low)
            for key, target in (("FromTier", from_tier), ("FromFloor", from_floor)):
                g.add(label, pf, ps, key, target, exact=True)
            if int(pf.get(ps, "UntilTier", 0)):
                g.note(f"{R.to_res(path)}: its band ends, which the affix ladder ignores; remove UntilTier and UntilFloor")
        elif (low, high) != (1, 0):
            g.note(f"{R.to_res(path)}: give it a placement for its tier's band to land in")
        for (mf, modifier), (strongest, weakest) in zip(modifiers, ranges):
            g.add(label, mf, modifier, "MinValue", -float(strongest))
            g.add(label, mf, modifier, "MaxValue", -float(weakest))
        g.rows.append([kind, f"T{tier}" if tier else "-", f"{low}-{high or ''}",
                       ", ".join(f"-{s:g} to -{w:g}" for s, w in ranges)])
    return g


# --- Supplies -------------------------------------------------------------------------------------

def _entries(file: R.TextResource, section: R.Section, script: str = "HealthOverTime", keys=None, seen=None):
    """
    Every effect entry of class `script` a consumable reaches through its references (its own list, its spell's), from
    its `keys` only when given (a food's `Effects` or its `Spoiled`).
    """
    seen = seen if seen is not None else set()
    if (file.path, section.start) in seen:
        return []
    seen.add((file.path, section.start))
    found = [(file, section)] if file.class_of(section) == script else []
    for key in section.props:
        if key == "script" or key.startswith("metadata/") or keys is not None and key not in keys:
            continue
        value = file.get(section, key)
        for ref in value if isinstance(value, list) else [value]:
            if not isinstance(ref, R.Ref) or (ref.kind == "ExtResource" and not file.ext_path(ref.id).endswith(".tres")):
                continue
            found += _entries(*file.follow(ref), script, seen=seen)
    return found


def _ticks(file: R.TextResource, entry: R.Section) -> int:
    """A health over time entry's ticks: its seconds times its ticks a second."""
    return max(1, round(file.get(entry, "Seconds", 1.0) * file.get(entry, "Ticks", 1.0)))


POTION_POOL = "res://scenes/items/loot/pools/potions.tres"
HEALING_POTION = "potion.healing"
ATTRIBUTE_POTIONS = ("potion.strength", "potion.dexterity", "potion.vitality", "potion.intelligence")
TRAP_SCENE = "res://scenes/props/traps/pressure_plate_spikes.tscn"
TRAP_PLACEMENT = "res://scenes/levels/generators/MapGenerator.Loot.cs"
LAUNCHER_SCENES = "scenes/props/traps/launchers/*.tscn"
TRIGGERED_TRAPS = "scenes/props/traps/triggered/*.tres"
HAZARD_SCENES = "scenes/props/traps/*.tscn"
GAUNTLET_ROOMS = "scenes/levels/rooms/room_types/gauntlets/*.tres"
GAUNTLET_PROFILE = "res://scenes/levels/generators/gauntlet_profile.tres"


def _hazard_kind(scene: R.TextResource) -> str | None:
    """A trap scene's gauntlet hazard as HAZARDS names it: a wall spout's dart or elemental fireball, a pendulum's blade."""
    script = scene.class_of(scene.root)
    if script == "WallSpout":
        return "fireball" if scene.get(scene.node("Shot"), "Element", 0) != 0 else "dart"
    return "blade" if script == "PendulumBlade" else None


def _room_hazards(room: R.TextResource) -> set[str]:
    """The hazards a gauntlet room's steps place (hazards are text scenes; imported models are not)."""
    kinds = set()
    for section in (s for s in room.sections if "Content" in s.props):
        for prop_file, prop in (room.follow(ref) for ref in room.get(section, "Content")):
            scenes = (prop_file.ext_path(ref.id) for ref in prop_file.get(prop, "Scenes", []))
            kinds |= {_hazard_kind(R.load(scene)) for scene in scenes if scene.endswith(".tscn")}
    return kinds - {None}


def traps(match=None) -> Group:
    """
    A spike plate's damage on depth 1 and per depth (`model.trap_line`, on its `SpikeBurst`), each wall launcher's
    (`model.launcher_line`, scaled by LAUNCHERS `fire_scale` for elemental shots), each gauntlet hazard's
    (`model.hazard_line`), the traps a floor places against TRAPS `per_floor` and LAUNCHERS `chance` and `first_depth`,
    and the gauntlets a run deals against HAZARDS `per_run`, `first_depth` and `rooms`.
    """
    g = Group("Traps", headers=["depth", "spring", "derived"])
    f = R.load(TRAP_SCENE)
    if _selected(f.path, match):
        spikes = f.node("SpikeBurst")
        first, per_depth = M.trap_line()
        g.add("Spike plate", f, spikes, "Damage", first)
        g.add("Spike plate", f, spikes, "DamagePerDepth", per_depth)
        authored = f.get(spikes, "Damage", 0), f.get(spikes, "DamagePerDepth", 0.0)
        for d in (1, 12, P.DEPTHS):
            g.rows.append([d, f"{M.line_damage(authored, d):.0f}", f"{M.trap_damage(d):.0f}"])
    for path in sorted(R.ROOT.glob(LAUNCHER_SCENES)):
        if not _selected(path, match):
            continue
        launcher = R.load(path)
        root, shot = launcher.root, launcher.node("Shot")
        elemental = launcher.get(shot, "Element", 0) != 0
        first, per_depth = M.launcher_line(P.LAUNCHERS["fire_scale"] if elemental else 1.0)
        name = root.attrs.get("name")
        g.add(name, launcher, root, "Damage", first)
        g.add(name, launcher, root, "DamagePerDepth", per_depth)
    for path in sorted(R.ROOT.glob(HAZARD_SCENES)):
        hazard = R.load(path)
        kind = _hazard_kind(hazard)
        if kind is None or not _selected(path, match):
            continue
        first, per_depth = M.hazard_line(kind)
        name = hazard.root.attrs.get("name")
        g.add(name, hazard, hazard.root, "Damage", first)
        g.add(name, hazard, hazard.root, "DamagePerDepth", per_depth)
    profiles = [R.load(path) for path in sorted(R.ROOT.glob(TRIGGERED_TRAPS))]
    first_depth = min((p.get(p.main, "FirstDepth", 1) for p in profiles), default=None)
    if first_depth is not None and first_depth != P.LAUNCHERS["first_depth"]:
        g.note(f"The shallowest plate trap profile starts on depth {first_depth}; LAUNCHERS first_depth is "
               f"{P.LAUNCHERS['first_depth']}")
    chance = R.script_default(TRAP_PLACEMENT, "TriggeredTrapChance")
    if abs(chance - P.LAUNCHERS["chance"]) > 1e-9:
        g.note(f"Trap slots roll plate traps at {chance:g} (MapGenerator.TriggeredTrapChance); LAUNCHERS chance is "
               f"{P.LAUNCHERS['chance']:g}")
    placed = (R.script_default(TRAP_PLACEMENT, "MinTraps") + R.script_default(TRAP_PLACEMENT, "MaxTraps")) / 2
    if abs(placed - P.TRAPS["per_floor"]) > 1e-9:
        g.note(f"Floors place {placed:g} traps on average (MapGenerator.MinTraps..MaxTraps); TRAPS per_floor is "
               f"{P.TRAPS['per_floor']:g}")
    h, gauntlets = P.HAZARDS, R.load(GAUNTLET_PROFILE)
    per_run = (gauntlets.get(gauntlets.main, "MinPerRun") + gauntlets.get(gauntlets.main, "MaxPerRun")) / 2
    if abs(per_run - h["per_run"]) > 1e-9:
        g.note(f"A run deals {per_run:g} gauntlets on average (GauntletProfile.MinPerRun..MaxPerRun); HAZARDS per_run "
               f"is {h['per_run']:g}")
    if (first_depth := gauntlets.get(gauntlets.main, "FirstDepth")) != h["first_depth"]:
        g.note(f"Gauntlets start on depth {first_depth} (GauntletProfile.FirstDepth); HAZARDS first_depth is "
               f"{h['first_depth']}")
    rooms = Counter(kind for path in sorted(R.ROOT.glob(GAUNTLET_ROOMS)) for kind in _room_hazards(R.load(path)))
    if dict(rooms) != h["rooms"]:
        g.note(f"Gauntlet rooms by hazard are {dict(sorted(rooms.items()))}; HAZARDS rooms is {h['rooms']}")
    return g


def _pool_items(pool: R.TextResource):
    """Each entry of a loot pool with the item it drops: (entry file, entry, item file, item)."""
    for ref in pool.get(pool.main, "Items", []):
        ef, entry = pool.follow(ref)
        item = ef.get(entry, "Item")
        if isinstance(item, R.Ref):
            yield ef, entry, *ef.follow(item)


def _potions():
    return [R.load(path) for path in sorted(R.ROOT.glob("scenes/items/potions/*.tres"))]


def _foods():
    return [f for f in (R.load(path) for path in sorted(R.ROOT.glob("scenes/items/food/**/*.tres")))
            if f.script_class == "FoodItem"]


def _portion(food: R.TextResource) -> str:
    return R.csharp_enum("FoodPortion")[food.get(food.main, "Portion")].lower()


def supplies(match=None) -> Group:
    """
    Healing potions and food restore their model's points, spread over their health over time entry's ticks. Every
    potion drops in its size's band (its placement); healing potions also take their size's weight. Attribute potions
    raise their size's points and drop at every depth with their size's weight.
    """
    g = Group("Supplies", headers=["item", "heals", "derived"])
    items = [(f, M.potion_points(f.get(f.main, "AppearanceForm"))) for f in _potions()
             if f.get(f.main, "TypeId") == HEALING_POTION]
    items += [(f, M.food_points(_portion(f))) for f in _foods()]
    for f, points in items:
        if not _selected(f.path, match):
            continue
        name = f.get(f.main, "Name") or f.path.stem
        for bf, entry in _entries(f, f.main, keys=("Effects", "Spell")):
            if bf.get(entry, "Points", 0.0) <= 0:
                continue
            ticks = _ticks(bf, entry)
            g.add(name, bf, entry, "Points", round(points / ticks, 4))
            g.rows.append([name, f"{bf.get(entry, 'Points', 0.0) * ticks:.0f}", f"{points}"])
    attribute_sizes = P.SUPPLY["attribute_potions"]["sizes"]
    for f in _potions():
        if f.get(f.main, "TypeId") in ATTRIBUTE_POTIONS and _selected(f.path, match):
            name = f.get(f.main, "Name") or f.path.stem
            for bf, entry in _entries(f, f.main, script="AttributeEffect", keys=("Effects",)):
                g.add(name, bf, entry, "Points", float(attribute_sizes[f.get(f.main, "AppearanceForm")]["points"]), exact=True)
    pool = R.load(POTION_POOL)
    if _selected(pool.path, match):
        for ef, entry, itf, it in _pool_items(pool):
            size = P.SUPPLY["potion_sizes"].get(itf.get(it, "AppearanceForm"))
            if size is None:
                continue
            label = itf.path.stem
            placement = ef.get(entry, "Placement")
            if not isinstance(placement, R.Ref):
                g.note(f"{label}: give its pool entry a placement for the model's band to land in")
                continue
            pf, ps = ef.follow(placement)
            kind = itf.get(it, "TypeId")
            attribute = kind in ATTRIBUTE_POTIONS
            from_tier, from_floor = W.tier_floor(1 if attribute else size["intro"])
            until_tier, until_floor = W.tier_floor(size["last"]) if size["last"] and not attribute else (0, 0)
            for key, target in (("FromTier", from_tier), ("FromFloor", from_floor), ("UntilTier", until_tier), ("UntilFloor", until_floor)):
                g.add(label, pf, ps, key, target, exact=True)
            if kind == HEALING_POTION:
                g.add(label, ef, entry, "Weight", float(size["weight"]))
            elif attribute:
                g.add(label, ef, entry, "Weight", float(attribute_sizes[itf.get(it, "AppearanceForm")]["weight"]))
    return g


# --- Statuses -------------------------------------------------------------------------------------

STATUS_POTIONS = {"potion.poison": "poison", "potion.blindness": "blindness", "potion.confusion": "confusion",
                  "potion.slowness": "slowness", "potion.mind_vision": "mind_vision"}


def statuses(match=None) -> Group:
    """
    Poison potions and spoiled food take their model's points in whole ticks over the model's poison time; blindness,
    confusion, slowness and mind vision potions last their size's seconds.
    """
    g = Group("Statuses", headers=["item", "now", "derived"])
    seconds, ticks = P.STATUS["poison_seconds"], P.STATUS["poison_ticks"]
    done = set()

    def poison(label: str, bf: R.TextResource, entry: R.Section, per_tick: int):
        points = per_tick * ticks
        g.add(label, bf, entry, "Points", -per_tick, exact=True)
        g.add(label, bf, entry, "Seconds", seconds)
        g.add(label, bf, entry, "Ticks", ticks / seconds)
        if (bf.path, entry.start) not in done:
            done.add((bf.path, entry.start))
            now = -bf.get(entry, "Points", 0) * _ticks(bf, entry)
            g.rows.append([label, f"{now:g} over {bf.get(entry, 'Seconds', 1.0):g} s", f"{points} over {seconds:g} s"])

    for f in _potions():
        kind = STATUS_POTIONS.get(f.get(f.main, "TypeId"))
        if kind is None or not _selected(f.path, match):
            continue
        size, label = f.get(f.main, "AppearanceForm"), f.get(f.main, "Name") or f.path.stem
        for bf, entry in _entries(f, f.main, "HealthOverTime" if kind == "poison" else "StateEffect", ("Effects",)):
            if kind == "poison":
                poison(label, bf, entry, M.poison_per_tick(size))
                continue
            g.add(label, bf, entry, "Seconds", float(P.STATUS[kind][size]))
            g.rows.append([label, f"{bf.get(entry, 'Seconds', 1.0):g} s", f"{P.STATUS[kind][size]} s"])
    for f in _foods():
        if not _selected(f.path, match):
            continue
        portion = _portion(f)
        for bf, entry in _entries(f, f.main, keys=("Spoiled",)):
            poison(f"{f.get(f.main, 'Name') or f.path.stem} ({portion})", bf, entry, M.food_poison_per_tick(portion))
    return g


# --- Loot tiers -----------------------------------------------------------------------------------

def loot(match=None) -> Group:
    """The gear tier bands the game drops each tier in (`WorldAtlas.GearBand`) and the depth the model puts each on curve."""
    g = Group("Loot", headers=["tier", "drops at depths", "on curve at"])
    for tier, band in enumerate(W.tier_bands(), 1):
        g.rows.append([f"T{tier}", f"{band[0]}-{band[1] or ''}", M.tier_depth(tier)])
    return g
