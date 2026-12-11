#!/usr/bin/env python3
"""
Importa un coche generado (una sola malla muy densa con textura PBR, como los de Sloyd) al formato JSON que carga
el juego (CarModelLibrary), reduciendo polígonos SIN perder la textura.

- --x-forward: el morro del original mira a +X (se gira para que mire a +Z, como en el resto de importadores).
- Separa las cuatro ruedas por geometría (caras cuyos vértices están todos a menos de --wheel-r del eje y más hacia
  fuera que --wheel-inner), para que giren en el juego.
- Reduce carrocería y ruedas por separado con pymeshlab (colapso de aristas cuádrico con textura), soldando antes
  las costuras de UV por posición para que la reducción no abra grietas.
- Pasa de glTF (mano derecha) a Unity (mano izquierda), escala a --width metros y apoya en y = 0.
- Faros y pilotos: se reconocen en la textura (piloto rojo vivo / faro claro azulado, en el morro y en la cola). Se
  escribe un mapa de emisión (<nombre>_glow.png) con esos píxeles, y las caras de alrededor pasan a las submallas
  lightFront / lightRear, que el juego pinta con la textura y enciende, apaga o aviva al frenar con la emisión.
- Mapa de metal y brillo desde el metallicRoughness del glTF (R = metálico en sRGB, A = suavidad = 1 - rugosidad)
  y mapa de normales (<nombre>_normal.png; Editor/CarTextureImport lo importa como Normal Map).

Uso (Filigrana, car1.glb de Sloyd):
  python3 import_glb_textured.py car1.glb filigrana --x-forward --width 0.060 \
      --front 1.11,0.395 --rear -1.24,0.395 --wheel-r 0.41 --wheel-inner 0.66

Necesita numpy, trimesh, Pillow y pymeshlab (en Linux, además, libopengl0).
"""
import argparse
import json
import os
import tempfile

import numpy as np
import pymeshlab
import trimesh
from PIL import Image, ImageDraw, ImageFilter


def parse(s):
    return [float(x) for x in s.split(",")]


def weld(V, F, decimals=6):
    """Suelda vértices por posición: (posiciones únicas, caras reindexadas)."""
    key = np.round(V, decimals)
    uniq, inv = np.unique(key, axis=0, return_inverse=True)
    return uniq, inv.reshape(-1)[F]


def decimate(V, F, WUV, target, keep_border=True):
    """Reduce una malla con UV por esquina. Devuelve (V, F, UV por esquina)."""
    Vw, Fw = weld(V, F)
    if len(Fw) <= target:
        return Vw, Fw, WUV
    # pymeshlab solo reduce con textura si la malla tiene una asignada: se le pasa como OBJ con su material.
    tmp = tempfile.mkdtemp()
    Image.new("RGB", (4, 4)).save(os.path.join(tmp, "t.png"))
    with open(os.path.join(tmp, "m.mtl"), "w") as f:
        f.write("newmtl m\nmap_Kd t.png\n")
    with open(os.path.join(tmp, "m.obj"), "w") as f:
        f.write("mtllib m.mtl\nusemtl m\n")
        f.write("".join(f"v {a:.7f} {b:.7f} {c:.7f}\n" for a, b, c in Vw))
        f.write("".join(f"vt {a:.6f} {b:.6f}\n" for a, b in WUV.reshape(-1, 2)))
        f.write("".join(f"f {a + 1}/{3 * i + 1} {b + 1}/{3 * i + 2} {c + 1}/{3 * i + 3}\n" for i, (a, b, c) in enumerate(Fw)))
    ms = pymeshlab.MeshSet()
    ms.load_new_mesh(os.path.join(tmp, "m.obj"))
    ms.meshing_decimation_quadric_edge_collapse_with_texture(targetfacenum=int(target), qualitythr=0.4, extratcoordw=1.5,
                                                             preserveboundary=keep_border, boundaryweight=2.0,
                                                             optimalplacement=True, preservenormal=True, planarquadric=True)
    m = ms.current_mesh()
    return m.vertex_matrix(), m.face_matrix().astype(np.int64), m.wedge_tex_coord_matrix().reshape(-1, 3, 2)


def corner_normals(V, F, max_angle=45.0):
    """Normales suaves por esquina, con aristas vivas donde el ángulo pasa de max_angle."""
    fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
    area = np.linalg.norm(fn, axis=1, keepdims=True)
    fnu = fn / np.maximum(area, 1e-20)
    acc = np.zeros_like(V)
    for k in range(3):
        np.add.at(acc, F[:, k], fn)
    vn = acc / np.maximum(np.linalg.norm(acc, axis=1, keepdims=True), 1e-20)
    out = vn[F]  # (nf, 3, 3)
    cos = (out * fnu[:, None, :]).sum(2)
    sharp = cos < np.cos(np.radians(max_angle))
    out[sharp] = np.repeat(fnu[:, None, :], 3, 1)[sharp]
    return out, fnu


def split_corners(V, F, UV, N):
    """Vértices únicos por (posición, UV, normal) para Unity."""
    pos = V[F].reshape(-1, 3)
    uv = UV.reshape(-1, 2)
    nrm = N.reshape(-1, 3)
    key = np.hstack([np.round(pos, 6), np.round(uv, 5), np.round(nrm, 3)])
    _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    return pos[first], nrm[first], uv[first], inv.reshape(-1, 3)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("glb")
    ap.add_argument("name")
    ap.add_argument("--x-forward", action="store_true", help="el morro del original mira a +X")
    ap.add_argument("--width", type=float, default=0.060)
    ap.add_argument("--front", required=True, help="z_eje,y_eje de las ruedas delanteras (ya girado)")
    ap.add_argument("--rear", required=True, help="z_eje,y_eje de las ruedas traseras (ya girado)")
    ap.add_argument("--wheel-r", type=float, required=True, help="radio de selección de la rueda")
    ap.add_argument("--wheel-inner", type=float, required=True, help="|x| mínimo de las caras de la rueda")
    ap.add_argument("--body-tris", type=int, default=42000)
    ap.add_argument("--wheel-tris", type=int, default=2600)
    ap.add_argument("--tex", type=int, default=2048, help="lado de las texturas exportadas")
    ap.add_argument("--out", default=os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "RailRush", "Resources", "RailRush", "Cars"))
    args = ap.parse_args()

    mesh = trimesh.load(args.glb, force="mesh", process=False)
    V = np.asarray(mesh.vertices, dtype=np.float64)
    F = np.asarray(mesh.faces, dtype=np.int64)
    UV = np.asarray(mesh.visual.uv, dtype=np.float64)
    mat = mesh.visual.material
    if args.x_forward:
        V = np.stack([-V[:, 2], V[:, 1], V[:, 0]], 1)  # giro de 90° sobre Y: +X pasa a +Z

    # ---------------------------------------------------------------- texturas
    os.makedirs(args.out, exist_ok=True)
    size = (args.tex, args.tex)
    base = mat.baseColorTexture.convert("RGB")
    base_np = np.asarray(base, dtype=np.float32) / 255.0
    base.resize(size, Image.LANCZOS).save(os.path.join(args.out, f"{args.name}_atlas.png"), optimize=True)
    mr = np.asarray(mat.metallicRoughnessTexture.convert("RGB").resize(size, Image.LANCZOS), dtype=np.float32) / 255.0
    metal, rough = mr[:, :, 2], mr[:, :, 1]
    rgba = np.zeros((args.tex, args.tex, 4), dtype=np.uint8)
    rgba[:, :, 0] = (np.power(np.clip(metal, 0, 1), 1 / 2.2) * 255).round()
    rgba[:, :, 3] = (np.clip(1 - rough, 0, 1) * 255).round()
    Image.fromarray(rgba, "RGBA").save(os.path.join(args.out, f"{args.name}_metal.png"), optimize=True)
    has_normal = getattr(mat, "normalTexture", None) is not None
    if has_normal:
        mat.normalTexture.convert("RGB").resize(size, Image.LANCZOS).save(os.path.join(args.out, f"{args.name}_normal.png"), optimize=True)

    # ---------------------------------------------------------------- ruedas
    zf, yf = parse(args.front)
    zr, yr = parse(args.rear)
    wheel_defs = [(side, z, y) for (z, y) in ((zf, yf), (zr, yr)) for side in (1, -1)]
    cen = V[F].mean(1)
    wheel_of = np.full(len(F), -1)
    for wi, (side, cz, cy) in enumerate(wheel_defs):
        rr = np.hypot(V[F][:, :, 1] - cy, V[F][:, :, 2] - cz).max(1)
        sel = (side * cen[:, 0] >= args.wheel_inner) & (rr <= args.wheel_r) & (wheel_of < 0)
        wheel_of[sel] = wi
    print("caras por rueda:", [int((wheel_of == i).sum()) for i in range(4)])

    # ---------------------------------------------------------------- escala y ejes
    width = V[:, 0].max() - V[:, 0].min()
    s = args.width / width
    ground = V[:, 1].min()

    def to_unity(p):
        return np.stack([-p[:, 0] * s, (p[:, 1] - ground) * s, p[:, 2] * s], 1)

    def build(face_idx, target, origin=np.zeros(3)):
        sub = F[face_idx]
        used = np.unique(sub.ravel())
        remap = -np.ones(len(V), dtype=np.int64)
        remap[used] = np.arange(len(used))
        v2, f2, w2 = decimate(V[used], remap[sub], UV[sub], target)
        n2, fn = corner_normals(v2, f2)
        return v2, f2, w2, n2, fn

    def export(v2, f2, w2, n2, origin=np.zeros(3)):
        pv, pn, puv, tri = split_corners(v2, f2, w2, n2)
        pv = to_unity(pv) - origin
        pn = np.stack([-pn[:, 0], pn[:, 1], pn[:, 2]], 1)
        return pv, pn, puv, tri[:, [0, 2, 1]]  # reflejar X: invertir orden

    # ---------------------------------------------------------------- carrocería y luces
    v2, f2, w2, n2, fn = build(np.where(wheel_of < 0)[0], args.body_tris)
    H, W = base_np.shape[:2]
    fc = v2[f2].mean(1)
    zmin, zmax = v2[:, 2].min(), v2[:, 2].max()
    L = zmax - zmin

    def lamp_votes(test):
        """Cuántas de las 4 muestras de la cara (3 esquinas algo metidas hacia el centro y el centro) son luz."""
        votes = np.zeros(len(f2), dtype=int)
        cuv = w2.mean(1)
        for k in range(4):
            uv = cuv if k == 3 else 0.6 * w2[:, k] + 0.4 * cuv
            px = np.clip((uv[:, 0] * (W - 1)).round().astype(int), 0, W - 1)
            py = np.clip(((1 - uv[:, 1]) * (H - 1)).round().astype(int), 0, H - 1)
            col = base_np[py, px]
            mx, mn = col.max(1), col.min(1)
            votes += test(col, mx, (mx - mn) / np.maximum(mx, 1e-3))
        return votes

    red = lamp_votes(lambda c, mx, sat: (c[:, 0] > 0.55) & (sat > 0.6) & (c[:, 0] > 2.2 * c[:, 1]))
    clear = lamp_votes(lambda c, mx, sat: (mx > 0.45) & (c[:, 2] >= c[:, 0]))
    tail = (fc[:, 2] < zmin + 0.12 * L) & (fn[:, 2] < -0.5) & (red >= 3)
    head = (fc[:, 2] > zmax - 0.14 * L) & (fn[:, 2] > 0.35) & (clear >= 3) & (fc[:, 1] > 0.25 * (v2[:, 1].max() - ground))

    def lamp_box(mask, facing):
        """Caja simétrica (en |x|) que envuelve los faros o pilotos de los dos lados; dentro, todas las caras que
        miran hacia delante (o atrás) son luz. Así el borde sigue la geometría del faro y no los píxeles de la textura,
        y si en un lado la textura no se reconoce, sirve la caja del otro."""
        if not mask.any():
            return mask
        pad = 0.012 * L
        ax = np.abs(fc[mask, 0])
        lo = np.array([ax.min(), fc[mask, 1].min(), fc[mask, 2].min()]) - pad
        hi = np.array([ax.max(), fc[mask, 1].max(), fc[mask, 2].max()]) + pad
        p = np.stack([np.abs(fc[:, 0]), fc[:, 1], fc[:, 2]], 1)
        return np.all((p >= lo) & (p <= hi), axis=1) & (facing * fn[:, 2] > 0.45)

    head = lamp_box(head, 1.0)
    tail = lamp_box(tail, -1.0)

    # Mapa de brillo (emisión): los píxeles de faro y piloto de las caras de las cajas de luz (las dos de cada lado), con su color.
    # Las submallas de luz cogen de más, pero como pintan la misma textura y solo brilla lo que
    # marca este mapa, el borde del faro sigue al dibujo y no a los triángulos.
    glow_mask = Image.new("L", (W, H), 0)
    draw = ImageDraw.Draw(glow_mask)
    for fi in np.where(head | tail)[0]:
        draw.polygon([(w2[fi, k, 0] * W, (1 - w2[fi, k, 1]) * H) for k in range(3)], fill=255)
    glow_mask = np.asarray(glow_mask.filter(ImageFilter.MaxFilter(9)), dtype=np.float32) / 255.0
    bmx, bmn = base_np.max(2), base_np.min(2)
    bsat = (bmx - bmn) / np.maximum(bmx, 1e-3)
    lit_red = np.clip((base_np[:, :, 0] - 0.35) / 0.3, 0, 1) * np.clip((bsat - 0.45) / 0.2, 0, 1) * (base_np[:, :, 0] > 1.8 * base_np[:, :, 1])
    lit_clear = np.clip((bmx - 0.4) / 0.25, 0, 1) * (base_np[:, :, 2] >= base_np[:, :, 0] * 0.95)
    glow = base_np * (glow_mask * np.maximum(lit_red, lit_clear))[:, :, None]
    glow_img = Image.fromarray((np.clip(glow, 0, 1) * 255).round().astype(np.uint8), "RGB")
    glow_img.resize(size, Image.LANCZOS).save(os.path.join(args.out, f"{args.name}_glow.png"), optimize=True)

    print(f"faros {int(head.sum())} caras, pilotos {int(tail.sum())} caras")
    groups = {"texture": ~(head | tail), "lightFront": head, "lightRear": tail}
    pv, pn, puv, tri = export(v2, f2, w2, n2)
    subs = [{"material": k, "triangles": [int(x) for x in tri[m].ravel()]} for k, m in groups.items() if m.any()]

    # ---------------------------------------------------------------- ruedas (reducidas, con pivote en el eje)
    model_wheels, wheel_files = [], []
    front_axle, max_r, tris = None, 0.0, len(f2)
    for wi, (side, cz, cy) in enumerate(wheel_defs):
        faces = np.where(wheel_of == wi)[0]
        xs = V[F[faces]][:, :, 0]
        pivot = to_unity(np.array([[(xs.min() + xs.max()) / 2, cy, cz]]))[0]
        wv2, wf2, ww2, wn2, _ = build(faces, args.wheel_tris)
        wv, wn, wuv, wtri = export(wv2, wf2, ww2, wn2, pivot)
        radius = float(np.hypot(wv[:, 1], wv[:, 2]).max())
        max_r = max(max_r, radius)
        name = f"{args.name}_wheel_{wi}"
        model_wheels.append({"x": round(float(pivot[0]), 6), "y": round(float(pivot[1]), 6), "z": round(float(pivot[2]), 6),
                             "width": 0.0, "mesh": name, "radius": round(radius, 6)})
        wheel_files.append((name, wv, wn, wuv, wtri))
        tris += len(wtri)
        if front_axle is None or pivot[2] > front_axle:
            front_axle = pivot[2]

    def flat(x, nd):
        return [round(float(v), nd) for v in np.asarray(x).ravel()]

    extra = {"texture": f"{args.name}_atlas", "metallicMap": f"{args.name}_metal", "emissionMap": f"{args.name}_glow"}
    if has_normal:
        extra["normalMap"] = f"{args.name}_normal"
    length = float(pv[:, 2].max() - pv[:, 2].min())
    model = {"name": args.name + "_body", "vertices": flat(pv, 6), "normals": flat(pn, 4), "uvs": flat(puv, 5),
             "submeshes": subs, **extra, "wheelsOriented": True, "wheels": model_wheels,
             "guideZ": round(float(front_axle) + 0.010, 5), "wheelRadius": round(max_r, 6), "length": round(length, 6)}
    with open(os.path.join(args.out, args.name + "_body.json"), "w") as f:
        json.dump(model, f, separators=(",", ":"))
    for name, wv, wn, wuv, wtri in wheel_files:
        with open(os.path.join(args.out, name + ".json"), "w") as f:
            json.dump({"name": name, "vertices": flat(wv, 6), "normals": flat(wn, 4), "uvs": flat(wuv, 5),
                       "submeshes": [{"material": "texture", "triangles": [int(x) for x in wtri.ravel()]}], **extra},
                      f, separators=(",", ":"))
    print(f"{args.name}: escala {s:.5f}, largo {length * 1000:.0f} mm, ancho {args.width * 1000:.0f} mm, "
          f"alto {pv[:, 1].max() * 1000:.0f} mm, {tris} triángulos, ruedas "
          + ", ".join(f"{w['radius'] * 1000:.1f}" for w in model_wheels) + f" mm, guía en z = {model['guideZ'] * 1000:.0f} mm")


if __name__ == "__main__":
    main()
