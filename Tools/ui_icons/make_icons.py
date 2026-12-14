#!/usr/bin/env python3
"""
Iconos propios del menú (blancos sobre transparente, 128 px), dibujados con formas simples para que se lean bien en VR.
Se tiñen en el juego (azul, ámbar u oscuro). Salen en Assets/RailRush/Resources/RailRush/UI/icon_<nombre>.png.

Uso: python3 -I make_icons.py
"""
import math
import os

from PIL import Image, ImageDraw

S = 512          # se dibuja grande y se reduce (bordes suaves)
OUT = 128
W = (255, 255, 255, 255)
CLEAR = (0, 0, 0, 0)


def canvas():
    im = Image.new("RGBA", (S, S), CLEAR)
    return im, ImageDraw.Draw(im)


def car():
    im, d = canvas()
    # Carrocería de perfil: bajo, con cabina.
    d.rounded_rectangle((40, 250, 472, 350), 40, fill=W)
    d.polygon([(140, 255), (190, 170), (330, 170), (395, 255)], fill=W)
    d.polygon([(205, 190), (250, 190), (250, 245), (172, 245)], fill=CLEAR)
    d.polygon([(270, 190), (322, 190), (368, 245), (270, 245)], fill=CLEAR)
    for cx in (140, 372):
        d.ellipse((cx - 62, 290, cx + 62, 414), fill=CLEAR)
        d.ellipse((cx - 48, 304, cx + 48, 400), fill=W)
        d.ellipse((cx - 18, 334, cx + 18, 370), fill=CLEAR)
    return im


def gauge():
    im, d = canvas()
    d.arc((60, 90, 452, 482), 150, 390, fill=W, width=44)
    for k in range(7):
        a = math.radians(150 + k * 40)
        r0, r1 = 150, 120
        c = (256, 286)
        d.line([(c[0] + r0 * math.cos(a), c[1] + r0 * math.sin(a)), (c[0] + r1 * math.cos(a), c[1] + r1 * math.sin(a))], fill=W, width=18)
    a = math.radians(300)
    d.line([(256, 286), (256 + 150 * math.cos(a), 286 + 150 * math.sin(a))], fill=W, width=26)
    d.ellipse((222, 252, 290, 320), fill=W)
    return im


def track():
    im, d = canvas()
    # Circuito en forma de ocho alargado con la ranura marcada.
    d.rounded_rectangle((50, 130, 462, 382), 126, outline=W, width=70)
    d.rounded_rectangle((50, 130, 462, 382), 126, outline=CLEAR, width=8)
    d.rounded_rectangle((80, 160, 432, 352), 96, outline=CLEAR, width=6)
    d.rectangle((236, 100, 276, 175), fill=W)
    for k in range(4):
        d.rectangle((236 + (k % 2) * 20, 100 + k * 19, 256 + (k % 2) * 20, 119 + k * 19), fill=CLEAR)
    return im


def trophy():
    im, d = canvas()
    d.pieslice((130, 20, 382, 300), 0, 180, fill=W)
    d.rectangle((130, 80, 382, 160), fill=W)
    d.arc((60, 100, 190, 240), 90, 270, fill=W, width=30)
    d.arc((322, 100, 452, 240), 270, 450, fill=W, width=30)
    d.rectangle((226, 290, 286, 380), fill=W)
    d.rounded_rectangle((150, 380, 362, 450), 16, fill=W)
    return im


def people():
    im, d = canvas()
    for cx, s in ((180, 1.0), (340, 0.88)):
        r = 62 * s
        d.ellipse((cx - r, 150 - r, cx + r, 150 + r), fill=W)
        d.rounded_rectangle((cx - 110 * s, 240, cx + 110 * s, 430), int(90 * s), fill=W)
    d.ellipse((180 - 72, 150 - 72, 180 + 72, 150 + 72), outline=CLEAR, width=14)
    d.rounded_rectangle((180 - 124, 228, 180 + 124, 444), 100, outline=CLEAR, width=16)
    d.ellipse((180 - 62, 150 - 62, 180 + 62, 150 + 62), fill=W)
    d.rounded_rectangle((180 - 110, 240, 180 + 110, 430), 90, fill=W)
    return im


def gear():
    im, d = canvas()
    c, n = 256, 8
    for k in range(n):
        a = 2 * math.pi * k / n
        pts = []
        for da, r in ((-0.2, 150), (-0.13, 215), (0.13, 215), (0.2, 150)):
            pts.append((c + r * math.cos(a + da), c + r * math.sin(a + da)))
        d.polygon(pts, fill=W)
    d.ellipse((c - 165, c - 165, c + 165, c + 165), fill=W)
    d.ellipse((c - 70, c - 70, c + 70, c + 70), fill=CLEAR)
    return im


def flag():
    im, d = canvas()
    d.rectangle((90, 60, 122, 470), fill=W)
    x0, y0, cw, ch = 122, 70, 75, 62
    for i in range(4):
        for j in range(4):
            box = (x0 + i * cw, y0 + j * ch, x0 + (i + 1) * cw, y0 + (j + 1) * ch)
            d.rectangle(box, fill=W if (i + j) % 2 == 0 else CLEAR)
    d.rectangle((x0, y0, x0 + 4 * cw, y0 + 4 * ch), outline=W, width=10)
    return im


def wrench():
    im, d = canvas()
    im2 = Image.new("RGBA", (S, S), CLEAR)
    d2 = ImageDraw.Draw(im2)
    d2.rounded_rectangle((226, 150, 286, 470), 30, fill=W)
    d2.ellipse((156, 30, 356, 230), fill=W)
    d2.rectangle((231, 20, 281, 120), fill=CLEAR)
    d2.ellipse((236, 380, 276, 420), fill=CLEAR)
    return im2.rotate(-45, resample=Image.BICUBIC, center=(256, 256))


def chevron(left):
    im, d = canvas()
    pts = [(330, 80), (170, 256), (330, 432)] if left else [(182, 80), (342, 256), (182, 432)]
    d.line(pts, fill=W, width=70, joint="curve")
    for p in (pts[0], pts[2]):
        d.ellipse((p[0] - 35, p[1] - 35, p[0] + 35, p[1] + 35), fill=W)
    return im


def paint():
    im, d = canvas()
    d.rounded_rectangle((120, 60, 392, 250), 30, fill=W)
    d.rectangle((150, 90, 362, 150), fill=CLEAR)
    d.rectangle((236, 250, 276, 330), fill=W)
    d.rounded_rectangle((206, 320, 306, 470), 24, fill=W)
    return im


def shop():
    im, d = canvas()
    # Bolsa de la tienda con asas.
    d.rounded_rectangle((96, 180, 416, 460), 34, fill=W)
    d.arc((170, 70, 342, 250), 180, 360, fill=W, width=34)
    d.ellipse((168, 230, 200, 262), fill=CLEAR)
    d.ellipse((312, 230, 344, 262), fill=CLEAR)
    return im


def build():
    im, d = canvas()
    # Pieza de pista curva con un "+" (crear pistas).
    d.arc((40, 120, 420, 500), 180, 270, fill=W, width=110)
    d.line([(108, 350), (108, 470)], fill=CLEAR, width=10)
    d.arc((95, 175, 365, 445), 180, 270, fill=CLEAR, width=8)
    d.rectangle((330, 60, 380, 260), fill=W)
    d.rectangle((255, 135, 455, 185), fill=W)
    return im


def bolt():
    im, d = canvas()
    # Rayo (mejoras).
    d.polygon([(300, 40), (120, 290), (240, 290), (190, 472), (392, 200), (268, 200)], fill=W)
    return im


ICONS = {"coche": car, "garaje": gauge, "circuitos": track, "records": trophy, "multijugador": people,
         "ajustes": gear, "correr": flag, "preparar": wrench, "izquierda": lambda: chevron(True),
         "derecha": lambda: chevron(False), "pintura": paint,
         "tienda": shop, "crear": build, "mejoras": bolt}

if __name__ == "__main__":
    out = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "RailRush", "Resources", "RailRush", "UI")
    os.makedirs(out, exist_ok=True)
    for name, fn in ICONS.items():
        fn().resize((OUT, OUT), Image.LANCZOS).save(os.path.join(out, f"icon_{name}.png"), optimize=True)
    print("iconos:", ", ".join(ICONS))
