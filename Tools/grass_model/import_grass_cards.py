#!/usr/bin/env python3
"""
Matas de hierba de tarjetas a partir del atlas de hojas "Grass Bermuda 01" de Poly Haven (Rico Cilliers, CC0) que pasó
Sergio (grass_bermuda_01_4k.blend.zip; solo se usan las texturas diff y alpha, no el .blend).

- Atlas: color + alfa en un PNG RGBA de --tex px. El color de los píxeles transparentes se rellena con el del píxel
  opaco más cercano, para que los mipmaps no dejen un borde negro alrededor de las hojas.
- Detecta cada dibujo del atlas (componentes conexas del alfa) y monta matas con 2-3 tarjetas verticales cruzadas:
    bermuda1: matas bajas y frondosas (las que más se ven en el césped).
    bermuda2: tallos altos con hojas (alguno suelto entre las matas).
  LOD0 con 3 tarjetas y LOD1 con 2. Altura normalizada a 1 (el juego escala por la altura de la mata), base en y = 0.
  Normales casi hacia arriba: así las dos caras se iluminan igual y no hay tarjetas oscuras según desde dónde se miren.

Uso:
  python3 -I import_grass_cards.py textures/grass_bermuda_01_diff_4k.jpg textures/grass_bermuda_01_alpha_4k.png
"""
import argparse
import json
import math
import os

import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage

# Dibujos del atlas para cada mata, por su caja en el atlas reducido a 1024 (x0, x1, y0, y1); se buscan por solape.
TUFTS = {
    "bermuda1": [(280, 478, 407, 558), (46, 198, 422, 562), (545, 740, 362, 567)],
    "bermuda2": [(229, 401, 638, 1016), (426, 636, 695, 1021), (541, 686, 26, 243)],
}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("diffuse")
    ap.add_argument("alpha")
    ap.add_argument("--tex", type=int, default=1024)
    ap.add_argument("--out", default=os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "RailRush", "Resources", "RailRush", "Grass"))
    args = ap.parse_args()

    col = np.asarray(Image.open(args.diffuse).convert("RGB").resize((args.tex, args.tex), Image.LANCZOS), dtype=np.float32)
    a16 = np.asarray(Image.open(args.alpha), dtype=np.float32)
    alpha = np.asarray(Image.fromarray((a16 / max(1.0, a16.max()) * 255).astype(np.uint8)).resize((args.tex, args.tex), Image.LANCZOS), dtype=np.float32)

    # Color sangrado hacia lo transparente (vecino opaco más cercano).
    opaque = alpha > 128
    _, (iy, ix) = ndimage.distance_transform_edt(~opaque, return_indices=True)
    bled = col[iy, ix]
    rgba = np.dstack([bled, alpha]).clip(0, 255).astype(np.uint8)
    os.makedirs(args.out, exist_ok=True)
    Image.fromarray(rgba, "RGBA").save(os.path.join(args.out, "bermuda_atlas.png"), optimize=True)

    # Cajas de los dibujos (en píxeles de la textura exportada).
    k = args.tex / 1024.0
    mask = np.asarray(Image.fromarray(alpha.astype(np.uint8)).filter(ImageFilter.MaxFilter(9))) > 20
    lab, n = ndimage.label(mask)
    boxes = []
    for sl in ndimage.find_objects(lab):
        ys, xs = sl
        tight = alpha[sl] > 20
        yy, xx = np.where(tight)
        boxes.append((xs.start + xx.min(), xs.start + xx.max() + 1, ys.start + yy.min(), ys.start + yy.max() + 1))

    def find(box):
        x0, x1, y0, y1 = (v * k for v in box)
        best, area = None, 0
        for b in boxes:
            ix = max(0, min(x1, b[1]) - max(x0, b[0]))
            iy = max(0, min(y1, b[3]) - max(y0, b[2]))
            if ix * iy > area:
                best, area = b, ix * iy
        return best

    def card_quads(sprites, angles):
        """Tarjetas cruzadas; todas a la misma escala de píxel, la más alta mide 1."""
        tallest = max(b[3] - b[2] for b in sprites)
        V, N, UV, T = [], [], [], []
        for (x0, x1, y0, y1), ang, i in zip(sprites, angles, range(len(sprites))):
            w = (x1 - x0) / tallest
            h = (y1 - y0) / tallest
            c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
            right = np.array([c, 0, s]) * w / 2
            # Un poco de desplazamiento para que no salgan todas del mismo punto.
            off = np.array([math.cos(i * 2.1), 0, math.sin(i * 2.1)]) * 0.06 * (i > 0)
            base = len(V)
            for (dx, dy, u, v) in ((-1, 0, x0, y1), (1, 0, x1, y1), (1, 1, x1, y0), (-1, 1, x0, y0)):
                V.append(off + right * dx + np.array([0, h * dy, 0]))
                facing = np.array([-s, 0, c])
                n_ = np.array([0, 1, 0]) * 0.8 + facing * 0.2
                N.append(n_ / np.linalg.norm(n_))
                UV.append((u / args.tex, 1 - v / args.tex))
            T += [base, base + 2, base + 1, base, base + 3, base + 2]
        return np.array(V), np.array(N), np.array(UV), T

    def flat(x, nd):
        return [round(float(v), nd) for v in np.asarray(x).ravel()]

    for name, specs in TUFTS.items():
        sprites = [find(b) for b in specs]
        for lod, count, angles in ((0, 3, (0, 60, 120)), (1, 2, (20, 110))):
            V, N, UV, T = card_quads(sprites[:count], angles)
            data = {"name": f"{name}_lod{lod}", "vertices": flat(V, 5), "normals": flat(N, 4), "uvs": flat(UV, 5),
                    "submeshes": [{"material": "cards", "triangles": T}], "texture": "bermuda_atlas"}
            with open(os.path.join(args.out, f"{name}_lod{lod}.json"), "w") as f:
                json.dump(data, f, separators=(",", ":"))
        print(name, "dibujos", sprites)


if __name__ == "__main__":
    main()
