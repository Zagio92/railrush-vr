#!/usr/bin/env python3
"""
Anuncios inventados para los carteles del creador de pistas y la pancarta del semáforo (estilo RailRush VR Look:
azul #29A8FF, ámbar #FFB31A, fondo #141824; Rajdhani). Marcas inventadas, sin parecido con marcas reales.
Salida: carpeta indicada (por defecto Assets/RailRush/Resources/RailRush/Props), cartel_0..4.png y pancarta.png.

Uso: python3 -I make_ad_textures.py [carpeta]
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
FONTS = os.path.join(ROOT, "Assets", "RailRush", "Resources", "RailRush", "Fonts")
BLUE, AMBER, DARK, WHITE = (41, 168, 255), (255, 179, 26), (20, 24, 36), (245, 247, 250)
W, H = 1024, 432


def font(name, size):
    return ImageFont.truetype(os.path.join(FONTS, name), size)


def centered(d, y, text, f, fill):
    w = d.textlength(text, font=f)
    d.text(((W - w) / 2, y), text, font=f, fill=fill)


def grain(im):
    # Papel de cartel: un poco de grano y desgaste para que no parezca una pantalla.
    noise = Image.effect_noise(im.size, 18).convert("L").filter(ImageFilter.GaussianBlur(0.6))
    return Image.composite(im, Image.blend(im, Image.new("RGB", im.size, (0, 0, 0)), 0.06), noise)


def ad_railrush():
    im = Image.new("RGB", (W, H), DARK)
    d = ImageDraw.Draw(im)
    for i in range(14):
        x = -200 + i * 110
        d.polygon([(x, H), (x + 60, H), (x + 260, 0), (x + 200, 0)], fill=(26, 32, 48))
    centered(d, 70, "RAILRUSH", font("Rajdhani-Bold.ttf", 210), WHITE)
    d.rectangle((0, 300, W, 312), fill=AMBER)
    centered(d, 318, "VR  ·  SLOT RACING", font("Rajdhani-SemiBold.ttf", 86), BLUE)
    return im


def ad_oil():
    im = Image.new("RGB", (W, H), AMBER)
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, 330, H), fill=DARK)
    # Gota de aceite con brillo.
    d.ellipse((75, 150, 255, 330), fill=AMBER)
    d.polygon([(165, 50), (252, 225), (78, 225)], fill=AMBER)
    d.ellipse((115, 215, 150, 285), fill=(255, 225, 150))
    d.text((370, 50), "BESTIA", font=font("Rajdhani-Bold.ttf", 190), fill=DARK)
    d.text((375, 255), "ACEITES V8", font=font("Rajdhani-SemiBold.ttf", 110), fill=(120, 60, 0))
    return im


def ad_tires():
    im = Image.new("RGB", (W, H), WHITE)
    d = ImageDraw.Draw(im)
    for r in range(180, 40, -28):
        d.ellipse((90 - r + 90, 216 - r, 90 + r + 90, 216 + r), outline=DARK, width=18)
    d.text((420, 60), "SAETA", font=font("Rajdhani-Bold.ttf", 190), fill=DARK)
    d.text((424, 260), "NEUMÁTICOS", font=font("Rajdhani-SemiBold.ttf", 104), fill=BLUE)
    return im


def ad_energy():
    im = Image.new("RGB", (W, H), BLUE)
    d = ImageDraw.Draw(im)
    d.polygon([(110, 30), (40, 230), (130, 230), (80, 400), (260, 160), (165, 160), (230, 30)], fill=AMBER)
    d.text((320, 40), "CHISPA", font=font("Rajdhani-Bold.ttf", 200), fill=WHITE)
    d.text((326, 255), "ENERGY DRINK", font=font("Rajdhani-SemiBold.ttf", 100), fill=DARK)
    return im


def ad_gt():
    im = Image.new("RGB", (W, H), (12, 14, 20))
    d = ImageDraw.Draw(im)
    # Dos filas de cuadros de bandera a lo largo de la base.
    for i in range(0, W, 40):
        for row in range(2):
            if (i // 40 + row) % 2 == 0:
                d.rectangle((i, H - 80 + row * 40, i + 40, H - 40 + row * 40), fill=WHITE)
    centered(d, 30, "FILIGRANA", font("Rajdhani-Bold.ttf", 180), AMBER)
    centered(d, 215, "GRAN TURISMO", font("Rajdhani-SemiBold.ttf", 90), WHITE)
    return im


def banner():
    im = Image.new("RGB", (1024, 128), DARK)
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, 1024, 10), fill=AMBER)
    d.rectangle((0, 118, 1024, 128), fill=AMBER)
    f = font("Rajdhani-Bold.ttf", 96)
    t = "RAILRUSH  VR"
    w = d.textlength(t, font=f)
    d.text(((1024 - w) / 2, 4), t, font=f, fill=WHITE)
    return im


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Assets", "RailRush", "Resources", "RailRush", "Props")
    os.makedirs(out, exist_ok=True)
    for i, fn in enumerate([ad_railrush, ad_oil, ad_tires, ad_energy, ad_gt]):
        grain(fn()).save(os.path.join(out, f"cartel_{i}.png"), optimize=True)
    banner().save(os.path.join(out, "pancarta.png"), optimize=True)
    print("anuncios en", out)
