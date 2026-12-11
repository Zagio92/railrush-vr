#!/usr/bin/env python3
"""
Importa un coche cuyo .glb es UNA sola malla con las ruedas fundidas en ella (modelos generados, como el kart de
Sloyd del "Chispa"), al formato JSON que carga el juego (CarModelLibrary).

- Separa las cuatro ruedas por geometría: una cara es de la rueda si sus vértices están a menos del radio del eje y
  su centro más hacia fuera que x_interior (se dan para la rueda delantera y la trasera de la derecha; las izquierdas son
  simétricas). Así giran en el juego.
- Pasa de glTF (mano derecha) a Unity (mano izquierda) invirtiendo X y el orden de los triángulos, escala el
  coche a --width metros de ancho y lo apoya en y = 0. La guía va 10 mm por delante del eje delantero.
- Añade faros y pilotos redondos con aro cromado (submallas lightFront / lightRear / chrome), pegados a la
  carrocería donde la tocan unos rayos lanzados desde delante y desde detrás.
- Genera un mapa de metal y brillo para la textura: cromo metálico y brillante, pintura brillante sin metal,
  neumáticos mates. R = metálico (codificado en sRGB, porque Unity importa el PNG como sRGB), A = suavidad.

Uso (Chispa):
  python3 import_glb_kart.py rz48n.glb kart --width 0.060 \
      --front 0.262,0.1521,0.3611,0.156 --rear 0.185,0.1942,-0.4684,0.201 \
      --head 0.10,0.20 --tail 0.11,0.20

Necesita numpy, trimesh y Pillow.
"""
import argparse
import io
import json
import os
import struct

import numpy as np
import trimesh
from PIL import Image, ImageDraw, ImageFilter


def read_glb(path):
    data = open(path, "rb").read()
    magic, _, _ = struct.unpack_from("<4sII", data, 0)
    assert magic == b"glTF", "no es un .glb"
    off, js, binary = 12, None, None
    while off < len(data):
        clen, ctype = struct.unpack_from("<II", data, off)
        chunk = data[off + 8: off + 8 + clen]
        if ctype == 0x4E4F534A:
            js = json.loads(chunk)
        elif ctype == 0x004E4942:
            binary = chunk
        off += 8 + clen
    return js, binary


def raycast(V, F, o, d):
    """Primer impacto (t, cara) de un rayo contra la malla (Möller-Trumbore vectorizado)."""
    a, b, c = V[F[:, 0]], V[F[:, 1]], V[F[:, 2]]
    e1, e2 = b - a, c - a
    p = np.cross(d, e2)
    det = (e1 * p).sum(1)
    ok = np.abs(det) > 1e-12
    inv = np.zeros_like(det)
    inv[ok] = 1 / det[ok]
    tv = o - a
    u = (tv * p).sum(1) * inv
    q = np.cross(tv, e1)
    v = (q * d).sum(1) * inv
    t = (e2 * q).sum(1) * inv
    hit = ok & (u >= 0) & (v >= 0) & (u + v <= 1) & (t > 1e-9)
    if not hit.any():
        return None, None
    i = np.where(hit)[0]
    j = i[np.argmin(t[i])]
    return t[j], j


def smooth_normals(V, F, N0, max_angle=50.0):
    """
    Normales suavizadas: cada vértice promedia (por área) las caras que tocan su posición (también a través de
    las costuras de UV) y no se desvían más de max_angle de su normal original. Quita el facetado de los modelos
    generados sin perder las aristas vivas.
    """
    fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])  # longitud = 2 × área
    unit = fn / np.maximum(np.linalg.norm(fn, axis=1, keepdims=True), 1e-12)
    key = np.round(V / 1e-5).astype(np.int64)
    _, group = np.unique(key, axis=0, return_inverse=True)
    group = group.ravel()
    faces_of = [[] for _ in range(group.max() + 1)]
    for fi, tri in enumerate(F):
        for vi in tri:
            faces_of[group[vi]].append(fi)
    cos_lim = np.cos(np.radians(max_angle))
    out = np.empty_like(N0)
    for vi in range(len(V)):
        cand = np.array(faces_of[group[vi]])
        n0 = N0[vi] / max(np.linalg.norm(N0[vi]), 1e-12)
        ok = unit[cand] @ n0 > cos_lim
        n = fn[cand[ok]].sum(0) if ok.any() else n0
        out[vi] = n / max(np.linalg.norm(n), 1e-12)
    return out


def parse4(s):
    return [float(x) for x in s.split(",")]


def lamp(center, normal, radius, depth):
    """Faro redondo: lente (cilindro) y aro cromado, orientados según la normal (en glTF)."""
    lens = trimesh.creation.cylinder(radius=radius, height=depth, sections=28)
    ring = trimesh.creation.annulus(r_min=radius * 0.98, r_max=radius * 1.38, height=depth * 1.25, sections=28)
    n = normal / np.linalg.norm(normal)
    T = trimesh.geometry.align_vectors([0, 0, 1], n)
    T[:3, 3] = center + n * depth * 0.35
    lens.apply_transform(T)
    ring.apply_transform(T)
    return lens, ring


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("glb")
    ap.add_argument("name")
    ap.add_argument("--width", type=float, default=0.060)
    ap.add_argument("--front", required=True, help="x_interior,y_eje,z_eje,radio (rueda delantera derecha, glTF)")
    ap.add_argument("--rear", required=True, help="x_interior,y_eje,z_eje,radio (rueda trasera derecha, glTF)")
    ap.add_argument("--head", default=None, help="x,y de los faros (rayo desde delante)")
    ap.add_argument("--tail", default=None, help="x,y de los pilotos (rayo desde detrás)")
    ap.add_argument("--tire-shade", type=float, default=0.45, help="factor de oscurecido de la goma (1 = sin cambio)")
    ap.add_argument("--lamp", type=float, default=0.034, help="radio de faros y pilotos (unidades del glTF)")
    ap.add_argument("--out", default=os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "RailRush", "Resources", "RailRush", "Cars"))
    args = ap.parse_args()

    js, binary = read_glb(args.glb)
    scene = trimesh.load(args.glb, force="mesh", process=False)
    V = np.asarray(scene.vertices, dtype=np.float64)
    F = np.asarray(scene.faces, dtype=np.int64)
    N = smooth_normals(V, F, np.asarray(scene.vertex_normals, dtype=np.float64))
    UV = np.asarray(scene.visual.uv, dtype=np.float64)

    # ---------------------------------------------------------------- ruedas
    cen = V[F].mean(1)
    wheel_of = np.full(len(F), -1)
    wheel_defs = []
    for spec in (args.front, args.rear):
        xin, cy, cz, r = parse4(spec)
        for side in (1, -1):
            wheel_defs.append((side, xin, cy, cz, r))
    for wi, (side, xin, cy, cz, r) in enumerate(wheel_defs):
        # Todos los vértices dentro del radio (así no se cuelan trozos de escape o chasis que rozan la rueda).
        rr = np.hypot(V[F][:, :, 1] - cy, V[F][:, :, 2] - cz).max(1)
        sel = (side * cen[:, 0] >= xin) & (rr <= r) & (wheel_of < 0)
        wheel_of[sel] = wi

    # ---------------------------------------------------------------- escala y ejes
    width = V[:, 0].max() - V[:, 0].min()
    s = args.width / width
    ground = V[:, 1].min()

    def to_unity(p):
        return np.stack([-p[:, 0] * s, (p[:, 1] - ground) * s, p[:, 2] * s], 1)

    def nrm_unity(n):
        return np.stack([-n[:, 0], n[:, 1], n[:, 2]], 1)

    def part(face_idx, origin=np.zeros(3)):
        """Vértices compactados de un grupo de caras (en Unity, relativos a origin)."""
        used = np.unique(F[face_idx].ravel())
        remap = -np.ones(len(V), dtype=np.int64)
        remap[used] = np.arange(len(used))
        tri = remap[F[face_idx]]
        tri = tri[:, [0, 2, 1]]  # invertir orden al reflejar X
        return to_unity(V[used]) - origin, nrm_unity(N[used]), UV[used], tri

    # ---------------------------------------------------------------- textura y mapa de metal
    tex_name = f"{args.name}_atlas"
    metal_name = f"{args.name}_metal"
    os.makedirs(args.out, exist_ok=True)
    img = js["images"][0]
    bv = js["bufferViews"][img["bufferView"]]
    png = binary[bv.get("byteOffset", 0): bv.get("byteOffset", 0) + bv["byteLength"]]
    atlas = Image.open(io.BytesIO(png)).convert("RGB")
    atlas.save(os.path.join(args.out, tex_name + ".png"))

    a = np.asarray(atlas, dtype=np.float32) / 255.0
    mx, mn = a.max(2), a.min(2)
    sat = np.where(mx > 1e-3, (mx - mn) / np.maximum(mx, 1e-3), 0)
    # Pintura: cualquier tono rojo, también los reflejos claros que trae pintados la textura.
    red = (sat > 0.15) & (a[:, :, 0] > a[:, :, 1] * 1.25) & (a[:, :, 0] > a[:, :, 2] * 1.25)
    metal = np.where(red, 0.15, np.clip((mx - 0.12) / 0.35, 0, 1))      # gris claro = cromo
    smooth = np.where(red, 0.78, 0.35 + 0.5 * np.clip((mx - 0.1) / 0.5, 0, 1))
    # Neumáticos: la parte de la rueda fuera de la llanta es goma (mate y sin metal), pintada en el espacio UV.
    H, W = a.shape[:2]
    rubber = Image.new("L", (W, H), 0)
    draw = ImageDraw.Draw(rubber)
    for fi in np.where(wheel_of >= 0)[0]:
        side, xin, cy, cz, r = wheel_defs[wheel_of[fi]]
        if np.hypot(cen[fi, 1] - cy, cen[fi, 2] - cz) < r * 0.62:
            continue  # llanta cromada
        pts = [(UV[k, 0] * W, (1 - UV[k, 1]) * H) for k in F[fi]]
        draw.polygon(pts, fill=255)
    # Se ensancha un poco para cubrir los bordes de las islas de UV (si no, quedan líneas claras en la goma).
    rubber = rubber.filter(ImageFilter.MaxFilter(5))
    rub = np.asarray(rubber, dtype=np.float32) / 255.0
    # La goma de la textura es gris claro; se oscurece para que parezca un neumático de verdad.
    dark = a * (1 - rub[:, :, None] * (1 - args.tire_shade))
    atlas = Image.fromarray((np.clip(dark, 0, 1) * 255).round().astype(np.uint8), "RGB")
    atlas.save(os.path.join(args.out, tex_name + ".png"))
    metal = metal * (1 - rub)
    smooth = smooth * (1 - rub) + 0.22 * rub
    rgba = np.zeros((H, W, 4), dtype=np.uint8)
    rgba[:, :, 0] = (np.power(metal, 1 / 2.2) * 255).round()  # sRGB: Unity lo pasa a lineal al leerlo
    rgba[:, :, 3] = (smooth * 255).round()
    Image.fromarray(rgba, "RGBA").save(os.path.join(args.out, metal_name + ".png"))

    # ---------------------------------------------------------------- carrocería + luces
    body_faces = np.where(wheel_of < 0)[0]
    bv_, bn_, buv_, btri = part(body_faces)
    verts, norms, uvs = [bv_], [bn_], [buv_]
    subs = {"texture": [btri]}
    count = len(bv_)

    def add_mesh(m, material):
        nonlocal count
        mv = to_unity(np.asarray(m.vertices))
        mnrm = nrm_unity(np.asarray(m.vertex_normals))
        tri = np.asarray(m.faces)[:, [0, 2, 1]] + count
        verts.append(mv); norms.append(mnrm); uvs.append(np.zeros((len(mv), 2)))
        subs.setdefault(material, []).append(tri)
        count += len(mv)

    VF = (V, F)
    for spec, zdir, mat in ((args.head, -1.0, "lightFront"), (args.tail, 1.0, "lightRear")):
        if not spec:
            continue
        lx, ly = parse4(spec)
        for side in (1, -1):
            o = np.array([side * lx, ly, -zdir * 2.0])
            d = np.array([0, 0, zdir])
            t, fi = raycast(*VF, o, d)
            if t is None:
                print("aviso: el rayo de", mat, "no toca la carrocería")
                continue
            hitp = o + d * t
            n = scene.face_normals[fi].copy()
            n = 0.5 * n + 0.5 * (-d)  # mirando más hacia delante/detrás que la superficie
            lens, ring = lamp(hitp, n, args.lamp, args.lamp * 0.5)
            add_mesh(lens, mat)
            add_mesh(ring, "chrome")

    allv = np.vstack(verts)
    model_wheels = []
    wheel_files = []
    front_axle = None
    max_r = 0.0
    for wi, (side, xin, cy, cz, r) in enumerate(wheel_defs):
        faces = np.where(wheel_of == wi)[0]
        xs = V[F[faces]][:, :, 0]
        xmid = (xs.min() + xs.max()) / 2
        pivot = to_unity(np.array([[xmid, cy, cz]]))[0]
        wv, wn, wuv, wtri = part(faces, pivot)
        radius = float(np.hypot(wv[:, 1], wv[:, 2]).max())
        max_r = max(max_r, radius)
        name = f"{args.name}_wheel_{wi}"
        model_wheels.append({"x": round(float(pivot[0]), 6), "y": round(float(pivot[1]), 6), "z": round(float(pivot[2]), 6),
                             "width": 0.0, "mesh": name, "radius": round(radius, 6)})
        wheel_files.append((name, wv, wn, wuv, wtri))
        if front_axle is None or pivot[2] > front_axle:
            front_axle = pivot[2]

    def flat(x, nd):
        return [round(float(v), nd) for v in np.asarray(x).ravel()]

    def uvflat(u):
        # trimesh ya da la V invertida respecto al glTF (1 - v), igual que import_glb.py.
        return flat(u, 5)

    length = float(allv[:, 2].max() - allv[:, 2].min())
    model = {
        "name": args.name + "_body",
        "vertices": flat(allv, 6), "normals": flat(np.vstack(norms), 4), "uvs": uvflat(np.vstack(uvs)),
        "submeshes": [{"material": k, "triangles": [int(x) for x in np.vstack(v).ravel()]} for k, v in subs.items()],
        "texture": tex_name,
        "metallicMap": metal_name,
        "wheelsOriented": True,
        "wheels": model_wheels,
        "guideZ": round(float(front_axle) + 0.010, 5),
        "wheelRadius": round(max_r, 6),
        "length": round(length, 6),
    }
    with open(os.path.join(args.out, args.name + "_body.json"), "w") as f:
        json.dump(model, f, separators=(",", ":"))
    for name, wv, wn, wuv, wtri in wheel_files:
        with open(os.path.join(args.out, name + ".json"), "w") as f:
            json.dump({"name": name, "vertices": flat(wv, 6), "normals": flat(wn, 4), "uvs": uvflat(wuv),
                       "submeshes": [{"material": "texture", "triangles": [int(x) for x in wtri.ravel()]}],
                       "texture": tex_name, "metallicMap": metal_name}, f, separators=(",", ":"))
    tris = sum(len(np.vstack(v)) for v in subs.values()) + sum(len(w[4]) for w in wheel_files)
    print(f"{args.name}: escala {s:.5f}, largo {length * 1000:.0f} mm, ancho {args.width * 1000:.0f} mm, "
          f"alto {allv[:, 1].max() * 1000:.0f} mm, {tris} triángulos, ruedas "
          + ", ".join(f"{w['radius'] * 1000:.1f}" for w in model_wheels) + f" mm, guía en z = {model['guideZ'] * 1000:.0f} mm")


if __name__ == "__main__":
    main()
