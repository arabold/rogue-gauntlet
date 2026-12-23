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
_UNMEASURED = re.compile(r"^ThreatLevel = .*$", re.M)  # what the measurements themselves set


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
        key = "+".join(Path(scene).stem for scene in scenes)
        entry = found.setdefault(key, dict(names=[], scenes=scenes, owners=[]))
        if name not in entry["names"]:
            entry["names"].append(name)
        if owner:
            entry["owners"].append(owner)

    for definition, scenes in C._monster_scenes().items():
        if R.load(definition).script_class != "MonsterDefinition":
            continue  # a monster's spell scene, which has a definition of its own
        # Summoned variants cost no budget; they count for whoever summons them.
        for scene in [s for s in scenes if not s.stem.endswith("_summoned")]:
            add(_title(R.to_res(scene)), [R.to_res(scene)], definition)
    catalog = R.load(C.ENCOUNTER_CATALOG)
    for ref in catalog.get(catalog.main, "Packs", []):
        pf, ps = catalog.follow(ref)
        if not pf.get(ps, "BuriedScene"):
            add(pf.get(ps, "Id"), C._party(pf.get(ps, "Members", [])), pf.path)
        elif awake := _buried(pf, ps)[0]:
            add(f"{pf.get(ps, 'Id')}, above ground", awake)
    for realm in range(1, len(W.realms()) + 1):
        if scene := W.gatekeeper_scene(realm):
            add(f"gatekeeper: {_title(scene)}", C._party([scene]))
    return found


def _buried(pack, section) -> tuple[list[str], list[str]]:
    """A pack's members that stand in its room (escorts included), and those it buries: the ones its `BuriedScene` inherits."""
    scene = pack.get(section, "BuriedScene")
    variant = R.load(scene)
    base = variant.ext_path(re.search(r'ExtResource\("([^"]+)"\)', variant.root.attrs["instance"]).group(1))
    members = pack.get(section, "Members", [])
    return C._party([m for m in members if m != base]), [m for m in members if m == base]


def grave_prices() -> dict[Path, dict]:
    """
    What each pack with buried members is worth, by its file: those above ground as the party they are, and each buried
    one as a fight of its own, since it wakes alone, times the share of graves a hero wakes (`params.GRAVES_WOKEN`).
    """
    known, growth, found = prices(), M.cost_growth(), {}
    catalog = R.load(C.ENCOUNTER_CATALOG)
    for ref in catalog.get(catalog.main, "Packs", []):
        pf, ps = catalog.follow(ref)
        if not pf.get(ps, "BuriedScene"):
            continue
        awake, buried = _buried(pf, ps)
        fights = [("+".join(Path(s).stem for s in awake), 1.0)] if awake else []
        fights += [(Path(s).stem, P.GRAVES_WOKEN) for s in buried]
        if any(key not in known for key, _ in fights):
            continue
        depth = balance_depth(awake + buried)
        cost = sum(share * growth ** (known[key]["level"] - depth) for key, share in fights)
        found[pf.path] = dict(size=len(awake + buried), depth=depth, cost=cost, level=depth + math.log(cost) / math.log(growth))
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
    return max(float(f.get(s, "BalanceDepth", 1.0)) for f, s in map(R.definition_of, scenes))


def stand_in(depth: float) -> tuple[float, float, float]:
    """The stand-in hero at `depth`: mean hit with crits, seconds between landed hits and max health."""
    h = M.hero("reference", depth)
    return (h.hit * (1 + h.crit * (P.CRIT_MULTIPLIER - 1)),
            h.cycle / M.landing_efficiency(h, P.SKILL[P.REFERENCE_SKILL]), h.hp)


@functools.cache
def _references(path: Path) -> tuple[Path, ...]:
    paths = {R.res_path(res) for res in re.findall(r'"(res://[^"]+\.(?:tres|tscn))"', path.read_text())}
    return tuple(sorted(p for p in paths if p.is_file() and R.to_res(p).removeprefix("res://").startswith(_BEHIND)))


def fingerprint(scenes: list[str]) -> str:
    """A digest of the party and every resource file that decides how it fights, however far down they are referenced."""
    seen, queue = set(), [R.res_path(scene) for scene in scenes]
    while queue:
        if (path := queue.pop()) not in seen:
            seen.add(path)
            queue.extend(_references(path))
    digest = hashlib.sha256("+".join(scenes).encode())
    for path in sorted(seen):
        digest.update(R.to_res(path).encode())
        digest.update(_UNMEASURED.sub("", path.read_text()).encode())
    return digest.hexdigest()[:16]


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
    kinds, sources = defaultdict(lambda: [0.0, 0.0]), defaultdict(float)
    for run in runs:
        for kind, (hits, damage) in run["Kinds"].items():
            kinds[kind][0] += hits / seconds
            kinds[kind][1] += damage / seconds
        for source, damage in run["Sources"].items():
            sources[Path(source).stem] += damage / seconds
    return dict(dps=round(statistics.fmean(rates), 3), error=round(_spread(rates), 3),
                kinds={k: dict(hits=round(h, 3), dps=round(d, 3)) for k, (h, d) in sorted(kinds.items())},
                sources={k: round(d, 3) for k, d in sorted(sources.items())})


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


def measure(match: list[str] | None = None, everything: bool = False, seeds: int = SEEDS) -> list[str]:
    """Measures the parties that changed (or `everything`), those matching `match` only, and saves them; returns their keys."""
    known, measured = parties(), load()
    keys = list(known) if everything else stale(measured)
    if match:
        keys = [k for k in keys if any(m in k or m in " ".join(known[k]["names"]) for m in match)]
    trials = [(key, trial) for key in keys for trial in _trials(known[key]["scenes"], seeds)]
    # Dealt out in turn, so each engine gets a like share of the long fights.
    engines = max(1, -(-len(trials) // BATCH))
    batches = [list(range(i, len(trials), engines)) for i in range(engines)] if trials else []
    runs: list[dict | None] = [None] * len(trials)
    errors = []
    with ThreadPoolExecutor(max_workers=WORKERS) as pool:
        played = [(batch, pool.submit(_play, [trials[i][1] for i in batch])) for batch in batches]
        for batch, future in played:
            try:
                for i, result in zip(batch, future.result(), strict=True):
                    runs[i] = result
            except (RuntimeError, subprocess.TimeoutExpired) as error:
                errors.append(str(error))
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
        found[key] = dict(depth=depth, shares=shares, cost=cost, level=depth + math.log(cost) / math.log(M.cost_growth()))
    return found
