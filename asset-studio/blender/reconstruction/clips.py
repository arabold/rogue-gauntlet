"""Headless entry point that adds clips to a saved reconstruction source (`studio.py reconstruct clips`).

    blender -b --factory-startup source.blend --python-exit-code 1 --python blender/reconstruction/clips.py -- job.json

Blender opens the saved source; the job names it for the save, its rig object, the rig
template, the template clips it should have and the config, whose `rig.actions` are keyed where missing. The
fitted rig keeps the template's bone directions, so a template clip plays on it unchanged and the mesh, weights and
clips already in the source stay as built.
"""

import json
import sys
from pathlib import Path

import bpy

here = Path(__file__).resolve()
sys.path[:0] = [str(here.parents[1]), str(here.parents[2])]

from reconstruction import rig  # noqa: E402


def add(job):
    arm = bpy.data.objects[job["arm"]]
    playing = arm.animation_data.action
    objects, actions = set(bpy.data.objects), set(bpy.data.actions)
    wanted = [name for name in job["clips"] if name not in bpy.data.actions]
    bpy.ops.import_scene.gltf(filepath=job["template"])
    fresh = {a.name: a for a in set(bpy.data.actions) - actions}
    if missing := set(wanted) - set(fresh):
        raise ValueError(f"template lacks clips: {', '.join(sorted(missing))}")
    for o in set(bpy.data.objects) - objects:
        bpy.data.objects.remove(o)
    for name, action in fresh.items():
        if name not in wanted:
            bpy.data.actions.remove(action)
            continue
        action.use_fake_user = True
        action.slots[0].name_display = playing.slots[0].name_display
    before = set(bpy.data.actions)
    rig.author_actions(arm, job["config"])
    authored = set(bpy.data.actions) - before
    for action in authored:
        action.slots[0].name_display = playing.slots[0].name_display
    rig.complete_clip_channels(arm)
    arm.animation_data.action = playing
    bpy.data.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_mainfile(filepath=job["blend"], compress=True)
    Path(job["report"]).write_text(json.dumps({"added": wanted + sorted(a.name for a in authored)}))


add(json.loads(Path(sys.argv[-1]).read_text()))
