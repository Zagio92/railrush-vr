#!/usr/bin/env python3
"""
Rocas de Poly Haven (CC0) para el diorama del Rally de la Sierra: glTF a 1k -> modelo de RailRush (JSON de
CarModelLibrary) con su textura de color y su mapa de normales, reducido a unos cientos de triángulos.

Cada roca se normaliza: ancho máximo en planta = 1 (el juego la escala al radio que quiera), base en y = 0 y centrada.
Salida en Assets/RailRush/Resources/RailRush/Rocks/<nombre>.json, <nombre>_atlas.png y <nombre>_normal.png.

Uso: python3 -I import_rocks.py carpeta_gltf nombre [--tris 700] [--tex 512]
"""
import argparse
import json
import os
import sys

import numpy as np
import trimesh
from PIL import Image

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "car_model"))
from import_glb_textured import decimate, corner_normals, split_corners  # noqa: E402

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "RailRush", "Resources", "RailRush", "Rocks")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("folder")
    ap.add_argument("name")
    ap.add_argument("--tris", type=int, default=700)
    ap.add_argument("--tex", type=int, default=512)
    args = ap.parse_args()
    gltf = [f for f in os.listdir(args.folder) if f.endswith(".gltf")][0]
    mesh = trimesh.load(os.path.join(args.folder, gltf), force="mesh", process=False)
    V = np.asarray(mesh.vertices, dtype=np.float64)
    F = np.asarray(mesh.faces, dtype=np.int64)
    UV = np.asarray(mesh.visual.uv, dtype=np.float64)
    mat = mesh.visual.material

    # Normalizar: centrada en planta, base en 0, ancho máximo 1.
    V = V - np.array([(V[:, 0].max() + V[:, 0].min()) / 2, V[:, 1].min(), (V[:, 2].max() + V[:, 2].min()) / 2])
    s = 1.0 / max(np.ptp(V[:, 0]), np.ptp(V[:, 2]))
    V *= s

    v2, f2, w2 = decimate(V, F, UV[F], args.tris, keep_border=False)
    n2, _ = corner_normals(v2, f2, 70.0)
    pv, pn, puv, tri = split_corners(v2, f2, w2, n2)
    # glTF (diestro) -> Unity (zurdo): reflejar X e invertir el orden de los triángulos.
    pv = np.stack([-pv[:, 0], pv[:, 1], pv[:, 2]], 1)
    pn = np.stack([-pn[:, 0], pn[:, 1], pn[:, 2]], 1)
    tri = tri[:, [0, 2, 1]]

    os.makedirs(OUT, exist_ok=True)
    size = (args.tex, args.tex)
    mat.baseColorTexture.convert("RGB").resize(size, Image.LANCZOS).save(os.path.join(OUT, f"{args.name}_atlas.png"), optimize=True)
    mat.normalTexture.convert("RGB").resize(size, Image.LANCZOS).save(os.path.join(OUT, f"{args.name}_normal.png"), optimize=True)

    def flat(x, nd):
        return [round(float(v), nd) for v in np.asarray(x).ravel()]

    model = {"name": args.name, "vertices": flat(pv, 5), "normals": flat(pn, 4), "uvs": flat(puv, 5),
             "submeshes": [{"material": "texture", "triangles": [int(x) for x in tri.ravel()]}],
             "texture": f"{args.name}_atlas", "normalMap": f"{args.name}_normal"}
    with open(os.path.join(OUT, args.name + ".json"), "w") as f:
        json.dump(model, f, separators=(",", ":"))
    print(f"{args.name}: {len(F)} -> {len(tri)} triángulos, alto {pv[:, 1].max():.2f} (ancho 1)")


if __name__ == "__main__":
    main()
