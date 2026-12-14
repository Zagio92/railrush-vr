#!/usr/bin/env python3
"""
Calca un circuito a partir de una imagen EN PERSPECTIVA con los carriles dibujados en colores
(rojo, verde, azul y amarillo, como los planos de circuitos de 4 carriles) y lo convierte en piezas.

Pasos:
 1. Máscara de cada color y seguimiento de cada carril como curva cerrada (sigue recto en los cruces).
 2. Quita la perspectiva: busca la homografía (línea del horizonte + proporción + cizalla) con la que
    la separación entre carriles vecinos es la misma en todo el circuito.
 3. Escala: la separación entre carriles de la imagen = la del juego (7,8 cm).
 4. Línea central entre los dos carriles del medio, suavizado y rumbo.
 5. Douglas-Peucker sobre el rumbo -> rectas y curvas; después un ajuste por mínimos cuadrados de
    longitudes y ángulos para que el trazado pase por el original, respete el radio mínimo y cierre
    exacto (posición y rumbo).
 6. Puente: detecta dónde se cruza el trazado consigo mismo, eleva el paso superior (rampas suaves)
    y parte las piezas donde empiezan y acaban las rampas.
 7. Cambio de carril tras la salida y en la recta más larga del resto.

Uso:
  python3 trace_lanes.py plano.png --start 552,206 --rmin 0.25 --bridge 0.09 > piezas.cs
Requiere numpy, scipy y Pillow.
"""
import argparse
import json
import math
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy.optimize import least_squares, minimize
from scipy.spatial import cKDTree

sys.setrecursionlimit(20000)
LANE_SPACING = 0.078


# ---------- 1. Carriles ----------
def color_masks(img):
    a = np.asarray(img.convert("RGB")).astype(float) / 255
    mx, mn = a.max(-1), a.min(-1)
    sat = (mx - mn) / np.maximum(mx, 1e-6)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    d = np.maximum(mx - mn, 1e-6)
    h = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) / 6
    ok = (mx > 0.45) & (sat > 0.45)
    return {
        "red": ok & ((h < 0.05) | (h > 0.93)),
        "yellow": ok & (h > 0.11) & (h < 0.22),
        "green": ok & (h > 0.26) & (h < 0.42),
        "blue": ok & (h > 0.44) & (h < 0.6),
    }


def blur(m):
    f = m.astype(float)
    for _ in range(2):
        f = (f + np.roll(f, 1, 0) + np.roll(f, -1, 0) + np.roll(f, 1, 1) + np.roll(f, -1, 1)) / 5
    return f


def follow(F, p0, d0, step=1.5, maxn=12000):
    """Sigue una línea: en cada paso prueba direcciones en un abanico y elige la de más tinta,
    prefiriendo seguir recto (así cruza las intersecciones sin desviarse)."""
    H, W = F.shape
    p = np.array(p0, float)
    ang = math.atan2(d0[1], d0[0])
    out = [p.copy()]
    offs = np.radians(np.arange(-60, 61, 4))
    for i in range(maxn):
        best = None
        for o in offs:
            a = ang + o
            dv = np.array([math.cos(a), math.sin(a)])
            sc = 0.0
            for t in (2, 4, 6, 8):
                q = p + dv * t
                x, y = int(round(q[0])), int(round(q[1]))
                if 0 <= x < W and 0 <= y < H:
                    sc += F[y, x] * (1.0 if t <= 4 else 0.6)
            sc -= 0.08 * abs(o)
            if best is None or sc > best[0]:
                best = (sc, a)
        a = best[1] if best[0] > 0.02 else ang
        ang = 0.5 * ang + 0.5 * a if abs(a - ang) < 1 else a
        p = p + np.array([math.cos(ang), math.sin(ang)]) * step
        out.append(p.copy())
        if i > 300 and np.linalg.norm(p - out[0]) < step * 1.5:
            return np.array(out[:-1]), True
    return np.array(out), False


# ---------- 2. Perspectiva ----------
def homography(params):
    l1, l2, a, sh = params
    P = np.array([[1, 0, 0], [0, 1, 0], [l1 * 1e-3, l2 * 1e-3, 1]])
    A = np.array([[a, sh, 0], [0, 1, 0], [0, 0, 1]])
    return A @ P


def apply_h(Hm, p):
    q = np.c_[p, np.ones(len(p))] @ Hm.T
    return q[:, :2] / q[:, 2:3]


def rectify(lanes, pix, exclude):
    g, b = lanes["green"], lanes["blue"]
    gs = g[::6]
    gs = gs[np.linalg.norm(gs - exclude, axis=1) > 35]
    others = [b, pix["red"], pix["yellow"]]

    def cost(params):
        Hm = homography(params)
        w = np.c_[np.r_[g, pix["red"]], np.ones(len(g) + len(pix["red"]))] @ Hm.T[:, 2]
        if np.any(w <= 0.05):
            return 1e3
        G = apply_h(Hm, gs)
        ds = [cKDTree(apply_h(Hm, S)).query(G)[0] for S in others]
        c = 0.0
        for d in ds:
            d = d[d < np.median(d) * 1.8]
            c += np.std(d) / np.mean(d)
        m = [np.median(d) for d in ds]
        return c + abs(m[0] - m[1]) / m[0]

    best = None
    for l2 in (0, -2, -4, -6):
        for a in (0.5, 1, 2):
            r = minimize(cost, [0, l2, a, 0], method="Nelder-Mead", options={"maxiter": 3000, "xatol": 1e-4, "fatol": 1e-6})
            if best is None or r.fun < best.fun:
                best = r
    print(f"// perspectiva: coste {best.fun:.3f} (sin corregir {cost([0, 0, 1, 0]):.3f})", file=sys.stderr)
    return homography(best.x)


# ---------- utilidades de trazado ----------
def resample(P, step):
    Q = np.vstack([P, P[:1]])
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(Q, axis=0), axis=1))]
    s = np.arange(0, d[-1], step)
    return np.stack([np.interp(s, d, Q[:, 0]), np.interp(s, d, Q[:, 1])], 1)


def smooth(P, w):
    k = np.ones(w) / w
    out = np.empty_like(P)
    for i in range(2):
        ext = np.r_[P[-w:, i], P[:, i], P[:w, i]]
        out[:, i] = np.convolve(ext, k, "same")[w:-w]
    return out


def walk(Ls, As, step=None):
    """Recorre piezas (longitud, ángulo + = izquierda) igual que TrackPath.cs. Devuelve extremos
    (o puntos cada 'step' metros con su s) y el rumbo final en grados (+ = derecha)."""
    x = z = 0.0
    yaw = 0.0
    ends, pts = [], [(0.0, 0.0, 0.0)]
    s = 0.0
    for L, A in zip(Ls, As):
        n = max(1, int(math.ceil(L / step))) if step else 1
        for _ in range(n):
            l = L / n
            if abs(A) < 1e-9:
                x += l * math.sin(yaw)
                z += l * math.cos(yaw)
            else:
                th = math.radians(abs(A)) * l / L
                r = L / math.radians(abs(A))
                side = 1 if A > 0 else -1
                rx, rz = math.cos(yaw), -math.sin(yaw)
                cx, cz = x - side * r * rx, z - side * r * rz
                yaw -= side * th
                x, z = cx + side * r * math.cos(yaw), cz + side * r * (-math.sin(yaw))
            s += l
            if step:
                pts.append((x, z, s))
        ends.append((x, z))
    return (np.array(pts) if step else np.array(ends)), math.degrees(yaw)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("image")
    ap.add_argument("--start", default="552,206", help="punto de la línea de salida en la imagen (x,y)")
    ap.add_argument("--cross", default="445,122", help="zona del cruce en la imagen (se excluye al medir carriles)")
    ap.add_argument("--rmin", type=float, default=0.25, help="radio mínimo de la línea central (m)")
    ap.add_argument("--tol", type=float, default=4.0, help="tolerancia de rumbo (grados)")
    ap.add_argument("--rstraight", type=float, default=1.0, help="arcos más abiertos que esto y < 12° pasan a recta (m)")
    ap.add_argument("--bridge", type=float, default=0.09, help="altura del puente (m)")
    ap.add_argument("--ramp", type=float, default=1.3, help="largo de cada rampa del puente (m)")
    ap.add_argument("--flat", type=float, default=0.28, help="medio tramo llano sobre el cruce (m)")
    ap.add_argument("--debug", default=None, help="carpeta para imágenes de control")
    args = ap.parse_args()

    img = Image.open(args.image)
    masks = color_masks(img)
    start_px = np.array([float(v) for v in args.start.split(",")])
    cross_px = np.array([float(v) for v in args.cross.split(",")])

    lanes = {}
    for k in ("green", "blue"):
        col = masks[k][:, int(start_px[0])]
        ys = np.nonzero(col)[0]
        ys = ys[np.abs(ys - start_px[1]) < 40]
        path, closed = follow(blur(masks[k]), (start_px[0], ys.mean()), (1, -0.25))
        if not closed:
            sys.exit(f"no se pudo seguir el carril {k}")
        lanes[k] = path
    pix = {k: np.stack(np.nonzero(m)[::-1], 1).astype(float) for k, m in masks.items()}
    Hm = rectify(lanes, pix, cross_px)

    g, b = apply_h(Hm, lanes["green"]), apply_h(Hm, lanes["blue"])
    sep = np.median(cKDTree(b).query(g)[0])
    scale = LANE_SPACING / sep
    ng, nb = len(g), len(b)
    C = []
    for i, p in enumerate(g):
        j0 = int(i * nb / ng)
        idx = np.arange(j0 - 60, j0 + 61) % nb
        j = idx[np.argmin(np.linalg.norm(b[idx] - p, axis=1))]
        C.append((p + b[j]) / 2)
    C = np.array(C) * scale
    C[:, 1] *= -1  # en la imagen y crece hacia abajo; en el juego +Z es "al fondo"
    P = resample(C, 0.01)
    P = smooth(smooth(P, 7), 7)
    step = 0.02
    P = resample(P, step)
    sp = apply_h(Hm, start_px[None])[0] * scale
    sp[1] *= -1
    i0 = int(np.argmin(np.linalg.norm(P - sp, axis=1)))
    P = np.roll(P, -i0, 0)
    n = len(P)
    t0 = P[1] - P[-1]
    ang = math.atan2(t0[0], t0[1])
    Rm = np.array([[math.cos(ang), -math.sin(ang)], [math.sin(ang), math.cos(ang)]])
    Q = (P - P[0]) @ Rm.T  # salida en el origen, mirando a +Z

    d = np.roll(Q, -1, 0) - np.roll(Q, 1, 0)
    th = np.unwrap(np.arctan2(d[:, 0], d[:, 1]))
    th = np.r_[th, th[-1] + (((th[0] - th[-1]) + math.pi) % (2 * math.pi) - math.pi)]
    s = np.arange(n + 1) * step
    turning = math.degrees(th[-1] - th[0])
    print(f"// línea central {n * step:.2f} m, giro total {turning:.0f}° (0° = se cruza consigo mismo)", file=sys.stderr)
    tol = math.radians(args.tol)

    def dp(a, c):
        if c - a < 2:
            return [a, c]
        idx = np.arange(a, c + 1)
        lin = th[a] + (th[c] - th[a]) * (s[idx] - s[a]) / (s[c] - s[a])
        err = np.abs(th[idx] - lin)
        k = int(np.argmax(err))
        if err[k] > tol:
            m = a + k
            return dp(a, m)[:-1] + dp(m, c)
        return [a, c]

    bk = dp(0, n)
    pcs = []
    for a, c in zip(bk, bk[1:]):
        L = s[c] - s[a]
        dth = -(th[c] - th[a])  # + = izquierda
        straight = abs(dth) < math.radians(3) or (L / abs(dth) > args.rstraight and abs(dth) < math.radians(12))
        if straight and pcs and pcs[-1][0] == "S":
            pcs[-1][1] += L
            pcs[-1][3] = c
        elif straight:
            pcs.append(["S", L, 0.0, c])
        elif pcs and pcs[-1][0] == "C" and np.sign(pcs[-1][2]) == np.sign(dth) and \
                abs(L / abs(dth) - pcs[-1][1] / abs(math.radians(pcs[-1][2]))) < 0.25 * L / abs(dth):
            pcs[-1][1] += L
            pcs[-1][2] += math.degrees(dth)
            pcs[-1][3] = c
        else:
            pcs.append(["C", L, math.degrees(dth), c])

    # ---------- 5. Ajuste por mínimos cuadrados ----------
    targets = np.array([Q[p[3] % n] for p in pcs])
    isC = np.array([p[0] == "C" for p in pcs])
    L0 = np.array([p[1] for p in pcs])
    A0 = np.array([p[2] for p in pcs])
    target_turn = round(turning / 360.0) * 360.0
    np_ = len(pcs)

    def unpack(v):
        As = np.zeros(np_)
        As[isC] = v[np_:]
        return v[:np_], As

    def res(v):
        Ls, As = unpack(v)
        E, yaw = walk(Ls, As)
        r = list((E - targets).ravel())
        r += list(E[-1] * 60)
        r.append(math.radians(-yaw - target_turn) * 30)
        R = Ls[isC] / np.radians(np.abs(As[isC]) + 1e-9)
        r += list(np.maximum(0, args.rmin - R) * 80)
        r += list((Ls - L0) * 0.05)
        return np.array(r)

    v0 = np.r_[L0, A0[isC]]
    v0[:np_][isC] = np.maximum(L0[isC], args.rmin * np.radians(np.abs(A0[isC])))
    lb = np.r_[np.full(np_, 0.05), np.where(A0[isC] > 0, 1.0, -200)]
    ub = np.r_[np.full(np_, 6), np.where(A0[isC] > 0, 200, -1.0)]
    sol = least_squares(res, np.clip(v0, lb + 1e-6, ub - 1e-6), bounds=(lb, ub), max_nfev=6000)
    Ls, As = unpack(sol.x)
    # Cierre de rumbo exacto: el resto, en la curva más grande.
    _, yaw = walk(Ls, As)
    big = int(np.argmax(np.abs(As)))
    As[big] += -yaw - target_turn  # yaw + = derecha, ángulo + = izquierda
    # Cierre de posición exacto con las dos rectas largas más perpendiculares entre sí.
    E, _ = walk(Ls, As)
    straights = sorted([i for i in range(np_) if not isC[i]], key=lambda i: -Ls[i])[:6]
    best = None
    for i in straights:
        for j in straights:
            if i >= j:
                continue
            base = walk(Ls, As)[0][-1]
            Li = Ls.copy(); Li[i] += 1
            Lj = Ls.copy(); Lj[j] += 1
            M = np.column_stack([walk(Li, As)[0][-1] - base, walk(Lj, As)[0][-1] - base])
            if abs(np.linalg.det(M)) < 0.3:
                continue
            dl = np.linalg.solve(M, -base)
            if Ls[i] + dl[0] > 0.1 and Ls[j] + dl[1] > 0.1 and (best is None or abs(dl).sum() < best[0]):
                best = (abs(dl).sum(), i, j, dl)
    _, i, j, dl = best
    Ls[i] += dl[0]
    Ls[j] += dl[1]
    E, yaw = walk(Ls, As)
    dev = np.linalg.norm(E - targets, axis=1)
    R = Ls[isC] / np.radians(np.abs(As[isC]))
    print(f"// ajuste: desvío medio {dev.mean() * 100:.1f} cm (máx {dev.max() * 100:.1f}), radio mínimo {R.min():.3f} m, "
          f"cierre {np.linalg.norm(E[-1]) * 1000:.3f} mm / {yaw + target_turn:.4f}°", file=sys.stderr)

    seq = [["S", float(L), 0.0] if not c else ["C", float(L), float(A)] for L, A, c in zip(Ls, As, isC)]  # [tipo, largo, ángulo]

    # ---------- 6. Puente ----------
    pts, _ = walk([p[1] for p in seq], [p[2] for p in seq], step=0.01)
    xy, ss = pts[:, :2], pts[:, 2]
    total = ss[-1]
    tree = cKDTree(xy)
    pairs = tree.query_pairs(0.03)
    crosses = []
    for a, c in pairs:
        dsep = abs(ss[a] - ss[c])
        if min(dsep, total - dsep) > 1.0:
            crosses.append((ss[a], ss[c]))
    if not crosses:
        sys.exit("no se encontró el cruce")
    sa = np.mean([min(x) for x in crosses])
    sb = np.mean([max(x) for x in crosses])

    def heading_change(s0):
        i = np.searchsorted(ss, s0)
        k0, k1 = max(0, i - 60), min(len(ss) - 2, i + 60)
        v0_ = xy[k0 + 1] - xy[k0]
        v1_ = xy[k1 + 1] - xy[k1]
        return abs(math.degrees(math.atan2(v0_[0] * v1_[1] - v0_[1] * v1_[0], v0_ @ v1_)))

    over = sa if heading_change(sa) > heading_change(sb) else sb
    under = sb if over == sa else sa
    print(f"// cruce: paso superior en s = {over:.2f} m, inferior en s = {under:.2f} m", file=sys.stderr)
    cuts = [over - args.flat - args.ramp, over - args.flat, over + args.flat, over + args.flat + args.ramp]
    cuts = [c % total for c in cuts]

    def height(s_):
        u = (s_ - (over - args.flat - args.ramp)) % total
        L1, L2, L3 = args.ramp, args.ramp + 2 * args.flat, 2 * args.ramp + 2 * args.flat
        if u <= L1:
            return args.bridge * u / L1
        if u <= L2:
            return args.bridge
        if u <= L3:
            return args.bridge * (L3 - u) / args.ramp
        return 0.0

    # Partir piezas en los cortes (y para el cambio de carril, al empezar).
    def split(seq, cut):
        acc = 0.0
        for k, p in enumerate(seq):
            if acc + 1e-6 < cut < acc + p[1] - 1e-6:
                f = (cut - acc) / p[1]
                a_, b_ = list(p), list(p)
                a_[1], b_[1] = p[1] * f, p[1] * (1 - f)
                a_[2], b_[2] = p[2] * f, p[2] * (1 - f)
                return seq[:k] + [a_, b_] + seq[k + 1:]
            acc += p[1]
        return seq

    for c in cuts:
        seq = split(seq, c)
    # Cambio de carril: 0,2 m después de la salida y en la recta más larga lejos del puente.
    seq = split(split(seq, 0.2), 0.55)
    acc = 0.0
    out = []
    for p in seq:
        h0, h1 = height(acc), height(acc + p[1])
        kind = p[0]
        if abs(acc - 0.2) < 1e-4 and kind == "S":
            kind = "L"
        out.append([kind, p[1], p[2], h1 - h0, acc])
        acc += p[1]
    far_from_bridge = [k for k, p in enumerate(out) if p[0] == "S" and p[1] > 0.8 and
                       min(abs(p[4] - over), total - abs(p[4] - over)) > args.ramp + 1.0 and p[4] > 1.0]
    if far_from_bridge:
        k = max(far_from_bridge, key=lambda k: out[k][1])
        p = out[k]
        mid = p[1] / 2 - 0.175
        out[k:k + 1] = [["S", mid, 0, 0, p[4]], ["L", 0.35, 0, 0, p[4] + mid], ["S", p[1] - mid - 0.35, 0, 0, p[4] + mid + 0.35]]

    # ---------- salida C# ----------
    total_len = sum(p[1] for p in out)
    print(f"            // {len(out)} piezas, {total_len:.2f} m por vuelta; puente de {args.bridge * 100:.0f} cm en s = {over:.2f} m")
    for p in out:
        kind, L, A, rise = p[0], p[1], p[2], p[3]
        rs = f", rise: {rise:.4f}f" if abs(rise) > 1e-5 else ""
        label = "null"
        if abs(rise) > 1e-5:
            label = '"Puente"' if abs(height(p[4] + L / 2) - args.bridge) < 1e-4 else '"Rampa del puente"'
        elif height(p[4] + L / 2) > 1e-4:
            label = '"Puente"'
        if kind == "L":
            print(f'            p.Add(TrackPiece.LaneChange({L:.4f}f, "Cambio de carril"));')
        elif kind == "S":
            if p is out[0] or p is out[-1]:
                label = '"Recta de meta"'
            print(f"            p.Add(TrackPiece.Straight({L:.4f}f, {label}{rs}));")
        else:
            r = L / math.radians(abs(A))
            if abs(rise) > 1e-5 or label != "null":
                print(f"            p.Add(TrackPiece.Arc({r:.4f}f, {A:.2f}f, {label}, rise: {rise:.4f}f));")
            else:
                print(f"            p.Add(TrackPiece.Arc({r:.4f}f, {A:.2f}f));")

    if args.debug:
        pts2, _ = walk([p[1] for p in out], [p[2] for p in out], step=0.01)
        lo = np.minimum(pts2[:, :2].min(0), Q.min(0)) - 0.3
        hi = np.maximum(pts2[:, :2].max(0), Q.max(0)) + 0.3
        sc = 1000 / max(hi - lo)
        Hh = int((hi - lo)[1] * sc)
        im = Image.new("RGB", (1000, Hh), (20, 24, 36))
        dr = ImageDraw.Draw(im)
        tf = lambda q: ((q[0] - lo[0]) * sc, Hh - (q[1] - lo[1]) * sc)
        dr.line([tf(q) for q in pts2[:, :2]], fill=(80, 80, 90), width=int(0.312 * sc))
        dr.line([tf(q) for q in np.vstack([Q, Q[:1]])], fill=(0, 200, 255), width=1)
        for q in pts2[::3]:
            hgt = height(q[2])
            col = (255, int(180 - 1500 * hgt), 30)
            x, y = tf(q)
            dr.point((x, y), fill=col)
        im.save(f"{args.debug}/trazado.png")
        json.dump(out, open(f"{args.debug}/piezas.json", "w"))


if __name__ == "__main__":
    main()
