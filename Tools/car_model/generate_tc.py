#!/usr/bin/env python3
"""
Genera el "Turismo 25" de RailRush VR: un turismo de carreras inventado con el estilo de los
campeonatos de turismos de finales de los 80 (carrocería de tres volúmenes, pasos de rueda
ensanchados en caja, faros dobles redondos, alerón sobre el maletero y llantas de malla).
Librea propia: amarillo arriba, blanco abajo con franja roja en diagonal y dorsal 25.
Sin marcas ni logotipos reales.

Misma convención y formato que generate_gt.py (X derecha, Y arriba, Z al morro, metros).
Uso:  python3 generate_tc.py  [carpeta_salida]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_gt as gt  # noqa: E402  (reutiliza MeshBuilder, loft, box, ellipsoid, export...)
from generate_gt import MeshBuilder, lerp, smooth, interp, loft, box, ellipsoid  # noqa: E402

if len(sys.argv) > 1:
    gt.OUT = sys.argv[1]

# Un turismo de ~4,35 m a escala 1:32.
L = 0.136
FRONT = L * 0.5
REAR = -L * 0.5
AXLE_F = 0.041
AXLE_R = -0.039
WHEEL_R = 0.0102
WHEEL_W_F = 0.0080
WHEEL_W_R = 0.0090
TRACK_HALF = 0.0228
BOTTOM = 0.0040
ARCH_R = WHEEL_R + 0.0014

# Altura del borde superior de la parte baja (capó, cintura, maletero) y semiancho.
TOP = [(REAR, 0.0230), (REAR + 0.003, 0.0262), (-0.040, 0.0268), (-0.030, 0.0270),
       (0.020, 0.0262), (0.050, 0.0248), (FRONT - 0.003, 0.0232), (FRONT, 0.0200)]
HALF_W = [(REAR, 0.0262), (REAR + 0.004, 0.0272), (AXLE_R - 0.012, 0.0274), (AXLE_R - 0.007, 0.0290),
          (AXLE_R + 0.007, 0.0290), (AXLE_R + 0.012, 0.0272), (AXLE_F - 0.012, 0.0270),
          (AXLE_F - 0.007, 0.0286), (AXLE_F + 0.007, 0.0286), (AXLE_F + 0.012, 0.0270),
          (FRONT - 0.003, 0.0266), (FRONT, 0.0258)]

# Cabina: base, techo y anchuras.
CAB_Z0, CAB_Z1 = -0.040, 0.020          # base de la luna trasera y del parabrisas
ROOF = [(CAB_Z0, 0.0262), (-0.026, 0.0410), (-0.020, 0.0425), (0.000, 0.0425), (0.004, 0.0418), (CAB_Z1, 0.0262)]
CAB_W_BASE = 0.0255
CAB_W_TOP = 0.0195


def bottom_at(z):
    y = BOTTOM
    for axle in (AXLE_F, AXLE_R):
        d = abs(z - axle)
        if d < ARCH_R:
            y = max(y, WHEEL_R + math.sqrt(ARCH_R * ARCH_R - d * d) - 0.0004)
    return y


def boxy_ring(y0, y1, hw_bottom, hw_top, z, segs, exp=7.0):
    """Sección casi rectangular con esquinas redondeadas; el ancho puede variar de abajo a arriba."""
    pts = []
    cy = (y0 + y1) * 0.5
    hh = (y1 - y0) * 0.5
    for i in range(segs):
        a = 2 * math.pi * i / segs
        c, s = math.cos(a), math.sin(a)
        x = math.copysign(abs(c) ** (2 / exp), c)
        y = hh * math.copysign(abs(s) ** (2 / exp), s)
        t = (y + hh) / (2 * hh) if hh > 0 else 0
        hw = lerp(hw_bottom, hw_top, t)
        pts.append((x * hw, cy + y, z))
    return pts


# --- Librea ----------------------------------------------------------------
def stripe_y(z):
    """Línea que separa el blanco de abajo del amarillo: sube en diagonal hacia la cola."""
    return 0.0130 + max(0.0, (0.018 - z)) * 0.10


def body_mat(p, n):
    nl = math.sqrt(n[0] ** 2 + n[1] ** 2 + n[2] ** 2) or 1
    if n[1] / nl < -0.5:
        return "dark"
    return "paint"


def side_x(z, y):
    """Semiancho de la carrocería a la altura y en la sección z (para pegar vinilos al costado)."""
    y0, y1, hw = bottom_at(z), interp(TOP, z), interp(HALF_W, z)
    pts = boxy_ring(y0, y1, hw, hw - 0.0018, z, 720, exp=9.0)
    best = None
    for i in range(len(pts)):
        pa, pb = pts[i], pts[(i + 1) % len(pts)]
        if pa[0] <= 0 or pb[0] <= 0:
            continue
        if (pa[1] - y) * (pb[1] - y) <= 0 and pa[1] != pb[1]:
            t = (y - pa[1]) / (pb[1] - pa[1])
            x = pa[0] + (pb[0] - pa[0]) * t
            best = x if best is None else max(best, x)
    return best


def side_decal(mb, mat, z0, z1, ylo, yhi, offset=0.00025, steps=None):
    """Vinilo pegado a ambos costados entre z0 y z1, de ylo(z) a yhi(z) (funciones o constantes)."""
    flo = ylo if callable(ylo) else (lambda z, v=ylo: v)
    fhi = yhi if callable(yhi) else (lambda z, v=yhi: v)
    steps = steps or max(2, int((z1 - z0) / 0.0015))
    for sx in (-1, 1):
        prev = None
        for k in range(steps + 1):
            z = lerp(z0, z1, k / steps)
            lo = max(flo(z), bottom_at(z) + 0.0006)
            hi = min(fhi(z), interp(TOP, z) - 0.0008)
            cur = None
            if hi > lo + 0.0002:
                rows = 6
                col = []
                for r in range(rows + 1):
                    y = lerp(lo, hi, r / rows)
                    x = side_x(z, y)
                    if x is None:
                        col = None
                        break
                    col.append((sx * (x + offset), y, z))
                cur = col
            if prev and cur:
                for r in range(len(cur) - 1):
                    quad(mb, mat, prev[r], cur[r], cur[r + 1], prev[r + 1], (sx, 0, 0))
            prev = cur


def quad(mb, mat, a, b, c, d, outward):
    ids = [mb.add_vertex(p) for p in (a, b, c, d)]
    mb.tri(mat, ids[0], ids[1], ids[2], outward)
    mb.tri(mat, ids[0], ids[2], ids[3], outward)


def disc(mb, mat, center, u, v, r, outward, segs=24):
    c = mb.add_vertex(center)
    ring = []
    for i in range(segs):
        a = 2 * math.pi * i / segs
        ring.append(mb.add_vertex(tuple(center[k] + r * (math.cos(a) * u[k] + math.sin(a) * v[k]) for k in range(3))))
    for i in range(segs):
        mb.tri(mat, c, ring[i], ring[(i + 1) % segs], outward)


# Dígitos de 7 segmentos: (x0, y0, x1, y1) en una celda de 1 x 2.
SEG = {"a": (0, 2, 1, 2), "b": (1, 1, 1, 2), "c": (1, 0, 1, 1), "d": (0, 0, 1, 0),
       "e": (0, 0, 0, 1), "f": (0, 1, 0, 2), "g": (0, 1, 1, 1)}
DIGITS = {"2": "abged", "5": "afgcd"}


def number(mb, mat, text, center, u, v, h, outward):
    """Escribe un número con segmentos sobre el plano (u = derecha, v = arriba)."""
    w = h * 0.5
    t = h * 0.16
    gap = w * 0.45
    total = len(text) * w + (len(text) - 1) * gap
    for i, ch in enumerate(text):
        ox = -total * 0.5 + i * (w + gap)
        for s in DIGITS[ch]:
            x0, y0, x1, y1 = SEG[s]
            ax, ay = ox + x0 * w, -h * 0.5 + y0 * h * 0.5
            bx, by = ox + x1 * w, -h * 0.5 + y1 * h * 0.5
            minx, maxx = min(ax, bx) - t * 0.5, max(ax, bx) + t * 0.5
            miny, maxy = min(ay, by) - t * 0.5, max(ay, by) + t * 0.5

            def P(px, py):
                return tuple(center[k] + px * u[k] + py * v[k] for k in range(3))
            quad(mb, mat, P(minx, miny), P(maxx, miny), P(maxx, maxy), P(minx, maxy), outward)


def build_body():
    mb = MeshBuilder()
    segs = 56

    # Parte baja (capó, puertas, maletero).
    stations = []
    n = 90
    for k in range(n + 1):
        t = 0.5 - 0.5 * math.cos(math.pi * k / n)
        z = lerp(REAR, FRONT, t)
        y0 = bottom_at(z)
        y1 = interp(TOP, z)
        hw = interp(HALF_W, z)
        # Costados ligeramente metidos arriba (caída de la cintura).
        stations.append((z, boxy_ring(y0, y1, hw, hw - 0.0018, z, segs, exp=9.0)))
    loft(mb, stations, body_mat)
    box(mb, "dark", (0, BOTTOM + 0.002, (AXLE_F + AXLE_R) * 0.5), (0.034, 0.004, L * 0.9))

    # Cabina de tres volúmenes: lunas casi rectas, techo plano pintado y montante central oscuro.
    def cab_mat(p, nn):
        nl = math.sqrt(nn[0] ** 2 + nn[1] ** 2 + nn[2] ** 2) or 1
        nx, ny, nz = nn[0] / nl, nn[1] / nl, nn[2] / nl
        x, y, z = p
        if y > 0.0412:
            return "paint"  # techo
        if (z > 0.006 or z < -0.024) and abs(x) < 0.0205:
            return "glass"  # parabrisas y luna trasera
        if abs(nx) > 0.55:
            # Ventanillas laterales con montante B oscuro; el resto, chapa.
            if 0.0292 < y < 0.0395 and -0.030 < z < 0.011:
                return "dark" if abs(z + 0.008) < 0.0018 else "glass"
            return "paint"
        return "paint"

    cab = []
    m = 48
    for k in range(m + 1):
        z = lerp(CAB_Z0, CAB_Z1, k / m)
        y0 = interp(TOP, z) - 0.003
        y1 = max(interp(ROOF, z), y0 + 0.002)
        cab.append((z, boxy_ring(y0, y1, CAB_W_BASE, CAB_W_TOP, z, 40, exp=6.0)))
    loft(mb, cab, cab_mat)

    # Frontal: panel negro entre faros, cuatro faros redondos y paragolpes con faldón.
    fz = FRONT + 0.0002
    box(mb, "dark", (0, 0.0168, fz - 0.0006), (0.046, 0.0058, 0.0014))
    for sx in (-1, 1):
        for xo in (0.0102, 0.0178):
            disc(mb, "lightFront", (sx * xo, 0.0168, fz + 0.0003), (1, 0, 0), (0, 1, 0), 0.0024, (0, 0, 1))
    box(mb, "dark", (0, 0.0060, FRONT - 0.0020), (0.050, 0.0030, 0.0050))   # faldón
    box(mb, "dark", (0, 0.0098, fz + 0.0001), (0.020, 0.0022, 0.0012))      # toma de aire
    for sx in (-1, 1):
        disc(mb, "lightFront", (sx * 0.0180, 0.0098, fz + 0.0003), (1, 0, 0), (0, 1, 0), 0.0012, (0, 0, 1))  # antinieblas

    # Trasera: pilotos anchos y panel oscuro.
    rz = REAR - 0.0002
    box(mb, "dark", (0, 0.0205, rz + 0.0006), (0.044, 0.0048, 0.0012))
    for sx in (-1, 1):
        box(mb, "lightRear", (sx * 0.0155, 0.0205, rz - 0.0001), (0.0120, 0.0040, 0.0010))
    ellipsoid(mb, "chrome", (0.016, 0.0065, REAR - 0.0002), (0.0016, 0.0016, 0.0025), segs=10, rings=6)

    # Alerón alto sobre el maletero (pintado) y labio trasero.
    wz = REAR + 0.0065
    box(mb, "paint", (0, 0.0305, wz), (0.050, 0.0014, 0.0085), rot_x=math.radians(-6))
    for sx in (-1, 1):
        box(mb, "paint", (sx * 0.0215, 0.0283, wz), (0.0030, 0.0040, 0.0070))

    # Retrovisores.
    for sx in (-1, 1):
        ellipsoid(mb, "paint", (sx * 0.0262, 0.0290, 0.016), (0.0030, 0.0018, 0.0020), segs=8, rings=5)

    # Dorsal 25 en las puertas (círculo blanco) y en el techo.
    for sx in (-1, 1):
        x = sx * side_x(-0.010, 0.0185)
        c = (x, 0.0185, -0.010)
        u = (0, 0, -sx)  # hacia la cola en el lado derecho, para que se lea desde fuera
        v = (0, 1, 0)
        disc(mb, "white", (c[0] + sx * 0.0006, c[1], c[2]), u, v, 0.0058, (sx, 0, 0), segs=28)
        number(mb, "number", "25", (c[0] + sx * 0.0008, c[1], c[2]), u, v, 0.0068, (sx, 0, 0))
    roof_c = (0, 0.0425 + 0.0003, -0.010)
    box(mb, "white", (0, 0.0425 + 0.0001, -0.010), (0.016, 0.0002, 0.012))
    number(mb, "number", "25", (roof_c[0], roof_c[1] + 0.0001, roof_c[2]), (1, 0, 0), (0, 0, 1), 0.0085, (0, 1, 0))

    # Patrocinadores inventados: rectángulos de color en capó y costados.
    box(mb, "accent", (0, 0.0250, 0.040), (0.024, 0.0004, 0.006))
    box(mb, "white", (0, 0.0251, 0.040), (0.018, 0.0004, 0.0022))
    # Librea: parte baja blanca con franja roja que sube en diagonal hacia la cola.
    side_decal(mb, "white", REAR + 0.0005, 0.018, 0.0, stripe_y)
    side_decal(mb, "accent", REAR + 0.0005, 0.018, stripe_y, lambda z: stripe_y(z) + 0.0032)
    # Patrocinadores inventados en las aletas delanteras y bajo las puertas.
    side_decal(mb, "sponsor", 0.047, 0.060, 0.0145, 0.0180, offset=0.0003)
    side_decal(mb, "white", -0.026, -0.004, 0.0062, 0.0085, offset=0.0004)

    # Guía bajo el morro.
    box(mb, "dark", (0, 0.0035, AXLE_F + 0.012), (0.0012, 0.0070, 0.0110))
    mb.finish()
    return mb


def build_wheel(width):
    """Llanta de malla (muchos radios finos) con neumático; eje en X, cara exterior +X."""
    mb = MeshBuilder()
    segs = 48
    r_out = WHEEL_R
    r_rim = WHEEL_R * 0.72
    hw = width * 0.5
    prof = [(-hw, r_rim + 0.0004), (-hw, r_out - 0.0011), (-hw + 0.0007, r_out - 0.0002),
            (hw - 0.0007, r_out - 0.0002), (hw, r_out - 0.0011), (hw, r_rim + 0.0004)]
    rows = []
    for px, pr in prof:
        rows.append([mb.add_vertex((px, pr * math.cos(2 * math.pi * j / segs), pr * math.sin(2 * math.pi * j / segs))) for j in range(segs)])
    for i in range(len(rows) - 1):
        for j in range(segs):
            a, b = rows[i][j], rows[i][(j + 1) % segs]
            c, d = rows[i + 1][(j + 1) % segs], rows[i + 1][j]
            p, q = mb.v[a], mb.v[d]
            mid = (0.5 * (p[0] + q[0]), 0.5 * (p[1] + q[1]), 0.5 * (p[2] + q[2]))
            out = (math.copysign(1, prof[i][0]), 0, 0) if abs(prof[i][0] - prof[i + 1][0]) < 1e-6 else (0, mid[1], mid[2])
            mb.tri("tire", a, b, c, out)
            mb.tri("tire", a, c, d, out)
    for side in (1, -1):
        x = side * (hw - 0.0002)
        center = mb.add_vertex((x - side * 0.0006, 0, 0))
        rings = [r_rim + 0.0004, r_rim, r_rim * 0.92, r_rim * 0.62, r_rim * 0.34, r_rim * 0.24]
        verts = []
        for k, rr in enumerate(rings):
            dx = 0.0 if k < 2 else -side * 0.00025 * (k - 1)
            verts.append([mb.add_vertex((x + dx, rr * math.cos(2 * math.pi * j / segs), rr * math.sin(2 * math.pi * j / segs))) for j in range(segs)])
        out = (side, 0, 0)
        for k in range(len(rings) - 1):
            for j in range(segs):
                a, b = verts[k][j], verts[k][(j + 1) % segs]
                c, d = verts[k + 1][(j + 1) % segs], verts[k + 1][j]
                if side == -1:
                    mat = "darkRim"
                elif k in (0, 1, 4):
                    mat = "chrome"  # labio, aro exterior y buje
                else:
                    # Malla: 12 radios cruzados (dos anillos desfasados).
                    ang = (j + 0.5) / segs * 12 + (0.5 if k == 3 else 0.0)
                    mat = "chrome" if (ang - math.floor(ang)) < 0.38 else "darkRim"
                mb.tri(mat, a, b, c, out)
                mb.tri(mat, a, c, d, out)
        for j in range(segs):
            mb.tri("chrome" if side == 1 else "darkRim", center, verts[-1][j], verts[-1][(j + 1) % segs], out)
    mb.finish()
    return mb


if __name__ == "__main__":
    gt.export(build_body(), "tc_body", {
        "wheels": [
            {"x": -TRACK_HALF, "y": WHEEL_R, "z": AXLE_F, "width": WHEEL_W_F, "mesh": "tc_wheel_front"},
            {"x": TRACK_HALF, "y": WHEEL_R, "z": AXLE_F, "width": WHEEL_W_F, "mesh": "tc_wheel_front"},
            {"x": -TRACK_HALF - 0.0005, "y": WHEEL_R, "z": AXLE_R, "width": WHEEL_W_R, "mesh": "tc_wheel_rear"},
            {"x": TRACK_HALF + 0.0005, "y": WHEEL_R, "z": AXLE_R, "width": WHEEL_W_R, "mesh": "tc_wheel_rear"},
        ],
        "guideZ": AXLE_F + 0.012,
        "wheelRadius": WHEEL_R,
        "length": L,
    })
    gt.export(build_wheel(WHEEL_W_F), "tc_wheel_front")
    gt.export(build_wheel(WHEEL_W_R), "tc_wheel_rear")
