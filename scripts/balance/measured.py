"""
What every monster, encounter pack and gatekeeper phase does to a hero, measured in the game instead of modeled.

`measure` plays each party in the combat arena through the game's threat probe (`scenes/debug/balance/ThreatProbe.cs`)
against a hero without armor who never dodges or guards. A party is measured two ways:

- **Pressure**: nobody dies for `SECONDS`, one run per health phase of its leader, giving damage per second. The hero
  stands still in one set of runs and walks up to the nearest monster in another (`closing`): shooters and casters do most
  to the first, while the close moves of one that keeps its distance show only in the second.
- **Fights**: a stand-in hero kills the party at each of `SPEEDS`, giving the damage taken until it is dead while standing still. It
  strikes the nearest of the party, never what they summon, like the model's reference hero of regular skill at the depth the party is authored for.

`prices` turns the fights into threat levels, which `derive --only threat` writes into the monsters and packs.

Results live in `threat_measurements.json`, each with a fingerprint of the resources behind it, so only parties whose data
changed are measured again. Changed C# code and a changed reference hero do not show in the fingerprint; measure
everything again after either.
"""
from __future__ import annotations

import functools
import hashlib
import json
import math
import os
import re
import statistics
import subprocess
import tempfile
from collections import defaultdict
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import content as C
import model as M
import params as P
import resources as R
import world as W

PATH = Path(__file__).with_name("threat_measurements.json")
GODOT = R.ROOT / ".agents/skills/godot-mcp/scripts/godot.sh"
SEEDS = 4
MINIMUM_COST = 0.01     # a party that never lands a blow still costs something
WARMUP = 5.0            # seconds the party gets to close in before its pressure counts
SECONDS = 30.0
SPEEDS = (0.5, 1.0, 2.0)  # the stand-in hero's damage against the reference hero's
FIGHT_LIMIT = 150.0     # seconds after which a fight counts as unfinished
WORKERS = max(2, (os.cpu_count() or 4) // 2)
BATCH = 25              # trials per engine: enough to outweigh its start, few enough to share out evenly
# The resources that decide how a monster fights; what it looks and sounds like is left out.
_BEHIND = ("scenes/enemies/", "scenes/magic/", "scenes/combat/", "scenes/buffs/", "scenes/components/")
# What the measurements themselves set, and the encounter limits: neither changes a fight.
_UNMEASURED = re.compile(r"^(?:ThreatLevel|MaximumPerFloor|FloorsPerRun) = .*\n", re.M)
# The states a monster is immune to matter only to a hero who inflicts them, which the stand-in hero never does.
_IMMUNITIES = re.compile(r"^Immunities = .*\n", re.M)


def _title(scene: str) -> str:
    return C._member(scene)[0]


def parties() -> dict[str, dict]:
    """
    Every party worth measuring, by its scenes in order: each monster alone, each encounter pack and each gatekeeper with
    the escorts the game spawns around them. Packs that spawn the same monsters share one entry. `owners` are the
    definitions and packs that hold the party's threat level.
    """
    found: dict[str, dict] = {}

    def add(name: str, scenes: list[str], owner=None):
        key = party_key(scenes)
        entry = found.setdefault(key, dict(names=[], scenes=scenes, owners=[]))
        if name not in entry["names"]:
            entry["names"].append(name)
        if owner:
            entry["owners"].append(owner)

    for definition, scenes in C._monster_scenes().items():
        file = R.load(definition)
        # A monster's spell scene has a definition of its own. Summoned variants cost no budget; they count for whoever
        # summons them. A den's brood is a variant that authors its own depth, and pays for that.
        if file.script_class != "MonsterDefinition" or (file.get(file.main, "VariantOf") and "BalanceDepth" not in file.main.props):
            continue
        for scene in scenes:
            add(_title(R.to_res(scene)), [R.to_res(scene)], definition)
    catalog = R.load(C.ENCOUNTER_CATALOG)
    for ref in catalog.get(catalog.main, "Packs", []):
        pf, ps = catalog.follow(ref)
        add(pf.get(ps, "Id"), C._party(pf.get(ps, "Members", [])), pf.path)
        if pf.get(ps, "BuriedScene") and (awake := _awake(pf, ps)):
            add(f"{pf.get(ps, 'Id')}, above ground", awake)
    for realm in range(1, len(W.realms()) + 1):
        if scene := W.gatekeeper_scene(realm):
            add(f"gatekeeper: {_title(scene)}", C._party([scene]))
    return found


def party_key(scenes: list[str]) -> str:
    """What a party is saved under: its scenes in order, escorts included."""
    return "+".join(Path(scene).stem for scene in scenes)


def _awake(pack, section) -> list[str]:
    """The members of a pack with a `BuriedScene` that stand in its room, escorts included: all but the ones it inherits."""
    base = R.to_res(C._inheritance(pack.get(section, "BuriedScene"))[1].path)
    return C._party([member for member in pack.get(section, "Members", []) if member != base])


def _priced(depth: float, cost: float) -> dict:
    """A price by its `cost` in standard fights at `depth`, with the threat `level` that `ThreatProfile.Cost` turns back into it."""
    return dict(depth=depth, cost=cost, level=depth + math.log(cost) / math.log(M.cost_growth()))


def owner_prices(known: dict[str, dict]) -> dict[Path, dict | None]:
    """
    What each monster and pack is worth by the file that holds its threat level, from the party `prices` in `known`; None
    when a party behind it is missing there. A pack with buried members is worth those above ground in full, and what the
    buried ones add to the whole pack's fight times `params.BURIED_SHARE`.
    """
    found = {}
    for key, party in parties().items():
        for owner in party["owners"]:
            pack = R.load(owner)
            whole, awake = known.get(key), None
            if whole and pack.get(pack.main, "BuriedScene"):
                standing, depth = _awake(pack, pack.main), whole["depth"]
                awake = known.get(party_key(standing)) if standing else dict(depth=depth, cost=0)
                above = awake and awake["cost"] * M.cost_growth() ** (awake["depth"] - depth)
                whole = awake and _priced(depth, above + P.BURIED_SHARE * (whole["cost"] - above))
            found[owner] = whole and dict(whole, size=len(party["scenes"]))
    return found


def phase_shares(scene: str) -> list[float]:
    """The share of health a monster starts each of its phases at: 1, then its `EnterHealthFractions`."""
    for file in C._inheritance(scene):
        for section in file.sections:
            if "EnterHealthFractions" in section.props:
                return [1.0, *file.get(section, "EnterHealthFractions")]
    return [1.0]


def balance_depth(scenes: list[str]) -> float:
    """The depth the deepest monster of a party is authored for."""
    return max(float(f.get(s, "BalanceDepth", 1.0)) for f, s in map(C.definition_behind, scenes))


def stand_in(depth: float) -> tuple[float, float, float]:
    """The stand-in hero at `depth`: mean hit with crits, seconds between landed hits and max health."""
    h = M.hero("reference", depth)
    return (h.hit * (1 + h.crit * (P.CRIT_MULTIPLIER - 1)),
            h.cycle / M.landing_efficiency(h, P.SKILL[P.REFERENCE_SKILL]), h.hp)


@functools.cache
def _references(path: Path, behind: tuple[str, ...] = _BEHIND) -> tuple[Path, ...]:
    paths = {R.res_path(res) for res in re.findall(r'"(res://[^"]+\.(?:tres|tscn))"', path.read_text())}
    return tuple(sorted(p for p in paths if p.is_file() and R.to_res(p).removeprefix("res://").startswith(behind)))


def fingerprint(scenes: list[str], class_hero: bool = False) -> str:
    """
    A digest of the party and every resource file that decides how it fights, however far down they are referenced. Its
    immunities count only against a `class_hero`, whose class move can scare or stun.
    """
    return digest(scenes, _BEHIND, None if class_hero else _IMMUNITIES)


def digest(roots: list[str], behind: tuple[str, ...], ignored: re.Pattern | None = None) -> str:
    """A digest of `roots` and every resource file under the folders `behind` they reference, without the lines `ignored`."""
    seen, queue = set(), [R.res_path(root) for root in roots]
    while queue:
        if (path := queue.pop()) not in seen:
            seen.add(path)
            queue.extend(_references(path, behind))
    found = hashlib.sha256("+".join(roots).encode())
    for path in sorted(seen):
        found.update(R.to_res(path).encode())
        text = _UNMEASURED.sub("", path.read_text())
        found.update((ignored.sub("", text) if ignored else text).encode())
    return found.hexdigest()[:16]


def load() -> dict[str, dict]:
    return json.loads(PATH.read_text())["parties"] if PATH.exists() else {}


def stale(measured: dict[str, dict] | None = None) -> list[str]:
    """The parties never measured, or changed since."""
    measured = load() if measured is None else measured
    return [key for key, party in parties().items()
            if key not in measured or measured[key]["fingerprint"] != fingerprint(party["scenes"])]


def _trials(scenes: list[str], seeds: int) -> list[dict]:
    """One party's trials: `seeds` runs of each health phase, standing and closing in, then `seeds` fights at each speed."""
    hit, interval, _ = stand_in(balance_depth(scenes))
    trials = []
    for share in phase_shares(scenes[0]):
        lead = 1.0 if share == 1 else share * 0.99
        trials += [dict(Scenes=scenes, Seed=seed, Approach=approach, LeadHealth=lead, Warmup=WARMUP, Seconds=SECONDS, Hit=0,
                        HitInterval=0) for approach in (False, True) for seed in range(1, seeds + 1)]
    for speed in SPEEDS:
        trials += [dict(Scenes=scenes, Seed=seed, Approach=False, LeadHealth=1, Warmup=0, Seconds=FIGHT_LIMIT, Hit=hit,
                        HitInterval=interval / speed) for seed in range(1, seeds + 1)]
    return trials


def _lean_project(folder: Path) -> Path:
    """
    The project as links in `folder`, with one engine worker thread. Every engine otherwise starts one per core, and
    several engines at once spend most of the machine's time on those threads waiting for each other. What is measured
    stays the same.
    """
    project = folder / "project"
    project.mkdir()
    for entry in R.ROOT.iterdir():
        if entry.name != "override.cfg":
            (project / entry.name).symlink_to(entry)
    (project / "override.cfg").write_text("[threading]\n\nworker_pool/max_threads=1\n")
    return project


def _play(trials: list[dict]) -> list[dict]:
    """Runs one engine over `trials`; its output is shown when it fails."""
    with tempfile.TemporaryDirectory() as folder:
        project = _lean_project(Path(folder))
        todo, out, log = (Path(folder) / name for name in ("trials.json", "out.json", "log.txt"))
        todo.write_text(json.dumps(trials))
        with log.open("w") as sink:
            code = subprocess.run([str(GODOT), "--quiet", "--headless", "--fixed-fps", "60", "--path", str(project),
                                   "res://scenes/debug/balance/threat_probe.tscn", "--", f"--threat-trials={todo}",
                                   f"--threat-out={out}"], stdout=sink, stderr=sink, timeout=1800).returncode
        if not out.exists():
            errors = [line for line in log.read_text().splitlines() if "ERROR" in line or "FATAL" in line]
            raise RuntimeError(f"the threat probe failed ({code}):\n" + "\n".join(errors[:12]))
        return json.loads(out.read_text())


def _spread(values: list[float]) -> float:
    """Standard error of the mean as a share of it: how far another set of seeds might land."""
    mean = statistics.fmean(values)
    return statistics.stdev(values) / len(values) ** 0.5 / mean if len(values) > 1 and mean else 0.0


def _pressure(runs: list[dict]) -> dict:
    rates = [run["Damage"] / run["Seconds"] for run in runs]
    seconds = sum(run["Seconds"] for run in runs)
    kinds = defaultdict(lambda: [0.0, 0.0])
    for run in runs:
        for kind, (hits, damage) in run["Kinds"].items():
            kinds[kind][0] += hits / seconds
            kinds[kind][1] += damage / seconds
    return dict(dps=round(statistics.fmean(rates), 3), error=round(_spread(rates), 3),
                kinds={k: dict(hits=round(h, 3), dps=round(d, 3)) for k, (h, d) in sorted(kinds.items())})


def _fight(speed: float, runs: list[dict]) -> dict:
    taken = [run["Damage"] for run in runs]
    return dict(speed=speed, taken=round(statistics.fmean(taken), 2), error=round(_spread(taken), 3),
                seconds=round(statistics.fmean(run["Seconds"] for run in runs), 1),
                finished=sum(run["Killed"] for run in runs) / len(runs))


def _summary(party: dict, runs: list[dict], seeds: int) -> dict:
    groups = [runs[i:i + seeds] for i in range(0, len(runs), seeds)]
    shares = phase_shares(party["scenes"][0])
    return dict(names=party["names"], fingerprint=fingerprint(party["scenes"]),
                phases=[dict(below=share, **_pressure(groups[2 * i]), closing=_pressure(groups[2 * i + 1])) for i, share in enumerate(shares)],
                fights=[_fight(speed, group) for speed, group in zip(SPEEDS, groups[2 * len(shares):])])


def play_all(trials: list[dict]) -> tuple[list[dict | None], list[str]]:
    """Plays `trials` over several engines at once: their results in order, None for those of an engine that failed, and the failures."""
    # Dealt out in turn, so each engine gets a like share of the long fights.
    engines = -(-len(trials) // BATCH)
    batches = [range(i, len(trials), engines) for i in range(engines)]
    runs: list[dict | None] = [None] * len(trials)
    errors = []
    with ThreadPoolExecutor(max_workers=WORKERS) as pool:
        for batch, future in [(batch, pool.submit(_play, [trials[i] for i in batch])) for batch in batches]:
            try:
                for i, result in zip(batch, future.result(), strict=True):
                    runs[i] = result
            except (RuntimeError, subprocess.TimeoutExpired) as error:
                errors.append(str(error))
    return runs, errors


def measure(match: list[str] | None = None, everything: bool = False, seeds: int = SEEDS) -> list[str]:
    """Measures the parties that changed (or `everything`), those matching `match` only, and saves them; returns their keys."""
    known, measured = parties(), load()
    keys = list(known) if everything else stale(measured)
    if match:
        keys = [k for k in keys if any(m in k or m in " ".join(known[k]["names"]) for m in match)]
    trials = [(key, trial) for key in keys for trial in _trials(known[key]["scenes"], seeds)]
    runs, errors = play_all([trial for _, trial in trials])
    by_party = defaultdict(list)
    for (key, _), run in zip(trials, runs):
        by_party[key].append(run)
    # A party with a failed trial stays as it was, so the next run measures it again.
    keys = [key for key in keys if None not in by_party[key]]
    measured |= {key: _summary(known[key], by_party[key], seeds) for key in keys}
    kept = {key: measured[key] for key in sorted(measured) if key in known}
    PATH.write_text(json.dumps(dict(parties=kept), indent=1) + "\n")
    if errors:
        raise RuntimeError(f"saved {len(keys)} parties; the others failed:\n" + "\n".join(errors))
    return keys


@functools.cache
def prices() -> dict[str, dict]:
    """
    What each measured party is worth: `cost`, its fight in standard fights at the `depth` it is authored for, and its
    threat `level`, the depth where it would be exactly one (`ThreatProfile.Cost` turns that back into the cost).

    A standard fight is the median fight of the standard-role monsters, each met alone at its own depth, so prices compare
    parties and the floor budget keeps its unit. Each of `SPEEDS` is compared on its own and counts the same, which keeps
    monsters that die in a blow or two from hanging on whether one attack got through.
    """
    known, measured = parties(), load()
    taken = {}
    for key, entry in measured.items():
        if key in known:
            health = stand_in(balance_depth(known[key]["scenes"]))[2]
            taken[key] = [fight["taken"] / health for fight in entry["fights"]]
    standard = [taken[key] for key in taken if len(known[key]["scenes"]) == 1 and C._member(known[key]["scenes"][0])[1] == "standard"]
    if not standard:
        return {}
    typical = [statistics.median(shares) for shares in zip(*standard)]
    found = {}
    for key, shares in taken.items():
        depth = balance_depth(known[key]["scenes"])
        cost = max(MINIMUM_COST, statistics.fmean(share / usual for share, usual in zip(shares, typical)))
        found[key] = dict(_priced(depth, cost), shares=shares)
    return found
