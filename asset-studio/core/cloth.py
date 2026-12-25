"""Chains of bones for the loose cloth of a worn suit: a cape down the back, or a ring around a skirt.

The bones exist only in the suit. The game adds every bone named `cloth_*` to the wearer and swings it
(`scenes/player/classes/WornCloth.cs`), so no hero animation knows them. Blender suits hang them with
`blender.wearable.Wearable.hang`; suits built from the outfit kit get them on their capes with `hang_cape`.

Everything here is in the Blender authoring space: x left, front -y, z up, angle 0 in front and 180 down the back.
"""

from math import atan2, cos, degrees, radians, sin

PREFIX = "cloth_"
# Around each joint the cloth passes from one bone to the next over this height, so it bends instead of folding.
BLEND = .05


class Drape:
    """`angles`: one chain at each, in degrees and rising. `profile`: the joints from the top as `(height, radius)`; the
    last is the hem. Above the first the cloth stays on `parent`. A `closed` drape runs all the way around."""

    def __init__(self, name, parent, angles, profile, closed=False):
        self.name, self.parent, self.angles, self.profile, self.closed = name, parent, angles, profile, closed

    def bone(self, chain, joint):
        return f"{PREFIX}{self.name}{chain}_{joint}"

    def chains(self):
        """`(bone names, points)` of each chain: a bone hangs from each point but the last."""
        for chain, angle in enumerate(self.angles):
            a = radians(angle)
            yield ([self.bone(chain, joint) for joint in range(len(self.profile) - 1)],
                   [(radius * sin(a), -radius * cos(a), height) for height, radius in self.profile])

    def _across(self, angle):
        """The two chains next to `angle` and their shares."""
        angles = self.angles
        if self.closed:
            angles = [*angles, angles[0] + 360]
            angle = angles[0] + (angle - angles[0]) % 360
        for left, (start, end) in enumerate(zip(angles, angles[1:])):
            if angle <= end or left == len(angles) - 2:
                share = min(max((angle - start) / (end - start), 0), 1)
                return ((left, 1 - share), ((left + 1) % len(self.angles), share))

    def weights(self, point):
        """The `(bone, weight)` pairs that carry a point of the cloth."""
        x, y, z = point
        passed = [min(max((height + BLEND - z) / (2 * BLEND), 0), 1) for height, _ in self.profile[:-1]] + [0]
        result = {self.parent: 1 - passed[0]}
        for chain, across in self._across(degrees(atan2(x, -y)) % 360):
            for joint in range(len(self.profile) - 1):
                result[self.bone(chain, joint)] = across * (passed[joint] - passed[joint + 1])
        return [(bone, weight) for bone, weight in result.items() if weight > 1e-4]


def hang_cape(path, verts):
    """Hang the cape whose model-space vertices are `verts` from cloth bones in the skinned suit at `path`."""
    import numpy as np
    from scipy.spatial import cKDTree
    from scipy.spatial.transform import Rotation
    from core import actor_kinds
    from core.export import _Writer
    from core.mesh import read_glb

    g, binary, acc = read_glb(str(path))
    verts = np.asarray(verts, float)
    back = verts[(verts[:, 2] < 0) & (np.abs(verts[:, 0]) < .8 * -verts[:, 2])]
    heights = np.linspace(.96, back[:, 1].min(), 4)
    radii = [np.median(np.hypot(*back[np.argsort(np.abs(back[:, 1] - h))[:24]][:, [0, 2]].T)) for h in heights]
    drape = Drape("cape", "chest", (142, 180, 218), list(zip(heights.tolist(), map(float, radii))))

    writer = _Writer()
    writer.g, writer.bin = g, bytearray(binary)
    nodes, skin = writer.g["nodes"], writer.g["skins"][0]
    names = [nodes[joint]["name"] for joint in skin["joints"]]
    inverse = list(np.asarray(acc(skin["inverseBindMatrices"]), float).reshape(-1, 16))
    parent_rest = np.linalg.inv(inverse[names.index(drape.parent)].reshape(4, 4).T)
    for bones, points in drape.chains():
        above, rest = skin["joints"][names.index(drape.parent)], parent_rest
        for bone, (x, y, z) in zip(bones, points):
            own = np.eye(4)
            own[:3, 3] = x, z, -y
            local = np.linalg.inv(rest) @ own
            node = dict(name=bone, translation=local[:3, 3].tolist())
            if not np.allclose(local[:3, :3], np.eye(3), atol=1e-6):
                node["rotation"] = Rotation.from_matrix(local[:3, :3]).as_quat().tolist()
            nodes.append(node)
            nodes[above].setdefault("children", []).append(len(nodes) - 1)
            above, rest = len(nodes) - 1, own
            skin["joints"].append(above)
            names.append(bone)
            inverse.append(np.linalg.inv(own).T.reshape(16))
    skin["inverseBindMatrices"] = writer.add(np.asarray(inverse), "MAT4", 5126)

    tree, found = cKDTree(verts), 0
    for primitive in (p for mesh in writer.g["meshes"] for p in mesh["primitives"]):
        attributes = primitive["attributes"]
        position = np.asarray(acc(attributes["POSITION"]), float)
        joints = np.array(acc(attributes["JOINTS_0"])).astype(np.uint16)
        weights = np.array(acc(attributes["WEIGHTS_0"]), np.float32)
        chest = np.where(joints == names.index(drape.parent), weights, 0).sum(1) > .99
        for i in np.flatnonzero((tree.query(position)[0] < 1e-4) & chest & (position[:, 2] < 0)):
            pairs = drape.weights((position[i, 0], -position[i, 2], position[i, 1]))
            pairs = sorted(pairs, key=lambda pair: -pair[1])[:4]
            total = sum(weight for _, weight in pairs)
            joints[i], weights[i] = 0, 0
            for slot, (bone, weight) in enumerate(pairs):
                joints[i, slot], weights[i, slot] = names.index(bone), weight / total
            found += 1
        attributes["JOINTS_0"] = writer.add(joints, "VEC4", 5123, 34962)
        attributes["WEIGHTS_0"] = writer.add(weights, "VEC4", 5126, 34962)
    if not found:
        raise ValueError(f"{path}: found none of the cape's vertices")
    actor_kinds._drop_unused(writer)
    writer.save(str(path))
