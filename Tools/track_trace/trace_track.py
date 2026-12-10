#!/usr/bin/env python3
"""
Calca un circuito real a partir de una imagen de su trazado y lo convierte en piezas de RailRush.

Entrada: imagen PNG con fondo transparente o blanco y el trazado como línea negra gruesa
(como los planos de Wikipedia). Los textos, números y líneas finas (pit lane) se descartan
porque son más finos que la línea principal.

Salida: líneas C# para TrackLibrary.cs (TrackPiece.Straight / LaneChange / Arc).

Uso:
    python3 trace_track.py plano.png --scale 0.0042 --rmin 0.16 > piezas.cs

Pasos:
 1. Máscara de la línea gruesa (erosión) y componente conexa más grande.
 2. Esqueleto (Zhang-Suen) y recorrido ordenado del bucle (la línea de meta a cuadros corta
    la línea, así que se recorre desde un punto en los dos sentidos y se unen).
 3. Suavizado, remuestreo y rumbo en cada punto.
 4. Douglas-Peucker sobre el rumbo: tramos de rumbo constante = rectas, de rumbo lineal = curvas.
 5. Radio mínimo (las horquillas reales son demasiado cerradas para un slot), suma de ángulos = 360°,
    recta de meta limpia y dos rectas ajustadas para que el circuito cierre exacto.
Requiere numpy y Pillow.
"""
import argparse
import math
from collections import deque

import numpy as np
from PIL import Image


def load_mask(path):
    a = np.array(Image.open(path).convert("RGBA")).astype(int)
    opaque = a[..., 3] > 128
    dark = a[..., :3].max(-1) < 60
    if opaque.mean() > 0.9:  # imagen sin transparencia: fondo claro
        return dark
    return opaque & dark


def erode(m, r):
    out = m.copy()
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            if dx * dx + dy * dy <= r * r:
                out &= np.roll(np.roll(m, dy, 0), dx, 1)
    return out


def largest_component(m):
    H, W = m.shape
    lab = np.zeros(m.shape, int)
    cur, best, best_n = 0, 0, 0
    for y in range(H):
        for x in range(W):
            if m[y, x] and not lab[y, x]:
                cur += 1
                q = deque([(y, x)])
                lab[y, x] = cur
                n = 0
                while q:
                    cy, cx = q.popleft()
                    n += 1
                    for dy in (-1, 0, 1):
                        for dx in (-1, 0, 1):
                            ny, nx = cy + dy, cx + dx
                            if 0 <= ny < H and 0 <= nx < W and m[ny, nx] and not lab[ny, nx]:
                                lab[ny, nx] = cur
                                q.append((ny, nx))
                if n > best_n:
                    best, best_n = cur, n
    return lab == best


def thin(img):
    img = img.astype(np.uint8)
    changed = True
    while changed:
        changed = False
        for step in (0, 1):
            P = np.pad(img, 1)
            p2, p3, p4 = P[:-2, 1:-1], P[:-2, 2:], P[1:-1, 2:]
            p5, p6, p7 = P[2:, 2:], P[2:, 1:-1], P[2:, :-2]
            p8, p9 = P[1:-1, :-2], P[:-2, :-2]
            nb = [p2, p3, p4, p5, p6, p7, p8, p9]
            B = sum(n.astype(int) for n in nb)
            seq = nb + [p2]
            A = sum(((seq[i] == 0) & (seq[i + 1] == 1)).astype(int) for i in range(8))
            c = (p2 * p4 * p6 == 0) & (p4 * p6 * p8 == 0) if step == 0 else (p2 * p4 * p8 == 0) & (p2 * p6 * p8 == 0)
            rm = (img == 1) & (B >= 2) & (B <= 6) & (A == 1) & c
            if rm.any():
                img[rm] = 0
                changed = True
    return img


def ordered_loop(skel):
    ys, xs = np.nonzero(skel)
    pts = set(zip(ys.tolist(), xs.tolist()))

    def walk(start, visited):
        order, cur = [start], start
        while True:
            nbrs = [(cur[0] + dy, cur[1] + dx) for dy in (-1, 0, 1) for dx in (-1, 0, 1)
                    if (dy or dx) and (cur[0] + dy, cur[1] + dx) in pts and (cur[0] + dy, cur[1] + dx) not in visited]
            if not nbrs:
                return order
            nbrs.sort(key=lambda p: abs(p[0] - cur[0]) + abs(p[1] - cur[1]))
            cur = nbrs[0]
            visited.add(cur)
            order.append(cur)

    start = min(pts)
    vis = {start}
    a = walk(start, vis)
    b = walk(start, vis)
    return np.array(list(reversed(b)) + a[1:], float)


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


def endpoint(seq):
    """Recorre las piezas con la misma geometría que TrackPath.cs (yaw + = derecha, ángulo + = izquierda)."""
    x = z = 0.0
    yaw = 0.0
    for p in seq:
        if p[0] in "SL":
            x += p[1] * math.sin(yaw)
            z += p[1] * math.cos(yaw)
        else:
            r, side, th = p[1], (1 if p[2] > 0 else -1), math.radians(abs(p[2]))
            rx, rz = math.cos(yaw), -math.sin(yaw)
            cx, cz = x - side * r * rx, z - side * r * rz
            yaw -= side * th
            x, z = cx + side * r * math.cos(yaw), cz + side * r * (-math.sin(yaw))
    return np.array([x, z]), math.degrees(yaw)


def close_loop(seq, skip_first=0):
    idx = [i for i, p in enumerate(seq) if p[0] == "S" and i >= skip_first]
    idx.sort(key=lambda i: -seq[i][1])
    best = None
    for i in idx[:5]:
        for j in idx[:5]:
            if i >= j:
                continue
            e0, _ = endpoint(seq)
            s2 = [list(p) for p in seq]; s2[i][1] += 1
            ei = endpoint(s2)[0] - e0
            s2 = [list(p) for p in seq]; s2[j][1] += 1
            ej = endpoint(s2)[0] - e0
            A = np.column_stack([ei, ej])
            if abs(np.linalg.det(A)) < 0.2:
                continue
            dl = np.linalg.solve(A, -e0)
            c = abs(dl).sum()
            if seq[i][1] + dl[0] > 0.1 and seq[j][1] + dl[1] > 0.1 and (best is None or c < best[0]):
                best = (c, i, j, dl)
    _, i, j, dl = best
    seq[i][1] += dl[0]
    seq[j][1] += dl[1]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("image")
    ap.add_argument("--scale", type=float, default=0.0042, help="metros por píxel")
    ap.add_argument("--rmin", type=float, default=0.16, help="radio mínimo de curva (m)")
    ap.add_argument("--tol", type=float, default=4.0, help="tolerancia de rumbo (grados)")
    ap.add_argument("--start", type=float, default=0.4, help="posición de la salida en la recta de meta (0-1)")
    args = ap.parse_args()

    mask = largest_component(erode(load_mask(args.image), 2))
    loop = ordered_loop(thin(mask))
    P = np.stack([loop[:, 1], -loop[:, 0]], 1)  # x, z (arriba en la imagen = +Z)
    P = resample(P, 2.0)
    P = smooth(smooth(P, 9), 9)
    step = 4.0
    P = resample(P, step)
    n = len(P)
    d = np.roll(P, -1, 0) - np.roll(P, 1, 0)
    th = np.unwrap(np.arctan2(d[:, 0], d[:, 1]))
    th = np.r_[th, th[0] + 2 * math.pi * round((th[-1] - th[0]) / (2 * math.pi))]
    s = np.arange(n + 1) * step
    tol = math.radians(args.tol)

    def dp(i0, i1):
        if i1 - i0 < 2:
            return [i0, i1]
        idx = np.arange(i0, i1 + 1)
        lin = th[i0] + (th[i1] - th[i0]) * (s[idx] - s[i0]) / (s[i1] - s[i0])
        err = np.abs(th[idx] - lin)
        k = int(np.argmax(err))
        if err[k] > tol:
            m = i0 + k
            return dp(i0, m)[:-1] + dp(m, i1)
        return [i0, i1]

    bk = dp(0, n)
    pieces = []
    for a, b in zip(bk, bk[1:]):
        L = (s[b] - s[a]) * args.scale
        dth = th[b] - th[a]  # + = derecha
        if abs(math.degrees(dth)) < 3.0:
            if pieces and pieces[-1][0] == "S":
                pieces[-1][1] += L
            else:
                pieces.append(["S", L, 0.0])
        else:
            pieces.append(["C", max(L / abs(dth), args.rmin), -math.degrees(dth)])  # + = izquierda

    # Recta de meta limpia: desde la última gran curva hasta la primera recta.
    def plen(p):
        return p[1] if p[0] == "S" else p[1] * abs(math.radians(p[2]))
    last_big = max((i for i, p in enumerate(pieces) if p[0] == "C" and i > len(pieces) // 2), key=lambda i: abs(pieces[i][2]))
    first_s = next(i for i, p in enumerate(pieces) if p[0] == "S")
    wrap = pieces[last_big + 1:] + pieces[:first_s + 1]
    main_len = sum(plen(p) for p in wrap)
    core = pieces[first_s + 1:last_big + 1]
    core[-1][2] += sum(p[2] for p in wrap if p[0] == "C")
    total = sum(p[2] for p in core if p[0] == "C")
    sign = -1 if total < 0 else 1
    for p in core:
        if p[0] == "C":
            p[2] *= 360.0 * sign / total

    a = main_len * args.start
    seq = [["S", 0.20], ["L", 0.35], ["S", main_len - a - 0.55]] + core + [["S", a]]
    # Rampa suave en la recta más larga (sin contar la de meta).
    li = max((i for i, p in enumerate(seq) if p[0] == "S" and 3 <= i < len(seq) - 1), key=lambda i: seq[i][1])
    half = seq[li][1] / 2
    seq[li:li + 1] = [["S", half, "+"], ["S", half, "-"]]
    for p in seq:
        p[1] = round(p[1], 4)
        if p[0] == "C":
            p[2] = round(p[2], 2)
    ci = [i for i, p in enumerate(seq) if p[0] == "C"]
    big = max(ci, key=lambda i: abs(seq[i][2]))
    seq[big][2] = round(seq[big][2] - (sum(seq[i][2] for i in ci) - 360.0 * sign), 2)
    close_loop(seq, skip_first=3)
    for p in seq:
        p[1] = round(p[1], 4)

    e, _ = endpoint(seq)
    total_len = sum(plen(p) if p[0] != "L" else p[1] for p in seq)
    print(f"            // {len(seq)} piezas, {total_len:.2f} m por vuelta, error de cierre {np.linalg.norm(e) * 1000:.2f} mm")
    for p in seq:
        if p[0] == "S":
            rise = ""
            if len(p) > 2 and p[2] in ("+", "-"):
                rise = ", rise: 0.035f" if p[2] == "+" else ", rise: -0.035f"
            label = '"Recta de meta"' if p is seq[0] or p is seq[2] or p is seq[-1] else "null"
            print(f"            p.Add(TrackPiece.Straight({p[1]:.4f}f, {label}{rise}));")
        elif p[0] == "L":
            print(f'            p.Add(TrackPiece.LaneChange({p[1]:.4f}f, "Cambio de carril"));')
        else:
            print(f"            p.Add(TrackPiece.Arc({p[1]:.4f}f, {p[2]:.2f}f));")


if __name__ == "__main__":
    main()
