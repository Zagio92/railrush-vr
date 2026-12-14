#!/usr/bin/env python3
"""
Mandos de Meta Quest 3 (Touch Plus) para las manos virtuales, desde los modelos de WebXR Input Profiles
(@webxr-input-profiles/assets, licencia MIT, perfil "meta-quest-touch-plus": left.glb y right.glb).

Por cada mano saca, al formato JSON de CarModelLibrary:
- quest_<mano>_body: carcasa y aro (fijo).
- quest_<mano>_<pieza>: gatillo, agarre, botones y joystick, cada uno en el marco de su nodo "_value" para animarlo.
- quest_<mano>_rig.json: postura mínima y máxima (posición y giro) de cada pieza, para interpolar con el mando real.
Textura quest_<mano>_atlas.png (1024) por mano.

El origen es la pose de agarre de WebXR, la misma que la pose de agarre de OpenXR que usa PlayerRig. Las dos usan -Z
hacia delante en mano derecha; en Unity (+Z delante, mano izquierda) se refleja Z: (x, y, -z) y giros (-x, -y, z, w).

Uso: python3 -I import_controllers.py carpeta_del_perfil
"""
import argparse
import json
import os
import struct

import numpy as np
import trimesh
from PIL import Image

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "RailRush", "Resources", "RailRush", "Controllers")

PARTS = {
    "trigger": ("trigger", "xr_standard_trigger_pressed"),
    "squeeze": ("squeeze", "xr_standard_squeeze_pressed"),
    "thumbstick": ("thumbstick", "xr_standard_thumbstick_pressed"),
}
BUTTONS = {"right": [("a_button", "primary"), ("b_button", "secondary")], "left": [("x_button", "primary"), ("y_button", "secondary")]}


def gltf_json(path):
    b = open(path, "rb").read()
    n = struct.unpack("<I", b[12:16])[0]
    return json.loads(b[20:20 + n])


def quat_mat(q):
    x, y, z, w = q
    return np.array([
        [1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
        [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
        [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def local(node):
    m = np.eye(4)
    if "matrix" in node:
        return np.array(node["matrix"]).reshape(4, 4).T
    r = node.get("rotation", [0, 0, 0, 1])
    s = node.get("scale", [1, 1, 1])
    m[:3, :3] = quat_mat(r) @ np.diag(s)
    m[:3, 3] = node.get("translation", [0, 0, 0])
    return m


def pose(node):
    t = node.get("translation", [0, 0, 0])
    r = node.get("rotation", [0, 0, 0, 1])
    return {"px": t[0], "py": t[1], "pz": -t[2], "rx": -r[0], "ry": -r[1], "rz": r[2], "rw": r[3]}


TEXTURE = ["quest_right_atlas"]


def export_mesh(name, geom, M):
    V = np.asarray(geom.vertices, np.float64)
    N = np.asarray(geom.vertex_normals, np.float64)
    UV = np.asarray(geom.visual.uv, np.float64)
    F = np.asarray(geom.faces, np.int64)
    V = (M[:3, :3] @ V.T).T + M[:3, 3]
    N = (M[:3, :3] @ N.T).T
    N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-12
    V[:, 2] *= -1
    N[:, 2] *= -1
    F = F[:, [0, 2, 1]]

    def flat(x, nd):
        return [round(float(v), nd) for v in np.asarray(x).ravel()]

    model = {"name": name, "vertices": flat(V, 6), "normals": flat(N, 4), "uvs": flat(UV, 5),
             "submeshes": [{"material": "texture", "triangles": [int(x) for x in F.ravel()]}],
             "texture": TEXTURE[0]}
    with open(os.path.join(OUT, name + ".json"), "w") as f:
        json.dump(model, f, separators=(",", ":"))
    return len(F)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("folder")
    args = ap.parse_args()
    os.makedirs(OUT, exist_ok=True)
    for hand in ("left", "right"):
        path = os.path.join(args.folder, hand + ".glb")
        j = gltf_json(path)
        scene = trimesh.load(path, process=False)
        nodes = j["nodes"]
        by_name = {n.get("name"): i for i, n in enumerate(nodes)}
        geom_of = lambda mesh_index: scene.geometry[j["meshes"][mesh_index]["name"]]  # noqa: E731
        rig = {"parts": []}
        TEXTURE[0] = f"quest_{hand}_atlas"  # cada mano lleva su textura (A/B en la derecha, X/Y en la izquierda)
        total = 0

        body = nodes[by_name["controller_mesh"]]
        total += export_mesh(f"quest_{hand}_body", geom_of(body["mesh"]), local(body))

        parts = [(k, v[0], v[1]) for k, v in PARTS.items()] + [(b, b, b + "_pressed") for b, _ in BUTTONS[hand]]
        inputs = {b: inp for b, inp in BUTTONS[hand]}
        inputs.update({"trigger": "trigger", "squeeze": "grip", "thumbstick": "stick"})
        for key, mesh_node, prefix in parts:
            mn = nodes[by_name[mesh_node]]
            # Del nodo de la malla al marco del nodo "_value" (en el joystick, a través de los ejes x e y sin giro).
            M = local(mn)
            if key == "thumbstick":
                for ax in ("xr_standard_thumbstick_yaxis_pressed_value", "xr_standard_thumbstick_xaxis_pressed_value"):
                    M = local(nodes[by_name[ax]]) @ M
            name = f"quest_{hand}_{key}"
            total += export_mesh(name, geom_of(mn["mesh"]), M)
            rig["parts"].append({"mesh": name, "input": inputs[key],
                                 "min": pose(nodes[by_name[prefix + "_min"]]), "max": pose(nodes[by_name[prefix + "_max"]])})
        with open(os.path.join(OUT, f"quest_{hand}_rig.json"), "w") as f:
            json.dump(rig, f, indent=1)
        print(hand, total, "triángulos")

        tex = next(iter(scene.geometry.values())).visual.material.baseColorTexture
        tex.convert("RGB").resize((1024, 1024), Image.LANCZOS).save(os.path.join(OUT, f"quest_{hand}_atlas.png"), optimize=True)


if __name__ == "__main__":
    main()
