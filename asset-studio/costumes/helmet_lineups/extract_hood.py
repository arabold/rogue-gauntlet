"""Harvest only the cloth from KayKit's CC0 Rogue_Hooded in the Studio hat frame."""

from pathlib import Path
import sys

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1]))
from core import hosts, mesh


def extract():
    """Split the green palette island at its skin seam and weld duplicate UV vertices."""
    gltf, _, read = mesh.read_glb(str(hosts.ADVENTURERS / "Rogue_Hooded.glb"))
    worlds = mesh._node_worlds(gltf)
    names = [node.get("name", "") for node in gltf["nodes"]]
    head = names.index("Rogue_Head_Hooded")
    verts, triangles = hosts._bind_pose(gltf, read, worlds, head)
    frame = hosts._hat_frame(worlds, names)
    local = (np.linalg.inv(frame) @ np.column_stack([verts, np.ones(len(verts))]).T).T[:, :3]
    primitive = gltf["meshes"][gltf["nodes"][head]["mesh"]]["primitives"][0]
    uv = read(primitive["attributes"]["TEXCOORD_0"])
    tiles = np.floor(uv[triangles].mean(axis=1) * (8, 4))
    cloth = triangles[(tiles == (1, 1)).all(axis=1)]
    if not len(cloth):
        raise ValueError("No cloth on the KayKit hood palette island")
    points = local[cloth.ravel()]
    _, keep, indices = np.unique(points.round(5), axis=0, return_index=True, return_inverse=True)
    np.savez_compressed(HERE / "rogue_cowl.npz", vertices=points[keep], faces=indices.reshape(-1, 3))


if __name__ == "__main__":
    extract()
