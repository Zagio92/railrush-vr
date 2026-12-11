#!/usr/bin/env python3
"""
Importa el dron del comisario de pista desde el .glb de Sloyd ("Me A Police Drone", de VertexLarry, CC BY 4.0) al
formato JSON de malla del juego (el mismo de CarModelLibrary). Sustituye al dron de Open3dModel.

- La textura original lleva rotulado "POLICE" en los costados: se borra (se rellena con el azul de alrededor) y en su
  lugar se pinta una franja ámbar de comisario (#FFB31A). Sin marcas ni rótulos reales.
- La barra de luces del techo (rojo y cian en el original) pasa a la submalla "eye": el juego la enciende en azul
  cuando el dron espera y en ámbar parpadeante cuando está de servicio.
- Separa las palas y el buje de los 4 rotores (caras por encima del motor y a menos de --blade-r del eje) en mallas
  propias centradas en su eje, para hacerlas girar. Orden: delantero derecho, delantero izquierdo, trasero derecho,
  trasero izquierdo (en ejes de Unity), así los giros contrarios van en diagonal.
- Pasa de glTF (mano derecha) a Unity (mano izquierda) invirtiendo X; la cámara del dron mira a +Z. Escala a --width
  metros de ancho; el origen queda --belly metros por encima de los patines (TrackMarshal.BellyDrop).

Uso:
  python3 -I import_glb_drone.py drone.glb --width 0.20
"""
import argparse
import json
import os

import numpy as np
import trimesh
from PIL import Image

AMBER = np.array([255, 179, 26], np.float32)
# Rótulos de la textura (píxeles de la textura de 2048): (x0, x1, y0, y1, dirección del relleno).
LETTERING = [(200, 550, 1222, 1290, "v"), (1060, 1135, 1444, 1745, "h")]
STRIPES = [(215, 535, 1243, 1269), (1084, 1110, 1458, 1730)]
# Rotores (glTF): eje aproximado (x, z) y altura de corte por debajo de las palas.
ROTORS = [(0.49, 0.365, 0.425), (-0.47, 0.37, 0.425), (0.48, -0.34, 0.475), (-0.455, -0.335, 0.475)]


def clean_texture(img):
    a = np.asarray(img.convert("RGB")).astype(np.float32)
    k = a.shape[0] / 2048.0
    for x0, x1, y0, y1, d in LETTERING:
        x0, x1, y0, y1 = (int(round(v * k)) for v in (x0, x1, y0, y1))
        if d == "v":
            top, bot = a[y0 - 4:y0 - 1, x0:x1].mean(0), a[y1 + 1:y1 + 4, x0:x1].mean(0)
            for i, y in enumerate(range(y0, y1)):
                t = (i + 0.5) / (y1 - y0)
                a[y, x0:x1] = top * (1 - t) + bot * t
        else:
            left, right = a[y0:y1, x0 - 4:x0 - 1].mean(1), a[y0:y1, x1 + 1:x1 + 4].mean(1)
            for i, x in enumerate(range(x0, x1)):
                t = (i + 0.5) / (x1 - x0)
                a[y0:y1, x] = left * (1 - t) + right * t
    # Lentes rojas y cianes de "policía" (y las manchas de ese color en palas y bordes): a gris claro. La barra de
    # luces se ilumina con su propio material; así no quedan bordes rojos o cianes en las costuras.
    hsv = np.asarray(Image.fromarray(a.clip(0, 255).astype(np.uint8)).convert("HSV")).astype(np.float32)
    hue, sat, val = hsv[:, :, 0] * 360 / 255, hsv[:, :, 1] / 255, hsv[:, :, 2] / 255
    police = (((hue < 15) | (hue > 315)) & (sat > 0.3) & (val > 0.35)) | ((hue > 165) & (hue < 197) & (sat > 0.25) & (val > 0.45))
    a[police] = a[police].mean(1, keepdims=True) * 0.25 + 150
    for x0, x1, y0, y1 in STRIPES:
        x0, x1, y0, y1 = (int(round(v * k)) for v in (x0, x1, y0, y1))
        a[y0:y1, x0:x1] = AMBER * 0.92
    return a


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("glb")
    ap.add_argument("--width", type=float, default=0.20)
    ap.add_argument("--belly", type=float, default=0.029)
    ap.add_argument("--blade-r", type=float, default=0.26)
    ap.add_argument("--tex", type=int, default=1024)
    ap.add_argument("--out", default=os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "RailRush", "Resources", "RailRush", "Drone"))
    args = ap.parse_args()

    mesh = trimesh.load(args.glb, force="mesh", process=False)
    V = np.asarray(mesh.vertices, dtype=np.float64)
    F = np.asarray(mesh.faces, dtype=np.int64)
    N = np.asarray(mesh.vertex_normals, dtype=np.float64)
    UV = np.asarray(mesh.visual.uv, dtype=np.float64)

    os.makedirs(args.out, exist_ok=True)
    orig = np.asarray(mesh.visual.material.baseColorTexture.convert("RGB")).astype(np.float32) / 255.0
    tex = clean_texture(mesh.visual.material.baseColorTexture)
    Image.fromarray(tex.clip(0, 255).astype(np.uint8)).resize((args.tex, args.tex), Image.LANCZOS) \
        .save(os.path.join(args.out, "drone_atlas.png"), optimize=True)
    H, W = orig.shape[:2]

    # ---------------------------------------------------------------- rotores
    rotor_of = np.full(len(F), -1)
    pivots = []
    for ri, (cx, cz, ycut) in enumerate(ROTORS):
        cap = V[(np.hypot(V[:, 0] - cx, V[:, 2] - cz) < 0.06) & (V[:, 1] > ycut + 0.02)]
        cx, cz = (cap[:, 0].min() + cap[:, 0].max()) / 2, (cap[:, 2].min() + cap[:, 2].max()) / 2  # centro del buje
        fv = V[F]
        inside = (np.hypot(fv[:, :, 0] - cx, fv[:, :, 2] - cz).max(1) < args.blade_r) & (fv[:, :, 1].min(1) > ycut)
        sel = inside & (rotor_of < 0)
        rotor_of[sel] = ri
        pivots.append((cx, ycut, cz))
    print("caras por rotor:", [int((rotor_of == i).sum()) for i in range(len(ROTORS))])

    # ---------------------------------------------------------------- barra de luces -> "eye"
    cuv = UV[F].mean(1)
    px = np.clip((cuv[:, 0] * (W - 1)).round().astype(int), 0, W - 1)
    py = np.clip(((1 - cuv[:, 1]) * (H - 1)).round().astype(int), 0, H - 1)
    col = orig[py, px]
    mx, mn = col.max(1), col.min(1)
    sat = (mx - mn) / np.maximum(mx, 1e-3)
    red = (col[:, 0] > 0.6) & (col[:, 0] > 1.8 * col[:, 1])
    cyan = (col[:, 2] > 0.6) & (col[:, 1] > 0.6) & (col[:, 0] < 0.5 * col[:, 2])
    fc = V[F].mean(1)
    top = V[F[rotor_of < 0]][:, :, 1].max()
    eye = (rotor_of < 0) & (sat > 0.45) & (red | cyan) & (np.abs(fc[:, 0]) < 0.2) & (fc[:, 1] > top - 0.07)
    # Bordes de las lentes (texel mezclado con el contorno): todo lo claro y con color dentro de la caja de la barra.
    lo, hi = fc[eye].min(0) - 0.005, fc[eye].max(0) + 0.005
    in_bar = np.all((fc >= lo) & (fc <= hi), axis=1)
    red2 = col[:, 0] > 1.4 * col[:, 1]
    cyan2 = (col[:, 1] > 0.55) & (col[:, 0] < 0.45 * col[:, 2])
    eye |= (rotor_of < 0) & in_bar & (mx > 0.4) & (red2 | cyan2)
    print("caras de la barra de luces:", int(eye.sum()))

    # ---------------------------------------------------------------- ejes de Unity
    s = args.width / (V[:, 0].max() - V[:, 0].min())
    center = (V.min(0) + V.max(0)) / 2
    bottom = V[:, 1].min()

    def to_unity(p):
        return np.stack([-(p[:, 0] - center[0]) * s, (p[:, 1] - bottom) * s - args.belly, (p[:, 2] - center[2]) * s], 1)

    def part(face_idx, origin=np.zeros(3)):
        used = np.unique(F[face_idx].ravel())
        remap = -np.ones(len(V), dtype=np.int64)
        remap[used] = np.arange(len(used))
        return to_unity(V[used]) - origin, np.stack([-N[used, 0], N[used, 1], N[used, 2]], 1), UV[used], remap[F[face_idx]][:, [0, 2, 1]]

    def flat(x, nd):
        return [round(float(v), nd) for v in np.asarray(x).ravel()]

    def write(name, v, n, uv, subs, extra=None):
        data = {"name": name, "vertices": flat(v, 6), "normals": flat(n, 4), "uvs": flat(uv, 5),
                "submeshes": [{"material": k, "triangles": [int(x) for x in t.ravel()]} for k, t in subs if len(t)],
                "texture": "drone_atlas"}
        if extra:
            data.update(extra)
        with open(os.path.join(args.out, name + ".json"), "w") as f:
            json.dump(data, f, separators=(",", ":"))

    # Rotores: ordenados en ejes de Unity (delante = +Z, derecha = +X).
    rotors = []
    for ri, pv in enumerate(pivots):
        pivot = to_unity(np.array([pv]))[0]
        rotors.append((pivot, ri))
    rotors.sort(key=lambda r: (-np.sign(r[0][2]), -np.sign(r[0][0])))
    wheels = []
    for k, (pivot, ri) in enumerate(rotors):
        name = f"drone_rotor_{k}"
        v, n, uv, tri = part(np.where(rotor_of == ri)[0], pivot)
        write(name, v, n, uv, [("texture", tri)])
        wheels.append({"x": round(float(pivot[0]), 6), "y": round(float(pivot[1]), 6), "z": round(float(pivot[2]), 6), "width": 0.0, "mesh": name})

    body = np.where(rotor_of < 0)[0]
    v, n, uv, tri = part(body)
    is_eye = eye[body]
    write("drone_body", v, n, uv, [("texture", tri[~is_eye]), ("eye", tri[is_eye])], {"wheels": wheels})
    size = to_unity(V).max(0) - to_unity(V).min(0)
    print(f"dron: escala {s:.4f}, {size[0] * 1000:.0f} × {size[1] * 1000:.0f} × {size[2] * 1000:.0f} mm, {len(F)} triángulos")
    # Los archivos de rotores sobrantes del dron anterior (tenía 3) se sobrescriben; no queda ninguno de más.


if __name__ == "__main__":
    main()
