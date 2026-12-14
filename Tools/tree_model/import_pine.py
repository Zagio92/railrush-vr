#!/usr/bin/env python3
"""
Prepara el pino de Pixabay ("Large Dense Pine Tree", de BlenderTimer: pine-tree-nature-large-dense-6099) para Quest.

El original tiene unos 82 000 triángulos (54 600 de ramas y 14 000 tarjetas de hojas). En la mesa hay cientos de
árboles, así que se generan tres niveles de detalle que el juego elige según la distancia a la cámara:

- LOD0 (cerca):    tronco y ramas simplificados + las tarjetas de hojas de fuera, algo más grandes para tapar igual.
- LOD1 (media):    tronco muy simple + menos tarjetas, más grandes.
- LOD2 (lejos):    dos planos cruzados con una foto del árbol (impostor), 4 triángulos.

Cada LOD tiene tres submallas: "bark", "leaves" y "leavesSnow". Las tarjetas más horizontales van en
"leavesSnow": en el rally de nieve llevan la textura nevada y en el resto de circuitos la normal.

Salida (formato de CarModelLibrary) en --out (por defecto Assets/RailRush/Resources/RailRush/Trees):
  pine_lod0.json, pine_lod1.json, pine_lod2.json, pine_bark.png, pine_leaves.png, pine_leaves_snow.png
y, para hacer el impostor, pine_lod0.glb / pine_lod0_snow.glb en --preview (se renderizan aparte con three.js y
se guardan como pine_impostor.png / pine_impostor_snow.png con --impostor).

El árbol sale con 1 m de alto, el pie del tronco en el origen; el juego lo escala a la altura de cada árbol.
Pasa de glTF (mano derecha) a Unity (mano izquierda) invirtiendo X y el orden de los triángulos.

Uso:
  python3 import_pine.py pine.glb --preview /tmp/pine
  (renderizar los impostores)
  python3 import_pine.py pine.glb --impostor /tmp/pine/imp.png,/tmp/pine/imp_snow.png

Necesita numpy, scipy, trimesh, pyfqmr y Pillow.
"""
import argparse
import json
import os

import numpy as np
import pyfqmr
import trimesh
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "RailRush", "Resources", "RailRush", "Trees"))


def flat(a, nd):
    return [round(float(x), nd) for x in np.asarray(a).ravel()]


def load(path):
    sc = trimesh.load(path)
    bark = leaves = None
    for name, g in sc.geometry.items():
        m = g.visual.material
        if getattr(m, "alphaMode", None) == "MASK":
            leaves = g
        else:
            bark = g
    # Transformaciones de los nodos aplicadas (el árbol mide ~117 unidades).
    mats = {}
    for node in sc.graph.nodes_geometry:
        T, gname = sc.graph[node]
        mats[gname] = T
    def baked(g, name):
        g = g.copy()
        g.apply_transform(mats[name])
        return g
    names = {id(g): n for n, g in sc.geometry.items()}
    return baked(bark, names[id(bark)]), baked(leaves, names[id(leaves)])


def to_unity(V):
    V = np.array(V, dtype=np.float64)
    V[:, 0] = -V[:, 0]
    return V


def decimate(mesh, target):
    s = pyfqmr.Simplify()
    s.setMesh(np.asarray(mesh.vertices, dtype=np.float64), np.asarray(mesh.faces, dtype=np.int32))
    s.simplify_mesh(target_count=target, aggressiveness=7, preserve_border=False, verbose=0)
    v, f, _ = s.getMesh()
    return np.asarray(v), np.asarray(f)


def bark_lod(bark, target, keep):
    """
    Tronco y ramas: el original son ~1900 piezas sueltas (ramitas) que casi no se ven bajo las hojas. Se quedan
    las <keep> más largas (tronco y ramas principales) y se simplifican. Las UV se toman del vértice original más
    cercano.
    """
    merged = trimesh.Trimesh(bark.vertices, bark.faces, process=True)
    parts = merged.split(only_watertight=False)
    parts = sorted(parts, key=lambda p: -float(np.linalg.norm(np.ptp(p.vertices, axis=0))))[:keep]
    v, f = decimate(trimesh.util.concatenate(parts), target)
    from scipy.spatial import cKDTree
    uv_src = np.asarray(bark.visual.uv)
    _, nearest = cKDTree(np.asarray(bark.vertices)).query(v)
    uv = uv_src[nearest] * np.array([1.0, 2.0])  # KHR_texture_transform scale (1, 2) del original
    m = trimesh.Trimesh(v, f, process=False)
    return v, f, uv, m.vertex_normals


def cards(leaves):
    """Las hojas son tarjetas de 4 vértices (2 triángulos) seguidas."""
    V = np.asarray(leaves.vertices)
    F = np.asarray(leaves.faces)
    n = len(V) // 4
    quads = np.arange(n * 4).reshape(n, 4)
    centers = V[quads].mean(1)
    e1 = V[quads[:, 1]] - V[quads[:, 0]]
    e2 = V[quads[:, 3]] - V[quads[:, 0]]
    normals = np.cross(e1, e2)
    normals /= np.linalg.norm(normals, axis=1)[:, None] + 1e-12
    return quads, centers, normals


def pick_cards(quads, centers, count, rng):
    """Prefiere las tarjetas de fuera de la copa (las que se ven), con algo de azar para no dejar huecos."""
    h = centers[:, 1]
    r = np.hypot(centers[:, 0], centers[:, 2])
    bins = np.clip(((h - h.min()) / (np.ptp(h) + 1e-9) * 20).astype(int), 0, 19)
    rmax = np.array([np.percentile(r[bins == b], 95) if np.any(bins == b) else 1.0 for b in range(20)])
    outer = r / (rmax[bins] + 1e-9)
    score = outer + 0.6 * rng.random(len(r))
    return np.argsort(-score)[:count]


def leaves_lod(leaves, count, rng, snow_ny=0.2):
    quads, centers, normals = cards(leaves)
    V = np.asarray(leaves.vertices)
    UV = np.asarray(leaves.visual.uv)
    sel = pick_cards(quads, centers, count, rng)
    scale = np.sqrt(len(quads) / count) * 0.92  # tapan algo menos que todas juntas: la copa sigue siendo porosa
    out_v, out_uv, out_n, tri_leaf, tri_snow = [], [], [], [], []
    for qi in sel:
        q = quads[qi]
        c = centers[qi]
        base = len(out_v)
        for k in range(4):
            out_v.append(c + (V[q[k]] - c) * scale)
            out_uv.append(UV[q[k]])
            n = normals[qi]
            # Normal hacia fuera de la copa y algo hacia arriba: se iluminan como una masa, no como tarjetas sueltas.
            radial = np.array([c[0], 0.0, c[2]])
            radial = radial / (np.linalg.norm(radial) + 1e-9)
            nn = 0.55 * radial + 0.45 * np.array([0.0, 1.0, 0.0]) + 0.3 * n * np.sign(np.dot(n, radial) + 1e-9)
            out_n.append(nn / np.linalg.norm(nn))
        tris = [[base, base + 1, base + 2], [base, base + 2, base + 3]]
        (tri_snow if abs(normals[qi][1]) > snow_ny else tri_leaf).extend(tris)
    return np.array(out_v), np.array(out_uv), np.array(out_n), np.array(tri_leaf), np.array(tri_snow)


def build_lod(bark, leaves, bark_target, keep, card_count, rng):
    bv, bf, buv, bn = bark_lod(bark, bark_target, keep)
    lv, luv, ln, lt, ls = leaves_lod(leaves, card_count, rng)
    off = len(bv)
    V = np.vstack([bv, lv])
    UV = np.vstack([buv, luv])
    N = np.vstack([bn, ln])
    return V, UV, N, {"bark": bf, "leaves": lt + off, "leavesSnow": ls + off}


def normalize(V, N):
    # Pie del tronco en el origen y 1 m de alto.
    base = V[V[:, 1] < V[:, 1].min() + 0.02 * np.ptp(V[:, 1])]
    cx, cz = base[:, 0].mean(), base[:, 2].mean()
    V = V - np.array([cx, V[:, 1].min(), cz])
    return V / V[:, 1].max(), N


def write_json(path, name, V, UV, N, subs):
    Vu = to_unity(V)
    Nu = to_unity(N)
    data = {
        "name": name,
        "vertices": flat(Vu, 5), "normals": flat(Nu, 3), "uvs": flat(UV, 4),
        "submeshes": [{"material": k, "triangles": [int(x) for x in np.asarray(t)[:, [0, 2, 1]].ravel()]}
                      for k, t in subs.items() if len(t)],
    }
    with open(path, "w") as f:
        json.dump(data, f, separators=(",", ":"))
    return sum(len(t) for t in subs.values())


def dilate_rgba(img, passes=8):
    """Extiende el color de los bordes a los píxeles transparentes (sin halos oscuros al hacer mipmaps)."""
    a = np.asarray(img).astype(np.float32)
    rgb, al = a[..., :3], a[..., 3] > 8
    for _ in range(passes):
        acc = np.zeros_like(rgb)
        cnt = np.zeros(al.shape, np.float32)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                m = np.roll(np.roll(al, dy, 0), dx, 1)
                acc += np.roll(np.roll(rgb, dy, 0), dx, 1) * m[..., None]
                cnt += m
        fill = (~al) & (cnt > 0)
        rgb[fill] = acc[fill] / cnt[fill][:, None]
        al = al | fill
    a[..., :3] = rgb
    return Image.fromarray(a.astype(np.uint8), "RGBA")


def snow_texture(leaf_img, rng):
    a = np.asarray(leaf_img.convert("RGBA")).astype(np.float32) / 255.0
    h, w = a.shape[:2]
    noise = np.asarray(Image.fromarray((rng.random((h // 16, w // 16)) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)) / 255.0
    lum = a[..., :3].mean(-1)
    # Nieve sobre la parte clara de las acículas, a manchas.
    amount = np.clip(noise * 1.8 - 0.1 + lum * 0.9, 0, 1) ** 0.5
    snow = np.stack([0.92, 0.95, 1.0]) * (0.82 + 0.18 * lum[..., None] / max(lum.max(), 1e-3))
    a[..., :3] = a[..., :3] * (1 - amount[..., None]) + snow * amount[..., None]
    return Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8), "RGBA")


def preview_glb(path, V, UV, subs, bark_img, leaf_img):
    meshes = []
    for key, img in (("bark", bark_img), ("leaves", leaf_img), ("leavesSnow", leaf_img if isinstance(leaf_img, Image.Image) else leaf_img)):
        t = subs[key]
        if not len(t):
            continue
        img_use = img if key != "leavesSnow" else preview_glb.snow_img
        used = np.unique(t)
        remap = -np.ones(len(V), int)
        remap[used] = np.arange(len(used))
        m = trimesh.Trimesh(V[used], remap[t], process=False)
        mat = trimesh.visual.material.PBRMaterial(baseColorTexture=img_use, metallicFactor=0, roughnessFactor=0.9,
                                                  alphaMode="MASK" if key != "bark" else "OPAQUE", alphaCutoff=0.5,
                                                  doubleSided=key != "bark")
        m.visual = trimesh.visual.TextureVisuals(uv=UV[used], material=mat)
        meshes.append(m)
    trimesh.Scene(meshes).export(path)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("glb")
    ap.add_argument("--out", default=DEFAULT_OUT)
    ap.add_argument("--preview", help="carpeta para los .glb de vista previa (impostor)")
    ap.add_argument("--impostor", help="imp.png,imp_snow.png renderizados: se guardan y se crea pine_lod2.json")
    args = ap.parse_args()
    os.makedirs(args.out, exist_ok=True)
    rng = np.random.default_rng(6099)

    if args.impostor:
        width = 0.0
        for i, src in enumerate(args.impostor.split(",")):
            img = Image.open(src).convert("RGBA")
            bbox = img.getbbox()
            img = img.crop((0, 0, img.width, img.height))
            img = dilate_rgba(img.resize((256, 512), Image.LANCZOS))
            img.save(os.path.join(args.out, "pine_impostor%s.png" % ("" if i == 0 else "_snow")))
        meta = json.load(open(os.path.join(args.out, "pine_meta.json")))
        hw = meta["impostorHalfWidth"]
        # Dos planos cruzados (4 triángulos); el material es de doble cara.
        V, UV, T = [], [], []
        for ang in (0.0, np.pi / 2):
            d = np.array([np.cos(ang), 0, np.sin(ang)]) * hw
            b = len(V)
            V += [-d, d, d + [0, 1, 0], -d + [0, 1, 0]]
            UV += [[0, 0], [1, 0], [1, 1], [0, 1]]
            T += [[b, b + 2, b + 1], [b, b + 3, b + 2]]
        N = [[0, 1, 0]] * len(V)
        data = {"name": "pine_lod2", "vertices": flat(V, 5), "normals": flat(N, 3), "uvs": flat(UV, 4),
                "submeshes": [{"material": "impostor", "triangles": [int(x) for x in np.ravel(T)]}]}
        json.dump(data, open(os.path.join(args.out, "pine_lod2.json"), "w"), separators=(",", ":"))
        print("impostor listo")
        return

    bark, leaves = load(args.glb)
    bark_tex = bark.visual.material.baseColorTexture.convert("RGB")
    tint = np.array(bark.visual.material.baseColorFactor[:3], float) / 255.0 if np.max(bark.visual.material.baseColorFactor) > 1 \
        else np.array(bark.visual.material.baseColorFactor[:3], float)
    bark_img = Image.fromarray((np.asarray(bark_tex).astype(np.float32) * tint).clip(0, 255).astype(np.uint8)).resize((256, 256), Image.LANCZOS)
    leaf_img = dilate_rgba(leaves.visual.material.baseColorTexture.convert("RGBA").resize((512, 512), Image.LANCZOS))
    snow_img = snow_texture(leaf_img, rng)
    bark_img.save(os.path.join(args.out, "pine_bark.png"))
    leaf_img.save(os.path.join(args.out, "pine_leaves.png"))
    snow_img.save(os.path.join(args.out, "pine_leaves_snow.png"))

    report = []
    lods = {}
    for lod, (bt, keep, cc) in enumerate(((500, 16, 1500), (120, 1, 420))):
        V, UV, N, subs = build_lod(bark, leaves, bt, keep, cc, rng)
        V, N = normalize(V, N)
        tris = write_json(os.path.join(args.out, "pine_lod%d.json" % lod), "pine_lod%d" % lod, V, UV, N, subs)
        report.append("LOD%d: %d triángulos" % (lod, tris))
        lods[lod] = (V, UV, subs)
    V0 = lods[0][0]
    # Media anchura de la copa (para el impostor), percentil alto para no cortar puntas.
    hw = float(np.percentile(np.hypot(V0[:, 0], V0[:, 2]), 99.5))
    json.dump({"impostorHalfWidth": round(hw, 4), "height": 1.0}, open(os.path.join(args.out, "pine_meta.json"), "w"))
    if args.preview:
        os.makedirs(args.preview, exist_ok=True)
        preview_glb.snow_img = leaf_img
        for lod in (0, 1):
            V, UV, subs = lods[lod]
            preview_glb(os.path.join(args.preview, "pine_lod%d.glb" % lod), V, UV, subs, bark_img, leaf_img)
        preview_glb.snow_img = snow_img
        V, UV, subs = lods[0]
        preview_glb(os.path.join(args.preview, "pine_lod0_snow.glb"), V, UV, subs, bark_img, leaf_img)
    print("; ".join(report), "; media anchura impostor %.3f" % hw)


if __name__ == "__main__":
    main()
