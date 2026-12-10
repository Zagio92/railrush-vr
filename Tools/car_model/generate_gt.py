#!/usr/bin/env python3
"""
Genera el modelo del coche GT de RailRush VR (escala ~1:32) como JSON de malla,
que el juego carga en tiempo de ejecución (Assets/RailRush/Resources/RailRush/Cars/).

Convención de Unity: X derecha, Y arriba, Z adelante (hacia el morro), metros.
Origen: centro del coche a nivel del suelo. Las caras se orientan hacia fuera
comprobando la normal contra una dirección "exterior" conocida.

Uso:  python3 generate_gt.py  [carpeta_salida]
Sin dependencias externas (solo la biblioteca estándar).
"""
import json
import math
import os
import sys

OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(
    os.path.dirname(__file__), "..", "..", "Assets", "RailRush", "Resources", "RailRush", "Cars")

# ---------------------------------------------------------------------------
# Dimensiones (m). Un GT de ~4,6 m a escala 1:32.
L = 0.146          # largo total
FRONT = L * 0.5    # z del morro
REAR = -L * 0.5    # z de la cola
AXLE_F = 0.046     # eje delantero
AXLE_R = -0.041    # eje trasero
WHEEL_R = 0.0108
WHEEL_W_F = 0.0085
WHEEL_W_R = 0.0105
TRACK_HALF = 0.0235  # centro de rueda en X


def lerp(a, b, t):
    return a + (b - a) * t


def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def interp(table, z):
    """Interpolación suave en una tabla [(z, valor)] ordenada de cola a morro."""
    if z <= table[0][0]:
        return table[0][1]
    for (z0, v0), (z1, v1) in zip(table, table[1:]):
        if z <= z1:
            return lerp(v0, v1, smooth((z - z0) / (z1 - z0)))
    return table[-1][1]


# Perfil lateral (altura del borde superior de la carrocería) y planta (semiancho).
TOP = [(REAR, 0.0215), (REAR + 0.006, 0.0250), (-0.050, 0.0258), (-0.030, 0.0245),
       (0.012, 0.0232), (0.036, 0.0240), (0.050, 0.0238), (0.062, 0.0195), (FRONT - 0.004, 0.0130), (FRONT, 0.0100)]
HALF_W = [(REAR, 0.0262), (REAR + 0.008, 0.0300), (AXLE_R, 0.0318), (-0.018, 0.0300),
          (0.010, 0.0290), (AXLE_F, 0.0312), (0.062, 0.0290), (FRONT - 0.003, 0.0235), (FRONT, 0.0200)]
BOTTOM = 0.0045    # altura de la carrocería sobre el suelo
ARCH_R = WHEEL_R + 0.0016


def bottom_at(z):
    """Borde inferior: sube en arco sobre cada rueda (pasos de rueda)."""
    y = BOTTOM
    for axle in (AXLE_F, AXLE_R):
        d = abs(z - axle)
        if d < ARCH_R:
            y = max(y, WHEEL_R + math.sqrt(ARCH_R * ARCH_R - d * d) - 0.0005)
    return y


# ---------------------------------------------------------------------------
class MeshBuilder:
    def __init__(self):
        self.v = []
        self.n = []
        self.subs = {}

    def add_vertex(self, p, n=(0, 0, 0)):
        self.v.append(list(p))
        self.n.append(list(n))
        return len(self.v) - 1

    def tri(self, mat, a, b, c, outward):
        pa, pb, pc = self.v[a], self.v[b], self.v[c]
        u = [pb[i] - pa[i] for i in range(3)]
        w = [pc[i] - pa[i] for i in range(3)]
        nrm = [u[1] * w[2] - u[2] * w[1], u[2] * w[0] - u[0] * w[2], u[0] * w[1] - u[1] * w[0]]
        if sum(nrm[i] * outward[i] for i in range(3)) < 0:
            b, c = c, b
            nrm = [-x for x in nrm]
        self.subs.setdefault(mat, []).extend([a, b, c])
        for idx in (a, b, c):
            for i in range(3):
                self.n[idx][i] += nrm[i]

    def finish(self):
        for nn in self.n:
            l = math.sqrt(sum(x * x for x in nn)) or 1.0
            for i in range(3):
                nn[i] /= l


def superellipse_ring(cx, y0, y1, hw, z, segs, exp=3.2, flat_bottom=True):
    """Sección transversal redondeada entre y0 (abajo) e y1 (arriba) con semiancho hw."""
    pts = []
    cy = (y0 + y1) * 0.5
    hh = (y1 - y0) * 0.5
    for i in range(segs):
        a = 2 * math.pi * i / segs
        c, s = math.cos(a), math.sin(a)
        x = hw * math.copysign(abs(c) ** (2 / exp), c)
        y = hh * math.copysign(abs(s) ** (2 / (exp if s > 0 or not flat_bottom else 8)), s)
        pts.append((cx + x, cy + y, z))
    return pts


def loft(mb, stations, mat_fn, cap=True):
    """stations: lista de (z, [puntos del anillo]); mat_fn(p_centro, normal_aprox) -> material."""
    rings = []
    for z, pts in stations:
        rings.append([mb.add_vertex(p) for p in pts])
    centers = []
    for z, pts in stations:
        cx = sum(p[0] for p in pts) / len(pts)
        cy = sum(p[1] for p in pts) / len(pts)
        centers.append((cx, cy, z))
    segs = len(rings[0])
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        c = centers[k]
        for i in range(segs):
            j = (i + 1) % segs
            a, b, cc, d = r0[i], r0[j], r1[j], r1[i]
            p = mb.v[a]
            out = (p[0] - c[0], p[1] - c[1], 0.0)
            mid = [(mb.v[a][t] + mb.v[cc][t]) * 0.5 for t in range(3)]
            mat = mat_fn(mid, out)
            mb.tri(mat, a, b, cc, out)
            mb.tri(mat, a, cc, d, out)
    if cap:
        for k, sign in ((0, -1), (len(rings) - 1, 1)):
            z, pts = stations[k]
            c = centers[k]
            ci = mb.add_vertex(c)
            ring = [mb.add_vertex(p) for p in pts]  # vértices propios: arista viva
            for i in range(segs):
                mat = mat_fn(c, (0, 0, sign))
                mb.tri(mat, ci, ring[i], ring[(i + 1) % segs], (0, 0, sign))


def box(mb, mat, center, size, rot_x=0.0):
    cx, cy, cz = center
    sx, sy, sz = (s * 0.5 for s in size)
    cr, sr = math.cos(rot_x), math.sin(rot_x)

    def P(x, y, z):
        # rotación alrededor de X
        y2 = y * cr - z * sr
        z2 = y * sr + z * cr
        return (cx + x, cy + y2, cz + z2)

    faces = [((1, 0, 0), [(sx, -sy, -sz), (sx, sy, -sz), (sx, sy, sz), (sx, -sy, sz)]),
             ((-1, 0, 0), [(-sx, -sy, -sz), (-sx, -sy, sz), (-sx, sy, sz), (-sx, sy, -sz)]),
             ((0, 1, 0), [(-sx, sy, -sz), (-sx, sy, sz), (sx, sy, sz), (sx, sy, -sz)]),
             ((0, -1, 0), [(-sx, -sy, -sz), (sx, -sy, -sz), (sx, -sy, sz), (-sx, -sy, sz)]),
             ((0, 0, 1), [(-sx, -sy, sz), (sx, -sy, sz), (sx, sy, sz), (-sx, sy, sz)]),
             ((0, 0, -1), [(-sx, -sy, -sz), (-sx, sy, -sz), (sx, sy, -sz), (sx, -sy, -sz)])]
    for n, quad in faces:
        ny = n[1] * cr - n[2] * sr
        nz = n[1] * sr + n[2] * cr
        nn = (n[0], ny, nz)
        ids = [mb.add_vertex(P(*q)) for q in quad]
        mb.tri(mat, ids[0], ids[1], ids[2], nn)
        mb.tri(mat, ids[0], ids[2], ids[3], nn)


def ellipsoid(mb, mat, center, radii, segs=12, rings=8):
    cx, cy, cz = center
    rx, ry, rz = radii
    grid = []
    for i in range(rings + 1):
        th = math.pi * i / rings
        row = []
        for j in range(segs):
            ph = 2 * math.pi * j / segs
            p = (cx + rx * math.sin(th) * math.cos(ph), cy + ry * math.cos(th), cz + rz * math.sin(th) * math.sin(ph))
            row.append(mb.add_vertex(p))
        grid.append(row)
    for i in range(rings):
        for j in range(segs):
            a, b = grid[i][j], grid[i][(j + 1) % segs]
            c, d = grid[i + 1][(j + 1) % segs], grid[i + 1][j]
            pa = mb.v[a]
            out = (pa[0] - cx, pa[1] - cy, pa[2] - cz)
            if i > 0:
                mb.tri(mat, a, b, c, out)
            if i < rings - 1:
                mb.tri(mat, a, c, d, out)


# ---------------------------------------------------------------------------
def build_body():
    mb = MeshBuilder()
    segs = 64

    def body_mat(p, n):
        x, y, z = p
        nl = math.sqrt(n[0] ** 2 + n[1] ** 2 + n[2] ** 2) or 1
        ny = n[1] / nl
        if ny < -0.5:
            return "dark"  # bajos
        if abs(x) < 0.0060 and ny > 0.25:
            return "accent"  # franja central de morro a cola
        return "paint"

    # Carrocería principal.
    stations = []
    n = 90
    for k in range(n + 1):
        t = k / n
        # más estaciones cerca de los extremos
        t = 0.5 - 0.5 * math.cos(math.pi * t)
        z = lerp(REAR, FRONT, t)
        y0 = bottom_at(z)
        y1 = interp(TOP, z)
        hw = interp(HALF_W, z)
        if y1 - y0 < 0.004:
            y0 = y1 - 0.004
        stations.append((z, superellipse_ring(0.0, y0, y1, hw, z, segs, exp=3.4)))
    loft(mb, stations, body_mat)

    # Suelo / chasis (tapa los huecos de los pasos de rueda).
    box(mb, "dark", (0, BOTTOM + 0.002, (AXLE_F + AXLE_R) * 0.5), (0.034, 0.004, L * 0.92))

    # Cabina: cristal con techo pintado.
    CAB_TOP = [(-0.040, 0.0255), (-0.028, 0.0300), (-0.012, 0.0330), (0.002, 0.0330), (0.014, 0.0290), (0.024, 0.0238)]
    CAB_W = [(-0.040, 0.0150), (-0.028, 0.0195), (-0.010, 0.0205), (0.010, 0.0195), (0.024, 0.0160)]

    def cab_mat(p, n):
        nl = math.sqrt(n[0] ** 2 + n[1] ** 2 + n[2] ** 2) or 1
        roof = n[1] / nl > 0.55 and -0.027 < p[2] < 0.006 and abs(p[0]) < 0.0135
        if roof and abs(p[0]) < 0.0060:
            return "accent"  # la franja sigue por el techo
        if roof:
            return "paint"  # techo
        return "glass"

    cab = []
    m = 40
    for k in range(m + 1):
        z = lerp(-0.040, 0.024, k / m)
        y1 = interp(CAB_TOP, z)
        y0 = interp(TOP, z) - 0.004
        hw = interp(CAB_W, z)
        cab.append((z, superellipse_ring(0.0, y0, max(y1, y0 + 0.002), hw, z, 32, exp=2.6)))
    loft(mb, cab, cab_mat)

    # Faros delanteros y pilotos traseros.
    for sx in (-1, 1):
        ellipsoid(mb, "lightFront", (sx * 0.0185, 0.0128, FRONT - 0.0085), (0.0062, 0.0022, 0.0060))
        box(mb, "lightRear", (sx * 0.019, 0.0200, REAR + 0.0006), (0.014, 0.0035, 0.0016))
    # Toma de aire delantera y difusor trasero.
    box(mb, "dark", (0, 0.0075, FRONT - 0.0012), (0.026, 0.0040, 0.0020))
    box(mb, "dark", (0, 0.0085, REAR + 0.0008), (0.034, 0.0060, 0.0020))
    # Splitter delantero.
    box(mb, "dark", (0, 0.0038, FRONT - 0.0065), (0.044, 0.0010, 0.0090))

    # Alerón trasero sobre dos soportes.
    wing_z = REAR + 0.010
    box(mb, "accent", (0, 0.0335, wing_z), (0.060, 0.0016, 0.0120), rot_x=math.radians(-8))
    for sx in (-1, 1):
        box(mb, "dark", (sx * 0.0300, 0.0322, wing_z), (0.0012, 0.0055, 0.0130))  # placas laterales
        box(mb, "dark", (sx * 0.0120, 0.0285, wing_z + 0.001), (0.0018, 0.0080, 0.0050))  # soportes

    # Retrovisores.
    for sx in (-1, 1):
        ellipsoid(mb, "paint", (sx * 0.0255, 0.0255, 0.020), (0.0035, 0.0018, 0.0022), segs=8, rings=5)

    # Escapes.
    for sx in (-1, 1):
        ellipsoid(mb, "chrome", (sx * 0.010, 0.0090, REAR - 0.0003), (0.0017, 0.0017, 0.0025), segs=10, rings=6)

    # Guía (pala que va en la ranura), bajo el morro.
    box(mb, "dark", (0, 0.0035, AXLE_F + 0.012), (0.0012, 0.0070, 0.0110))

    mb.finish()
    return mb


def build_wheel(width):
    """Rueda centrada en el origen, eje en X. Neumático + llanta de 5 radios en la cara exterior (+X)."""
    mb = MeshBuilder()
    segs = 36
    r_out = WHEEL_R
    r_rim = WHEEL_R * 0.68
    hw = width * 0.5
    bulge = 0.0009

    # Banda de rodadura con hombros redondeados.
    prof = [(-hw, r_rim + 0.0004), (-hw, r_out - 0.0012), (-hw + 0.0008, r_out - 0.0002),
            (hw - 0.0008, r_out - 0.0002), (hw, r_out - 0.0012), (hw, r_rim + 0.0004)]
    rows = []
    for px, pr in prof:
        row = []
        for j in range(segs):
            a = 2 * math.pi * j / segs
            row.append(mb.add_vertex((px, pr * math.cos(a), pr * math.sin(a))))
        rows.append(row)
    for i in range(len(rows) - 1):
        for j in range(segs):
            a, b = rows[i][j], rows[i][(j + 1) % segs]
            c, d = rows[i + 1][(j + 1) % segs], rows[i + 1][j]
            p = mb.v[a]
            q = mb.v[d]
            mid = (0.5 * (p[0] + q[0]), 0.5 * (p[1] + q[1]), 0.5 * (p[2] + q[2]))
            # exterior: radial, salvo en los flancos (hacia los lados)
            if abs(prof[i][0] - prof[i + 1][0]) < 1e-6:
                out = (math.copysign(1, prof[i][0]), 0, 0)
            else:
                out = (0, mid[1], mid[2])
            mb.tri("tire", a, b, c, out)
            mb.tri("tire", a, c, d, out)

    # Caras de la llanta (exterior +X con radios, interior -X liso).
    for side in (1, -1):
        x = side * (hw - 0.0002)
        center = mb.add_vertex((x + side * 0.0003, 0, 0))
        n_spokes = 5
        rings = [r_rim + 0.0004, r_rim, r_rim * 0.86, r_rim * 0.38, r_rim * 0.22]
        verts = []
        for k, rr in enumerate(rings):
            row = []
            for j in range(segs):
                a = 2 * math.pi * j / segs
                dx = 0.0 if k < 2 else -side * 0.0004 * (k - 1)
                row.append(mb.add_vertex((x + dx, rr * math.cos(a), rr * math.sin(a))))
            verts.append(row)
        out = (side, 0, 0)
        for k in range(len(rings) - 1):
            for j in range(segs):
                a, b = verts[k][j], verts[k][(j + 1) % segs]
                c, d = verts[k + 1][(j + 1) % segs], verts[k + 1][j]
                if k == 0:
                    mat = "chrome"  # labio de la llanta
                elif k == 2 and side == 1:
                    # anillo de radios: 5 radios cromados y huecos oscuros
                    ang = (j + 0.5) / segs * n_spokes
                    frac = ang - math.floor(ang)
                    mat = "chrome" if frac < 0.42 else "darkRim"
                elif k == 1:
                    mat = "chrome"
                else:
                    mat = "chrome" if side == 1 else "darkRim"
                mb.tri(mat, a, b, c, out)
                mb.tri(mat, a, c, d, out)
        inner = verts[-1]
        for j in range(segs):
            mb.tri("darkRim", center, inner[j], inner[(j + 1) % segs], out)

    mb.finish()
    return mb


def export(mb, name, extra=None):
    os.makedirs(OUT, exist_ok=True)
    data = {
        "name": name,
        "vertices": [round(c, 6) for p in mb.v for c in p],
        "normals": [round(c, 4) for p in mb.n for c in p],
        "submeshes": [{"material": k, "triangles": v} for k, v in mb.subs.items()],
    }
    if extra:
        data.update(extra)
    path = os.path.join(OUT, name + ".json")
    with open(path, "w") as f:
        json.dump(data, f, separators=(",", ":"))
    print(f"{path}: {len(mb.v)} vértices, {sum(len(t) for t in mb.subs.values()) // 3} triángulos")


if __name__ == "__main__":
    export(build_body(), "gt_body", {
        "wheels": [
            {"x": -TRACK_HALF, "y": WHEEL_R, "z": AXLE_F, "width": WHEEL_W_F, "mesh": "gt_wheel_front"},
            {"x": TRACK_HALF, "y": WHEEL_R, "z": AXLE_F, "width": WHEEL_W_F, "mesh": "gt_wheel_front"},
            {"x": -TRACK_HALF - 0.001, "y": WHEEL_R, "z": AXLE_R, "width": WHEEL_W_R, "mesh": "gt_wheel_rear"},
            {"x": TRACK_HALF + 0.001, "y": WHEEL_R, "z": AXLE_R, "width": WHEEL_W_R, "mesh": "gt_wheel_rear"},
        ],
        "guideZ": AXLE_F + 0.012,
        "wheelRadius": WHEEL_R,
        "length": L,
    })
    export(build_wheel(WHEEL_W_F), "gt_wheel_front")
    export(build_wheel(WHEEL_W_R), "gt_wheel_rear")
