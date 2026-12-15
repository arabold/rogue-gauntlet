"""
The world atlas as the balance tools read it (`scenes/world/world_atlas.tres`): the realms from the surface down, the
depths they cover and the gear tier bands they set. The model and the content checks share it, so neither keeps its own
copy of the realm layout.
"""

from __future__ import annotations

import resources as R

ATLAS = "res://scenes/world/world_atlas.tres"


def realms() -> list[dict]:
    """The realms from the surface down (`WorldAtlas.Realms`): ID, tag ID, depths, file and section."""
    atlas = R.load(ATLAS)
    found, first = [], 1
    for ref in atlas.get(atlas.main, "Realms", []):
        rf, rs = atlas.follow(ref)
        count = int(rf.get(rs, "FloorCount", 5))
        tf, ts = rf.follow(rf.get(rs, "Tag"))
        found.append(dict(id=rf.get(rs, "Id"), tag=tf.get(ts, "Id"), first=first, last=first + count - 1, file=rf, section=rs))
        first += count
    return found


def gatekeeper_scene(realm: int) -> str | None:
    """The scene of the gatekeeper ending `realm` (from 1), as its encounter catalog spawns it (`GatekeeperScene`)."""
    r = realms()[realm - 1]
    ref = r["file"].get(r["section"], "Encounters")
    if not isinstance(ref, R.Ref):
        return None
    ef, es = r["file"].follow(ref)
    scene = ef.get(es, "GatekeeperScene")
    return ef.ext_path(scene.id) if isinstance(scene, R.Ref) else None


def tier_bands() -> list[tuple[int, int]]:
    """
    Depths each gear tier drops at, as the game derives them from the world atlas (`WorldAtlas.GearBand`): a realm's
    floors and `GearOverlapFloors` more below it, one tier per realm up to `GearTiers`; the last tier never stops (0).
    """
    atlas = R.load(ATLAS)
    overlap = int(atlas.get(atlas.main, "GearOverlapFloors", 3))
    layout = realms()[:int(atlas.get(atlas.main, "GearTiers", 5))]
    return [(r["first"], 0 if i == len(layout) - 1 else r["last"] + overlap) for i, r in enumerate(layout)]


def tier_floor(depth: int) -> tuple[int, int]:
    """The realm (by its place in the descent, from 1) and floor a depth lies on, as the atlas lays the realms out."""
    layout = realms()
    for tier, realm in enumerate(layout, 1):
        if depth <= realm["last"]:
            return tier, depth - realm["first"] + 1
    return len(layout), layout[-1]["last"] - layout[-1]["first"] + 1
