"""Hollow the static inventory copies in hero bind space before grounding them."""

import bpy
from math import cos, pi, sin


def socket(axis, side, material):
    """A tapered opening with a dark lining that falls into shadow below the lip."""
    vertices, shades, faces = [], [], []
    count = 16
    neck = axis == "neck"
    rings = ((.84, .17, .16), (1.20, .139, .135), (1.32, .152, .145), (1.65, .152, .145)) if neck else (
        (.196, .119, .121), (.34, .128, .132), (.43, .131, .138), (.76, .131, .138))
    for row, (depth, width, height) in enumerate(rings):
        for i in range(count):
            angle = 2 * pi * i / count
            a, b = width * cos(angle), height * sin(angle)
            vertices.append((a, b, depth) if neck else (side * depth, side * a, 1.002 + b))
            shades.append((.99, .84, .54, .42)[row])
            if row:
                j = (row - 1) * count + i
                k = (row - 1) * count + (i + 1) % count
                faces.append((j, k, k + count, j + count))
    faces.extend([tuple(reversed(range(count))), tuple(range(len(vertices) - count, len(vertices)))])
    mesh = bpy.data.meshes.new(axis)
    mesh.from_pydata(vertices, [], faces)
    mesh.materials.append(material)
    uv = mesh.uv_layers.new(name="Palette")
    for i, loop in enumerate(mesh.loops):
        uv.data[i].uv = (.48 / 8, 1 - shades[loop.vertex_index] / 4)
    tool = bpy.data.objects.new(axis, mesh)
    bpy.context.scene.collection.objects.link(tool)
    return tool


# The closed foundations, by how far out they lie; not the open cloth, scales, mantles or pauldrons.
LAYERS = (
    {"FittedUndertunic", "ArmingCoat", "PaddedFoundation", "TailoredUndertunic",
     "HarnessFoundation", "PaddedHarness", "PaddedUndercoat", "WornLeatherCoat"},
    {"Cuirass", "MailVestBacking", "FoldedScarf", "ScaleBacking",
     "SquaredBreastplate", "FoldedNeckFacing"},
    {"Gorget", "ReinforcedCollar", "LeatherNeckBand"},
)


def hollow(copies, layers=LAYERS):
    """Carve only torso shells. Shoulder plates bridge the armholes as separate layers."""
    shells = [(part, layer) for part in copies for layer, names in enumerate(layers)
              if part.name.split(".")[0].removeprefix("SM_") in names]
    if not any(layer == 0 for part, layer in shells):
        raise ValueError("Inventory armor needs a recognized torso foundation")
    tools = [socket("neck", 1, copies[0].data.materials[0])]
    tools.extend(socket("arm", side, copies[0].data.materials[0]) for side in (-1, 1))
    for tool in tools:
        for part, layer in shells:
            # Step the lining out a little per layer to avoid coplanar inner walls.
            scale = 1 + .035 * layer
            if tool == tools[0]:
                tool.scale = (scale, scale, 1)
            else:
                if min(v.co.z for v in part.data.vertices) > 1.14:
                    continue
                tool.scale = (1, scale, scale)
                tool.location.z = 1.002 * (1 - scale)
            bpy.context.view_layer.update()
            bpy.context.view_layer.objects.active = part
            cut = part.modifiers.new("Lined opening", "BOOLEAN")
            cut.operation = "DIFFERENCE"
            cut.solver = "EXACT"
            cut.object = tool
            bpy.ops.object.modifier_apply(modifier=cut.name)
            if not part.data.vertices or max(v.co.z for v in part.data.vertices) > 1.4:
                raise ValueError(f"Invalid inventory shell after carving {part.name}")
        bpy.data.objects.remove(tool, do_unlink=True)
