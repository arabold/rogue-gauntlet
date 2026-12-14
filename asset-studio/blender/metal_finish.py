"""Shared Cathedral metal gradients for armor and headgear."""


def metal_finish(parts, finish, cells=((1, 2),)):
    """Re-map the steel ramp, keeping the original UV shading, inlays and recessed slots."""
    row, col, highlight, span = {
        "blacksteel": (0, 0, 0.24, 0.74),
        "bloodiron": (2, 3, 0.17, 0.81),
    }[finish]
    if finish == "bloodiron":
        # The red atlas tile is bright even at its darkest end. Multiply the
        # shared material in linear space to keep the texture ramp intact.
        tree = parts[0].data.materials[0].node_tree
        base = tree.nodes.get("Principled BSDF").inputs["Base Color"]
        texture = base.links[0].from_socket
        tint = tree.nodes.new("ShaderNodeMix")
        tint.data_type = "RGBA"
        tint.blend_type = "MULTIPLY"
        tint.inputs[0].default_value = 1
        tint.inputs[7].default_value = (0.28, 0.34, 0.38, 1)
        tree.links.new(texture, tint.inputs[6])
        tree.links.new(tint.outputs[2], base)
    for part in parts:
        for loop in part.data.uv_layers.active.data:
            u, v = loop.uv
            row_in = int((1 - v) * 4)
            if (row_in, int(u * 8)) in cells:
                shade = highlight + span * ((1 - v) * 4 - row_in)
                loop.uv = ((col + 0.48) / 8, 1 - (row + shade) / 4)
