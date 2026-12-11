#!/usr/bin/env python3
"""
Importa el dron del comisario de pista (.obj exportado de Rhino, 53 piezas sin materiales) al formato
JSON de malla del juego (el mismo de CarModelLibrary), reduciendo polígonos para Quest.

- Asigna a cada pieza un material del juego (PARTS): blanco, ambar (franja), oscuro, metal, ojo (luz), pala.
- Separa las palas y tapas de los 3 rotores en mallas propias, centradas en su eje, para hacerlas girar.
- Pasa a ejes de Unity: el ojo del dron mira hacia +Z (reflexión, así que se invierte el orden de los
  triángulos). Origen en el centro de la esfera. Escala para que el dron mida --width metros de ancho.
- Superficies abiertas (sin volumen) por las dos caras, como en Rhino.

Uso:
  python3 -I import_obj_drone.py DRON.obj --width 0.20
"""
import argparse
import json
import os

import numpy as np
import pyfqmr
import trimesh

# Rotores: centro en ejes del .obj, piezas fijas (soportes, motor) y piezas que giran.
ROTORS = [
    {"center": (24.0, -4.3), "spin": [4, 5, 6, 7, 9, 10, 11, 12, 13, 52, 53], "fixed": [2, 3, 8], "arm": 14},
    {"center": (10.8, -4.3), "spin": [17, 18, 19, 20, 22, 23, 24, 25, 26, 50, 51], "fixed": [15, 16, 21], "arm": 27},
    {"center": (17.4, 6.9), "spin": [30, 31, 32, 33, 34, 36, 38, 40, 42, 48, 49], "fixed": [35, 41, 39], "arm": 37},
]
SPHERE = 28
# Material de cada pieza.
PARTS = {SPHERE: "white", 44: "accent", 1: "dark", 29: "dark", 46: "eye", 43: "metal", 47: "metal", 45: "dark"}
for r in ROTORS:
    PARTS[r["arm"]] = "white"
    a, b, c = r["fixed"]
    PARTS[a] = "dark"      # soportes del motor dentro del carenado
    PARTS[b] = "dark"      # base del motor
    PARTS[c] = "metal"     # motor
    for k in r["spin"]:
        PARTS[k] = "metal"
    for k in r["spin"][-2:]:
        PARTS[k] = "blade"  # las dos palas curvas
# Triángulos objetivo por pieza (las tapas esféricas del rotor traen 16 000 cada una).
BUDGET = {SPHERE: 4000, 44: 2000, 1: 500, 29: 500, 46: 600, 43: 300, 47: 500, 45: 200}
DEFAULT_BUDGET = 400


def load_obj(path):
    txt = open(path).read().replace("\\\n", " ")
    V, groups, cur = [], {}, None
    for line in txt.split("\n"):
        if line.startswith("v "):
            V.append([float(x) for x in line.split()[1:4]])
        elif line.startswith("g "):
            cur = int(line.split()[1].split("_")[1])
            groups.setdefault(cur, [])
        elif line.startswith("f "):
            idx = [int(t.split("/")[0]) for t in line.split()[1:]]
            idx = [i - 1 if i > 0 else len(V) + i for i in idx]
            for k in range(1, len(idx) - 1):
                groups[cur].append([idx[0], idx[k], idx[k + 1]])
    V = np.array(V)
    out = {}
    for k, f in groups.items():
        f = np.array(f)
        u, inv = np.unique(f, return_inverse=True)
        out[k] = (V[u], inv.reshape(-1, 3))
    return out


def reduce(v, f, target):
    m = trimesh.Trimesh(v, f, process=False)
    m.merge_vertices()
    closed = m.is_watertight
    if len(m.faces) > target:
        s = pyfqmr.Simplify()
        s.setMesh(m.vertices, m.faces)
        s.simplify_mesh(target_count=int(target), aggressiveness=7, preserve_border=True, max_iterations=300, verbose=False)
        rv, rf, _ = s.getMesh()
        m = trimesh.Trimesh(rv, rf, process=False)
    m = trimesh.graph.smooth_shade(m, angle=np.radians(35))
    return np.array(m.vertices), np.array(m.vertex_normals), np.array(m.faces), closed


# Piezas que son parte de la esfera: normales exactas de esfera (tras reducir, las calculadas se ven a facetas).
ON_SPHERE = {SPHERE, 44}


def build(parts, keys, origin, scale):
    """Une piezas por material. Devuelve vértices, normales y submallas (ejes de Unity)."""
    slots = {}
    radius = np.ptp(parts[SPHERE][0][:, 0]) / 2
    for k in keys:
        v, f = parts[k]
        rv, rn, rf, closed = reduce(v, f, BUDGET.get(k, DEFAULT_BUDGET))
        if k in ON_SPHERE:
            d = rv - origin
            r = np.linalg.norm(d, axis=1, keepdims=True)
            on = np.abs(r[:, 0] - radius) < radius * 0.02
            rn[on] = d[on] / r[on]
        # A ejes de Unity: z -> -z (el ojo mira a +Z); la reflexión invierte el orden de los triángulos.
        rv = (rv - origin) * scale * np.array([1, 1, -1])
        rn = rn * np.array([1, 1, -1])
        rf = rf[:, [0, 2, 1]]
        if not closed:
            rf = np.vstack([rf, rf[:, [0, 2, 1]] + len(rv)])
            rv = np.vstack([rv, rv])
            rn = np.vstack([rn, -rn])
        slots.setdefault(PARTS.get(k, "white"), []).append((rv, rn, rf))
    verts, norms, subs, base = [], [], [], 0
    for mat, ms in slots.items():
        tris = []
        for v, n, f in ms:
            verts.append(v)
            norms.append(n)
            tris.append(f + base)
            base += len(v)
        subs.append({"material": mat, "triangles": np.vstack(tris).reshape(-1).astype(int).tolist()})
    return np.vstack(verts), np.vstack(norms), subs


def write(path, name, v, n, subs, extra=None):
    data = {"name": name, "vertices": np.round(v, 6).reshape(-1).tolist(),
            "normals": np.round(n, 4).reshape(-1).tolist(), "submeshes": subs}
    data.update(extra or {})
    with open(path, "w") as fh:
        json.dump(data, fh, separators=(",", ":"))
    return sum(len(s["triangles"]) // 3 for s in subs)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("obj")
    ap.add_argument("--width", type=float, default=0.20, help="ancho total del dron en metros")
    ap.add_argument("--glb-preview", default=None)
    ap.add_argument("--out", default=os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "RailRush", "Resources", "RailRush", "Drone"))
    args = ap.parse_args()

    parts = load_obj(args.obj)
    allv = np.vstack([p[0] for p in parts.values()])
    sv = parts[SPHERE][0]
    origin = (sv.min(0) + sv.max(0)) / 2
    scale = args.width / np.ptp(allv[:, 0])
    os.makedirs(args.out, exist_ok=True)

    spinning = {k for r in ROTORS for k in r["spin"]}
    body_keys = sorted(k for k in parts if k not in spinning)
    bv, bn, bsubs = build(parts, body_keys, origin, scale)

    rotors_json, previews = [], [(bv, bn, bsubs)]
    total = 0
    for i, r in enumerate(ROTORS):
        ys = np.concatenate([parts[k][0][:, 1] for k in r["spin"]])
        c = np.array([r["center"][0], (ys.min() + ys.max()) / 2, r["center"][1]])
        # Centro exacto del eje: el de la tapa esférica del rotor.
        cap = parts[r["spin"][8]][0]
        c[0], c[2] = (cap.min(0)[0] + cap.max(0)[0]) / 2, (cap.min(0)[2] + cap.max(0)[2]) / 2
        rv, rn, rsubs = build(parts, r["spin"], c, scale)
        cu = (c - origin) * scale * np.array([1, 1, -1])
        name = f"drone_rotor_{i}"
        total += write(os.path.join(args.out, name + ".json"), name, rv, rn, rsubs)
        rotors_json.append({"x": round(float(cu[0]), 6), "y": round(float(cu[1]), 6), "z": round(float(cu[2]), 6), "width": 0.0, "mesh": name})
        previews.append((rv + cu, rn, rsubs))

    btris = write(os.path.join(args.out, "drone_body.json"), "drone_body", bv, bn, bsubs,
                  {"wheels": rotors_json, "wheelsOriented": True, "length": round(float(np.ptp(allv[:, 2]) * scale), 6)})
    print(f"dron: escala {scale:.6f}, ancho {args.width * 1000:.0f} mm, alto {np.ptp(allv[:, 1]) * scale * 1000:.0f} mm, "
          f"cuerpo {btris} triángulos, rotores {total} triángulos, fondo de la esfera y = {(sv.min(0)[1] - origin[1]) * scale * 1000:.1f} mm")

    if args.glb_preview:
        col = {"white": [240, 240, 236], "accent": [255, 179, 26], "dark": [30, 32, 38], "metal": [160, 165, 172],
               "eye": [41, 168, 255], "blade": [20, 20, 24]}
        meshes = []
        for v, n, subs in previews:
            for sm in subs:
                f = np.array(sm["triangles"]).reshape(-1, 3)
                m = trimesh.Trimesh(v * np.array([1, 1, -1]), f[:, [0, 2, 1]], vertex_normals=n * np.array([1, 1, -1]), process=False)
                m.visual = trimesh.visual.ColorVisuals(m, vertex_colors=np.tile(col[sm["material"]] + [255], (len(v), 1)))
                meshes.append(m)
        trimesh.Scene(meshes).export(args.glb_preview)


if __name__ == "__main__":
    main()
