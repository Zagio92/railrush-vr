#!/usr/bin/env python3
"""
Importa un coche .glb "de CAD" (muchas piezas, materiales de color, jerarquía de nodos) al formato
JSON de malla del juego (CarModelLibrary), reduciendo polígonos para Quest.

- Aplana la jerarquía de nodos (trimesh), quita nodos de marcas (--drop, p. ej. "Emblem").
- Clasifica cada material en un hueco del juego: paint, accent, chrome, glass, tire, dark,
  lightFront, lightRear o un color fijo "rgb:RRGGBB" (reglas en MATERIAL_RULES / --rule).
- Separa las 4 ruedas (neumático + llanta + tapacubos) para que giren.
- Pasa a ejes de Unity: delante = +Z, arriba = +Y, derecha = +X (con reflexión, así que se invierte el orden de los triángulos).
- Escala para que el ancho sea --width metros, apoya en y = 0 y pone la guía delante del eje delantero.
- Reduce polígonos con pyfqmr (pip install pyfqmr trimesh) hasta --body-tris y --wheel-tris.

Uso:
  python3 import_glb_scene.py coche.glb nombre --forward +x --drop Emblem --width 0.060 \
      --rule "Translucent Glass Gold=lightFront" --rear-light-mat Crimson

Saeta 57 (roadster), tal como está en el repositorio:
  python3 -I import_glb_scene.py sputnikjfkennedy-car-4473.glb roadster --forward +x --drop Emblem \
      --rear-light-mat Crimson --drop-front-mat "Translucent Glass Gr" --body-tris 10000 \
      --min-part-tris 150 --procedural-tires --double-sided
"""
import argparse
import json
import os
import re

import numpy as np
import pyfqmr
import trimesh

# (patrón en el nombre del material, hueco). La primera coincidencia gana.
MATERIAL_RULES = [
    (r"good ?year|tire|tyre|rubber|0136_Charcoal", "tire"),
    (r"Glass Gold|Headlight", "lightFront"),
    (r"Translucent Glass|Glass|Windshield", "glass"),
    (r"Mirror|Chrome|Metal Silver|Aluminum|Steel|Metal", "chrome"),
    (r"0128_White|0129_WhiteSmoke|Color M01\b", "paint"),
    (r"MediumBlue|0103_Blue", "accent"),
    (r"Leather Blue", "rgb:1C2C66"),
    (r"Crimson", "rgb:C0102A"),
    (r"^\*$", "rgb:A3000B"),
    (r"DarkRed|Color A08|Color L16", "rgb:5A0A0A"),
    (r"Suede Brown|SaddleBrown|Wood", "rgb:5A3A22"),
    (r"Color C03", "rgb:C8A060"),
    (r"Carpet|Perforated|Suede|Fabric|Asphalt|gauges|speedometer|radio|vt00|Color M0[0568]|Charcoal|DarkGray|Lime|Green|Olive|0020_Red|Carbon", "dark"),
]


def classify(name, extra):
    name = name or ""
    for pat, slot in extra + MATERIAL_RULES:
        if re.search(pat, name, re.I):
            return slot
    return "dark"


def ancestors(graph, node):
    parents = graph.transforms.parents
    out = []
    while node in parents:
        node = parents[node]
        out.append(node)
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("glb")
    ap.add_argument("name")
    ap.add_argument("--width", type=float, default=0.060)
    ap.add_argument("--forward", default="+x", help="eje glTF que apunta hacia delante (+x, -x, +z, -z)")
    ap.add_argument("--drop", action="append", default=[], help="quita nodos cuyo nombre (o el de un padre) contenga esto")
    ap.add_argument("--rule", action="append", default=[], help="regla extra 'patron=hueco'")
    ap.add_argument("--rear-light-mat", default=None, help="material que, en la cola del coche, son los pilotos")
    ap.add_argument("--front-light-mat", default=None, help="material que, en el morro del coche, son los faros (p. ej. sus cristales)")
    ap.add_argument("--drop-front-mat", default=None, help="material que se quita en el morro (p. ej. las tapas de cristal de los faros)")
    ap.add_argument("--min-part-tris", type=int, default=500, help="ninguna pieza baja de estos triángulos (si los tenía)")
    ap.add_argument("--double-sided", action="store_true", help="las superficies abiertas se ven por las dos caras (materiales doubleSided del original)")
    ap.add_argument("--procedural-tires", action="store_true", help="sustituye los neumáticos por unos de revolución perfectamente redondos")
    ap.add_argument("--body-tris", type=int, default=9000)
    ap.add_argument("--wheel-tris", type=int, default=500)
    ap.add_argument("--min-size", type=float, default=0.012, help="quita piezas más pequeñas que esto (fracción del largo)")
    ap.add_argument("--glb-preview", default=None, help="guarda también un .glb de vista previa")
    ap.add_argument("--out", default=os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "RailRush", "Resources", "RailRush", "Cars"))
    args = ap.parse_args()
    extra = [tuple(r.split("=", 1)) for r in args.rule]

    sc = trimesh.load(args.glb, force="scene")
    g = sc.graph

    # glTF -> Unity: elegimos ejes para que delante sea +Z, arriba +Y y derecha +X.
    # En glTF (mano derecha) derecha = delante × arriba.
    f = {"+x": np.array([1, 0, 0]), "-x": np.array([-1, 0, 0]), "+z": np.array([0, 0, 1]), "-z": np.array([0, 0, -1])}[args.forward]
    up = np.array([0, 1, 0])
    right = np.cross(f, up)
    M = np.vstack([right, up, f]).astype(float)  # fila i = eje de Unity i expresado en glTF

    parts = []
    for node in g.nodes_geometry:
        names = [node] + ancestors(g, node)
        if any(any(d.lower() in (n or "").lower() for d in args.drop) for n in names):
            continue
        T, geom = g[node]
        m = sc.geometry[geom]
        if not isinstance(m, trimesh.Trimesh) or len(m.faces) == 0:
            continue
        v = trimesh.transform_points(m.vertices, T) @ M.T
        mat = getattr(getattr(m.visual, "material", None), "name", "") or ""
        faces = np.asarray(m.faces)
        # Normales originales del modelo (las del autor, mejores que recalcularlas).
        nrm = None
        if len(m.vertex_normals) == len(m.vertices):
            R = np.linalg.inv(T[:3, :3]).T
            nrm = (np.asarray(m.vertex_normals) @ R.T) @ M.T
            nrm /= np.maximum(1e-9, np.linalg.norm(nrm, axis=1))[:, None]
        if np.linalg.det(T[:3, :3]) < 0:  # nodo reflejado (p. ej. el lado izquierdo copiado del derecho)
            faces = faces[:, [0, 2, 1]]
        parts.append({"v": v, "f": faces, "n": nrm, "mat": mat, "slot": classify(mat, extra)})

    allv = np.vstack([p["v"] for p in parts])
    lo, hi = allv.min(0), allv.max(0)
    length = hi[2] - lo[2]

    # Ruedas: los neumáticos dan centro y radio.
    tires = [p for p in parts if p["slot"] == "tire"]
    centers = []
    for p in tires:
        c = (p["v"].min(0) + p["v"].max(0)) / 2
        r = (p["v"][:, 1].max() - p["v"][:, 1].min()) / 2
        for w in centers:
            if np.linalg.norm(w["c"][[1, 2]] - c[[1, 2]]) < r * 0.5 and abs(w["c"][0] - c[0]) < r:
                w["parts"].append(p)
                w["lo"] = np.minimum(w["lo"], p["v"].min(0))
                w["hi"] = np.maximum(w["hi"], p["v"].max(0))
                break
        else:
            centers.append({"c": c, "r": r, "parts": [p], "lo": p["v"].min(0), "hi": p["v"].max(0)})
    for w in centers:
        w["c"] = (w["lo"] + w["hi"]) / 2
        w["r"] = (w["hi"][1] - w["lo"][1]) / 2
    print(f"{len(centers)} ruedas:", [np.round(w["c"], 1).tolist() for w in centers])

    body_parts = []
    for p in parts:
        if p["slot"] == "tire":
            continue
        pl, ph = p["v"].min(0), p["v"].max(0)
        owner = None
        for w in centers:
            m = w["r"] * 0.15
            if np.all(pl[1:] >= w["lo"][1:] - m) and np.all(ph[1:] <= w["hi"][1:] + m) \
                    and pl[0] >= w["lo"][0] - w["r"] * 0.6 and ph[0] <= w["hi"][0] + w["r"] * 0.6:
                owner = w
                break
        if owner is not None:
            owner["parts"].append(p)
            continue
        if np.linalg.norm(ph - pl) < args.min_size * length:
            continue
        body_parts.append(p)

    # Pilotos traseros: el material indicado, sólo en el último 15 % del coche.
    if args.rear_light_mat:
        for p in body_parts:
            if re.search(args.rear_light_mat, p["mat"], re.I) and p["v"][:, 2].max() < lo[2] + length * 0.15:
                p["slot"] = "lightRear"
    if args.drop_front_mat:
        # Tapas de cristal de los faros: opacas taparían la lámpara (no usamos transparencias en Quest).
        body_parts = [p for p in body_parts
                      if not (re.search(args.drop_front_mat, p["mat"], re.I) and p["v"][:, 2].mean() > hi[2] - length * 0.2)]
    if args.front_light_mat:
        for p in body_parts:
            if re.search(args.front_light_mat, p["mat"], re.I) and p["v"][:, 2].mean() > hi[2] - length * 0.2:
                p["slot"] = "lightFront"

    # Escala y suelo.
    width = hi[0] - lo[0]
    s = args.width / width
    ground = lo[1]
    cx = (lo[0] + hi[0]) / 2
    offset = np.array([cx, ground, 0.0])

    def budget(plist, target):
        """Reparte el presupuesto de triángulos según la superficie de cada pieza (lo grande y visible
        conserva su detalle; los tornillos y piezas pequeñas con miles de triángulos se reducen)."""
        areas = np.array([max(1e-12, trimesh.Trimesh(p["v"], p["f"], process=False).area) for p in plist])
        orig = np.array([len(p["f"]) for p in plist], dtype=float)
        if orig.sum() <= target:
            return orig.astype(int)
        alloc = np.zeros(len(plist))
        free = np.ones(len(plist), bool)
        left = float(target)
        for _ in range(20):  # quien no necesita todo lo suyo cede el sobrante a los demás
            share = left * areas / areas[free].sum()
            capped = free & (share >= orig)
            if not capped.any():
                alloc[free] = np.maximum(np.minimum(share[free], orig[free]), np.minimum(orig[free], args.min_part_tris))
                break
            alloc[capped] = orig[capped]
            left -= orig[capped].sum()
            free &= ~capped
        return alloc.astype(int)

    def part_mesh(p, n_target):
        """Pieza reducida (si hace falta) con sus normales. Los bordes se conservan para no abrir costuras."""
        if n_target >= len(p["f"]) and p["n"] is not None:
            return p["v"], p["n"], p["f"]
        m = trimesh.Trimesh(p["v"], p["f"], process=False)
        # Soldar por posición (las normales y UV partidas de origen impiden reducir).
        m.merge_vertices(merge_tex=True, merge_norm=True)
        diag = np.linalg.norm(m.bounds[1] - m.bounds[0])
        small = diag < 0.08 * length  # en piezas pequeñas una costura abierta no se ve
        if len(m.faces) > n_target:
            sm = pyfqmr.Simplify()
            sm.setMesh(m.vertices, m.faces)
            sm.simplify_mesh(target_count=int(n_target), aggressiveness=7, preserve_border=not small, max_iterations=300, verbose=False)
            v, f, _ = sm.getMesh()
            if os.environ.get("RR_DEBUG"):
                print(f"   {p['mat'][:28]:28s} {len(p['f']):6d} -> objetivo {int(n_target):6d} -> {len(f):6d}")
            m = trimesh.Trimesh(v, f, process=False)
        m = trimesh.graph.smooth_shade(m, angle=np.radians(35))
        # Con el orden de glTF en ejes reflejados, las normales de trimesh salen hacia dentro.
        return m.vertices, -m.vertex_normals, m.faces

    def is_open(p):
        m = trimesh.Trimesh(p["v"], p["f"], process=False)
        m.merge_vertices(merge_tex=True, merge_norm=True)
        return not m.is_watertight

    def group(plist, target):
        """Reduce cada pieza por separado y las une por hueco de material: (vértices, normales, submallas)."""
        alloc = budget(plist, target)
        for j, p in enumerate(plist):
            if p["slot"] in ("lightFront", "lightRear") or p.get("keep"):
                alloc[j] = len(p["f"])  # faros, pilotos y piezas marcadas: sin reducir
        slots = {}
        for p, n_t in zip(plist, alloc):
            v, n, f = part_mesh(p, n_t)
            if args.double_sided and p["slot"] != "glass" and not p.get("closed", False) and is_open(p):
                # Superficie abierta (chapa de una sola cara, como el interior de una puerta o la copa de
                # un faro): el modelo original se dibuja por las dos caras. Unity oculta las caras traseras,
                # así que se añade la cara de atrás con la normal invertida. El cristal se queda de una cara:
                # por dentro se vería como una cúpula opaca.
                f = np.vstack([f, np.asarray(f)[:, [0, 2, 1]] + len(v)])
                v = np.vstack([v, v])
                n = np.vstack([n, -np.asarray(n)])
            slots.setdefault(p["slot"], []).append((v, n, f))
        verts, norms, subs = [], [], []
        base = 0
        for slot, ms in slots.items():
            tris = []
            for v, n, f in ms:
                # Reflexión de ejes: se invierte el orden de los triángulos para Unity.
                tris.append(np.asarray(f)[:, [0, 2, 1]] + base)
                verts.append(v)
                norms.append(n)
                base += len(v)
            subs.append({"material": slot, "triangles": np.vstack(tris).reshape(-1).astype(int).tolist()})
        return np.vstack(verts), np.vstack(norms), subs

    os.makedirs(args.out, exist_ok=True)
    bv, bn, bsubs = group(body_parts, args.body_tris)
    bv = (bv - offset) * s
    zs = bv[:, 2]

    def with_lathe_tire(w):
        """Cambia los anillos exteriores de la rueda (neumático) por un neumático de revolución:
        redondo de verdad, con hombros redondeados, y deja la llanta y el tapacubos originales."""
        c, r = w["c"], w["r"]
        tire = [p for p in w["parts"] if np.ptp(p["v"][:, 1]) > 1.7 * r]
        rest = [p for p in w["parts"] if np.ptp(p["v"][:, 1]) <= 1.7 * r]
        for p in rest:
            p["keep"] = True  # la llanta se ve de cerca: sin reducir
        x0 = min(p["v"][:, 0].min() for p in tire) - c[0]
        x1 = max(p["v"][:, 0].max() for p in tire) - c[0]
        rim_r = max((np.ptp(p["v"][:, 1]) / 2 for p in rest), default=r * 0.65)
        R, Ri, W = r, rim_r * 0.97, x1 - x0
        rho = min(W * 0.3, (R - Ri) * 0.45)  # radio del hombro
        # Perfil (x, radio) de dentro a fuera por un flanco, la banda y el otro flanco.
        prof = [(x0, Ri), (x0, R - rho)]
        for k in range(1, 6):
            a = np.pi / 2 * k / 5
            prof.append((x0 + rho - rho * np.cos(a), R - rho + rho * np.sin(a)))
        for k in range(0, 6):
            a = np.pi / 2 * k / 5
            prof.append((x1 - rho + rho * np.sin(a), R - rho + rho * np.cos(a)))
        prof.append((x1, Ri))
        prof = np.array(prof)
        # Normales del perfil (hacia fuera del neumático).
        pn = []
        for j, (x, rr) in enumerate(prof):
            if j == 0 or j == len(prof) - 1:
                pn.append((-1.0 if j == 0 else 1.0, 0.0))
                continue
            if rr < R - rho - 1e-9:
                pn.append((-1.0 if x < (x0 + x1) / 2 else 1.0, 0.0))
            else:
                cx = x0 + rho if x < (x0 + x1) / 2 else x1 - rho
                cx = min(max(x, x0 + rho), x1 - rho) if x0 + rho <= x <= x1 - rho else cx
                d = np.array([x - cx, rr - (R - rho)])
                pn.append(tuple(d / max(1e-12, np.linalg.norm(d))))
        seg = 64
        verts, norms, faces = [], [], []
        # Cada tramo del perfil con sus propios vértices (aristas duras entre flanco y hombro, no).
        for j in range(len(prof) - 1):
            for t in range(seg + 1):
                th = 2 * np.pi * t / seg
                cs, sn = np.cos(th), np.sin(th)
                for q in (j, j + 1):
                    x, rr = prof[q]
                    nx, nr = pn[q]
                    # Los flancos son planos: su normal es la del flanco aunque el punto sea del hombro.
                    if j == 0 or j == len(prof) - 2:
                        nx, nr = (-1.0, 0.0) if j == 0 else (1.0, 0.0)
                    verts.append((c[0] + x, c[1] + rr * cs, c[2] + rr * sn))
                    norms.append((nx, nr * cs, nr * sn))
            base = len(verts) - 2 * (seg + 1)
            for t in range(seg):
                a, b = base + 2 * t, base + 2 * t + 1
                a2, b2 = base + 2 * (t + 1), base + 2 * (t + 1) + 1
                faces += [(a, b, b2), (a, b2, a2)]
        verts, norms, faces = np.array(verts), np.array(norms), np.array(faces)
        # Orden: group() invierte los triángulos para Unity, así que aquí deben quedar al revés
        # (producto vectorial opuesto a la normal).
        v0, v1, v2 = verts[faces[:, 0]], verts[faces[:, 1]], verts[faces[:, 2]]
        fn = np.cross(v1 - v0, v2 - v0)
        flip = (fn * norms[faces].sum(1)).sum(1) > 0
        faces[flip] = faces[flip][:, [0, 2, 1]]
        print(f"   neumático de revolución: R {R * s * 1000:.1f} mm, llanta {Ri * s * 1000:.1f} mm, ancho {W * s * 1000:.1f} mm")
        return rest + [{"v": verts, "f": faces, "n": norms, "mat": "tire", "slot": "tire", "keep": True, "closed": True}]

    wheels_json = []
    front_axle = None
    wheel_r = 0.0
    previews = []
    wheel_norms = []
    for i, w in enumerate(sorted(centers, key=lambda w: (w["c"][2], w["c"][0]))):
        wparts = w["parts"]
        if args.procedural_tires:
            wparts = with_lathe_tire(w)
        wv, wn, wsubs = group(wparts, args.wheel_tris)
        c = w["c"]
        wv = (wv - c) * s
        cu = (c - offset) * s
        name = f"{args.name}_wheel_{i}"
        with open(os.path.join(args.out, name + ".json"), "w") as fh:
            json.dump({"name": name, "vertices": np.round(wv, 6).reshape(-1).tolist(),
                       "normals": np.round(wn, 4).reshape(-1).tolist(), "submeshes": wsubs}, fh, separators=(",", ":"))
        wheels_json.append({"x": round(float(cu[0]), 6), "y": round(float(cu[1]), 6), "z": round(float(cu[2]), 6), "width": 0.0, "mesh": name})
        wheel_r = max(wheel_r, w["r"] * s)
        front_axle = cu[2] if front_axle is None else max(front_axle, cu[2])
        previews.append((wv + cu, wsubs))
        wheel_norms.append(wn)

    model = {
        "name": args.name + "_body",
        "vertices": np.round(bv, 6).reshape(-1).tolist(),
        "normals": np.round(bn, 4).reshape(-1).tolist(),
        "submeshes": bsubs,
        "wheelsOriented": True,
        "wheels": wheels_json,
        "guideZ": round(float(front_axle) + 0.010, 5),
        "wheelRadius": round(float(wheel_r), 6),
        "length": round(float(zs.max() - zs.min()), 6),
    }
    with open(os.path.join(args.out, args.name + "_body.json"), "w") as fh:
        json.dump(model, fh, separators=(",", ":"))

    btris = sum(len(sm["triangles"]) // 3 for sm in bsubs)
    print(f"{args.name}: escala {s:.6f}, largo {model['length'] * 1000:.0f} mm, ancho {args.width * 1000:.0f} mm, "
          f"alto {bv[:, 1].max() * 1000:.0f} mm, carrocería {len(bv)} vért. / {btris} triángulos, "
          f"{len(wheels_json)} ruedas, radio {wheel_r * 1000:.1f} mm, guía z = {model['guideZ'] * 1000:.0f} mm, "
          f"huecos {[sm['material'] for sm in bsubs]}")

    if args.glb_preview:
        # Vista previa: vuelve a glTF (deshace la reflexión) con colores aproximados.
        col = {"paint": [235, 235, 232], "accent": [20, 40, 200], "chrome": [200, 200, 205], "glass": [20, 30, 40],
               "tire": [15, 15, 15], "dark": [25, 25, 28], "lightFront": [255, 245, 200], "lightRear": [255, 30, 20]}
        meshes = []
        norms_of = {id(bv): bn}
        for (pv, _), wn in zip(previews, wheel_norms):
            norms_of[id(pv)] = wn
        Minv = M  # Unity -> glTF: v_gltf = v_unity @ M
        for verts, subs in [(bv, bsubs)] + previews:
            for sm in subs:
                tri = np.array(sm["triangles"]).reshape(-1, 3)[:, [0, 2, 1]]
                used = np.unique(tri)
                remap = np.full(len(verts), -1)
                remap[used] = np.arange(len(used))
                m = trimesh.Trimesh(verts[used] @ Minv, remap[tri], process=False)
                m.vertex_normals = norms_of[id(verts)][used] @ Minv
                c = col.get(sm["material"]) or [int(sm["material"][4 + i:6 + i], 16) for i in (0, 2, 4)]
                m.visual.face_colors = c + [255]
                meshes.append(m)
        trimesh.Scene(meshes).export(args.glb_preview)


if __name__ == "__main__":
    main()
