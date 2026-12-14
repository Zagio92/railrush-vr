#!/usr/bin/env python3
"""
Máscaras de pintura de los coches con textura (<modelo>_paint.png, gris: 255 = chapa pintada) para el taller de
pintura del menú. El juego cambia el color de esos píxeles conservando su sombreado (ver Runtime/Cars/CarPaint.cs).

- muscle (Bestia V8): atlas de degradados; la chapa es la columna azul noche (columna 3 de la fila de arriba).
- kart (Chispa): rojo de la carrocería.
- filigrana (Filigrana GT): granate; quedan fuera las filigranas doradas y los pilotos (rojo vivo).

Uso: python3 -I make_paint_masks.py [--preview carpeta]  (con --preview, escribe el atlas repintado en azul para mirarlo)
"""
import argparse
import os

import numpy as np
from PIL import Image, ImageFilter

CARS = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "RailRush", "Resources", "RailRush", "Cars")


def hsv(img):
    a = np.asarray(img.convert("HSV"), dtype=np.float32)
    return a[:, :, 0] * 360 / 255, a[:, :, 1] / 255, a[:, :, 2] / 255


def soft(x, lo, hi):
    return np.clip((x - lo) / max(1e-6, hi - lo), 0, 1)


def mask_muscle(img):
    w, h = img.size
    m = np.zeros((h, w), np.float32)
    x0, x1 = int(w * 73 / 512), int(w * 108 / 512)
    m[: int(h * 242 / 512), x0:x1] = 1
    return m


def mask_kart(img):
    hue, s, v = hsv(img)
    red = ((hue >= 336) | (hue <= 8)).astype(np.float32)
    return red * soft(s, 0.35, 0.5) * soft(v, 0.12, 0.2)


def mask_filigrana(img):
    hue, s, v = hsv(img)
    rng = soft(hue, 312, 322) * (1 - soft(hue, 354, 359.5))
    return rng * soft(s, 0.28, 0.42) * soft(v, 0.15, 0.25)


MASKS = {"muscle": mask_muscle, "kart": mask_kart, "filigrana": mask_filigrana}


def repaint(img, m, target):
    """Igual que CarPaint.cs: color nuevo × (luminancia del píxel / luminancia media de la chapa)."""
    a = np.asarray(img.convert("RGB"), dtype=np.float32) / 255
    lum = a @ np.array([0.299, 0.587, 0.114])
    key = (lum * m).sum() / max(1e-6, m.sum())
    r = np.clip(lum / max(key, 0.02), 0, 3)
    painted = np.clip(np.array(target)[None, None, :] * r[:, :, None], 0, 1)
    out = a * (1 - m[:, :, None]) + painted * m[:, :, None]
    return Image.fromarray((out * 255).round().astype(np.uint8), "RGB")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--preview", default=None)
    args = ap.parse_args()
    for name, fn in MASKS.items():
        img = Image.open(os.path.join(CARS, f"{name}_atlas.png")).convert("RGB")
        m = fn(img)
        mi = Image.fromarray((m * 255).round().astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(0.6))
        mi.save(os.path.join(CARS, f"{name}_paint.png"), optimize=True)
        print(name, f"{(m > 0.5).mean() * 100:.1f}% de la textura es chapa")
        if args.preview:
            os.makedirs(args.preview, exist_ok=True)
            repaint(img, np.asarray(mi, np.float32) / 255, (0.16, 0.66, 1.0)).save(os.path.join(args.preview, f"{name}_atlas.png"))


if __name__ == "__main__":
    main()
