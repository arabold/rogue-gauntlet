"""Build the dragon-scale variant on the same Barbarian bind as Scale Mail."""

import json
from pathlib import Path
import sys

from mathutils import Vector


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.wearable import outline, rigid, run_job
from costumes.scale_mail.source import SWATCHES as STEEL_SWATCHES, model as scale_mail


SWATCHES = STEEL_SWATCHES | {
    "steel": (2, 1, .40, .93),
    "ridge": (2, 0, .46, .91),
    "rolled edge": (1, 3, .54, .89),
    "backing": (0, 7, .44, .91),
    "blue cloth": (2, 0, .71, .95),
    "horn": (3, 0, .21, .65),
    "horn root": (1, 1, .53, .89),
}


def shoulder_spurs(wearable):
    """Seat a short swept horn into the uppermost scale on each shoulder."""
    for side, suffix, sign in (("Left", ".l", 1), ("Right", ".r", -1)):
        axis = [
            (Vector((sign * .432, .027, 1.327)), .047, .045),
            (Vector((sign * .453, .040, 1.376)), .051, .044),
            (Vector((sign * .489, .052, 1.416)), .034, .029),
            (Vector((sign * .557, .065, 1.433)), .019, .015),
            (Vector((sign * .626, .076, 1.441)), .005, .005),
        ]
        rings = []
        for index, (origin, width, depth) in enumerate(axis):
            lower = axis[max(index - 1, 0)][0]
            upper = axis[min(index + 1, len(axis) - 1)][0]
            tangent = (upper - lower).normalized()
            side_axis = tangent.cross(Vector((0, 1, 0))).normalized()
            cross_axis = tangent.cross(side_axis).normalized()
            rings.append([tuple(origin + side_axis * u + cross_axis * v)
                          for u, v in outline(width, depth, 8, .91)])
        wearable.bands(side + "ShoulderSpur", "Limbs", rings,
                       ["horn root", "horn root", "horn", "horn", "horn"],
                       [rigid("shoulder_cap" + suffix)] * len(rings))


def model(wearable):
    scale_mail(wearable)
    shoulder_spurs(wearable)

    # The scale faces use glTF's native shaded material so temporary character effects can still swap or fade them.
    nacre = wearable.palette.copy()
    nacre.name = "Dragon scale nacre"
    shader = nacre.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Metallic"].default_value = .31
    shader.inputs["Roughness"].default_value = .33
    shader.inputs["Coat Weight"].default_value = .42
    shader.inputs["Coat Roughness"].default_value = .25
    for zone in ("Torso", "Limbs"):
        for part in wearable.parts[zone]:
            if part.name.startswith(("SM_ChestScale", "SM_BackScale", "SM_LeftShoulderScale", "SM_RightShoulderScale")):
                part.data.materials[0] = nacre


if __name__ == "__main__":
    run_job(
        json.loads(Path(sys.argv[-1]).read_text()),
        donor="barbarian",
        stem="dragon_scale_mail",
        swatches=SWATCHES,
        budgets={"Torso": 2100, "Limbs": 2300},
        names=("DragonscaleMail_Armor", "DragonscaleMailDisplay"),
        model=model,
    )
