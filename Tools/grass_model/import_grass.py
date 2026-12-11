#!/usr/bin/env python3
"""
Prepara las matas de hierba de Pixabay que pasó Sergio (grass1.glb: hojas rectas; grass2.glb: espiga tipo arroz)
para el césped del decorado, al formato de CarModelLibrary (Resources/RailRush/Grass).

- Une las submallas visibles en dos: "grass" (hojas) y "tips" (espigas y hojas claras); quita las que son
  invisibles (alfa 0).
- Mata de 1 m de alto con la base en el origen (el juego la escala a 1-2 cm).
- Dos niveles de detalle: LOD0 (el modelo, simplificado si pasa de --max0 triángulos) y LOD1 (muy simple).
- Normales inclinadas hacia arriba: las hojas finas se iluminan como una mata y no parpadean.
- Pasa de glTF (mano derecha) a Unity (mano izquierda) invirtiendo X y el orden de los triángulos.

Uso:
  python3 import_grass.py grass1.glb grass1 --max0 200 --lod1 40
  python3 import_grass.py grass2.glb grass2 --max0 500 --lod1 120

Necesita numpy, trimesh y pyfqmr.
"""
import argparse
import json
import os

import numpy as np
import pyfqmr
import trimesh

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "RailRush", "Resources", "RailRush", "Grass"))


def flat(a, nd):
    return [round(float(x), nd) for x in np.asarray(a).ravel()]


def load_parts(path):
    sc = trimesh.load(path)
    parts = {"grass": [], "tips": []}
    for node in sc.graph.nodes_geometry:
        T, gname = sc.graph[node]
        g = sc.geometry[gname].copy()
        g.apply_transform(T)
        m = g.visual.material
        color = np.array(getattr(m, "baseColorFactor", [255, 255, 255, 255]), float)
        if color.max() > 1.0:
            color = color / 255.0
        if color[3] < 0.05:
            continue  # submalla invisible
        light = color[:3].mean() > 0.3
        parts["tips" if light else "grass"].append(trimesh.Trimesh(g.vertices, g.faces, process=True))
    return {k: trimesh.util.concatenate(v) for k, v in parts.items() if v}


def simplify(mesh, target):
    if len(mesh.faces) <= target:
        return np.asarray(mesh.vertices), np.asarray(mesh.faces)
    s = pyfqmr.Simplify()
    s.setMesh(np.asarray(mesh.vertices, np.float64), np.asarray(mesh.faces, np.int32))
    s.simplify_mesh(target_count=target, aggressiveness=7, preserve_border=False, verbose=0)
    v, f, _ = s.getMesh()
    return np.asarray(v), np.asarray(f)


def write(path, name, parts, budget):
    total = sum(len(m.faces) for m in parts.values())
    V, N, subs = [], [], {}
    off = 0
    for key, m in parts.items():
        v, f = simplify(m, max(8, int(budget * len(m.faces) / total)))
        tm = trimesh.Trimesh(v, f, process=False)
        n = tm.vertex_normals
        up = np.array([0.0, 1.0, 0.0])
        n = n * np.sign((n @ up) + 1e-6)[:, None]  # hacia arriba (doble cara)
        n = 0.45 * n + 0.55 * up
        n /= np.linalg.norm(n, axis=1)[:, None]
        V.append(v)
        N.append(n)
        subs[key] = f + off
        off += len(v)
    V = np.vstack(V)
    N = np.vstack(N)
    V[:, 0] *= -1
    N[:, 0] *= -1
    data = {"name": name, "vertices": flat(V, 5), "normals": flat(N, 3),
            "submeshes": [{"material": k, "triangles": [int(x) for x in t[:, [0, 2, 1]].ravel()]} for k, t in subs.items()]}
    with open(path, "w") as fh:
        json.dump(data, fh, separators=(",", ":"))
    return sum(len(t) for t in subs.values())


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("glb")
    ap.add_argument("name")
    ap.add_argument("--out", default=DEFAULT_OUT)
    ap.add_argument("--max0", type=int, default=300)
    ap.add_argument("--lod1", type=int, default=60)
    args = ap.parse_args()
    os.makedirs(args.out, exist_ok=True)
    parts = load_parts(args.glb)
    allv = np.vstack([m.vertices for m in parts.values()])
    base = allv[allv[:, 1] < allv[:, 1].min() + 0.05 * np.ptp(allv[:, 1])]
    shift = np.array([base[:, 0].mean(), allv[:, 1].min(), base[:, 2].mean()])
    h = np.ptp(allv[:, 1])
    for m in parts.values():
        m.vertices = (m.vertices - shift) / h
    t0 = write(os.path.join(args.out, args.name + "_lod0.json"), args.name + "_lod0", parts, args.max0)
    t1 = write(os.path.join(args.out, args.name + "_lod1.json"), args.name + "_lod1", parts, args.lod1)
    print(f"{args.name}: LOD0 {t0} triángulos, LOD1 {t1}; partes {list(parts)}")


if __name__ == "__main__":
    main()
