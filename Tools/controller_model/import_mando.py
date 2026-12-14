#!/usr/bin/env python3
"""
Mando de slot del jugador (empuñadura de pistola con gatillo de palanca) desde el mando.glb que pasó Sergio:
una sola malla esculpida de 1,3 M triángulos, sin materiales, con un cable en espiral pegado al culo.

Saca, al formato JSON de CarModelLibrary, en Resources/RailRush/Controllers:
- mando_body.json: carcasa, con submallas por material (body, panel, accent, rubber, chrome, cap).
- mando_trigger.json: el gatillo, en el marco de su eje (el pasador de la cabeza), para girarlo al acelerar.
- mando_rig.json: eje del gatillo, salida del cable y punto para colgarlo del gancho.

Pasos:
- Quita el cable en espiral del modelo (el juego dibuja su propio cable hasta la caja de conexiones).
- Separa el gatillo, le alarga la parte de arriba hacia dentro de la cabeza (al girar no se ve el corte) y
  tapa los huecos que quedan en la carcasa.
- Reduce polígonos con pyfqmr por pieza (--body-tris, --trigger-tris), conservando los bordes.
- Reparte los materiales siguiendo las ranuras del modelo (tapa de la cabeza, tira del canto, goma de la
  empuñadura, pasador y tapa del culo).
- Endereza la empuñadura y la pasa a los ejes de la pose de agarre de OpenXR que usa SlotHandset: la
  empuñadura a lo largo de +Z, el gatillo por delante (-Y) y el ancho en X. Es una permutación cíclica de ejes
  (sin reflexión), así que se mantiene el orden de los triángulos.

Uso: python3 -I import_mando.py mando.glb [--height 0.155]
"""
import argparse
import json
import os

import numpy as np
import pyfqmr
import trimesh

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "RailRush", "Resources", "RailRush", "Controllers")

# Coordenadas del modelo original (glTF: +Y arriba, gatillo hacia -X, ancho en Z), medidas en vistas de frente.
PIN = np.array([0.0, 0.47, 0.0])          # pasador del gatillo (eje de giro, a lo largo de Z)
PIN_R = 0.036
TRIGGER_TOP = 0.365                       # por encima, el gatillo se funde con la cabeza
NECK_CUT = np.array([0.48, -0.565, 0.0])
NECK_R = 0.035
NECK = np.array([0.47, -0.545, 0.0])      # donde nacía el cable en espiral
NECK_DIR = np.array([0.38, -0.925, 0.0])  # hacia fuera del culo


def below_line(x, y, x0, y0, x1, y1):
    return y < y0 + (x - x0) * (y1 - y0) / (x1 - x0)


# Contorno de abajo del culo de la empuñadura (vista de frente), redondeado.
BOTTOM_X = [0.24, 0.27, 0.30, 0.35, 0.45, 0.55, 0.60, 0.64]
BOTTOM_Y = [-0.575, -0.596, -0.600, -0.593, -0.565, -0.508, -0.462, -0.40]


def label_faces(mesh):
    """0 carcasa, 1 cable en espiral (fuera), 2 gatillo."""
    c = mesh.triangles_center
    x, y, z = c.T
    lab = np.zeros(len(c), int)
    floor = np.interp(x, BOTTOM_X, BOTTOM_Y, left=10.0, right=10.0) - 0.006
    coil = ((y < -0.35) & (y < floor)) | ((x < 0.21) & (y < -0.1)) | ((x > 0.64) & (y < -0.35))
    lab[coil] = 1
    grip_front = 0.11 - (y - 0.22) * 0.4
    trig = (lab == 0) & (y > 0.15) & (y < TRIGGER_TOP) & (x > -0.14) & (x < grip_front) & (np.abs(z) < 0.068)
    lab[trig] = 2
    return lab


def material_of(c):
    """Material por cara de la carcasa, siguiendo las ranuras del modelo."""
    x, y, z = c.T
    mat = np.full(len(c), "body", dtype=object)
    groove = 0.647 - 0.22 * x * x - 0.02 * x
    mat[y > groove] = "panel"
    strip = (y > 0.56) & (x > 0.2 + (0.93 - y) * 0.56)
    mat[strip] = "accent"
    top = 0.10 + (x - 0.20) * 0.233
    bottom = -0.52 + (x - 0.30) * 0.433
    front = 0.215 + (0.08 - y) * 0.15
    mat[(y < top) & (y > bottom) & (x > front)] = "rubber"
    mat[(y < bottom) & (y < 0.0)] = "cap"
    pin = (np.hypot(x - PIN[0], y - PIN[1]) < PIN_R) & (np.abs(z) > 0.05)
    mat[pin] = "chrome"
    return mat


MATERIALS = ["body", "panel", "accent", "rubber", "chrome", "cap"]


def snap_to_creases(mesh, mats, band_rings=10, crease_deg=18.0, penalty=60.0):
    """
    Corrige el reparto de materiales cerca de cada frontera para que siga la ranura del modelo: en una franja de
    band_rings caras a cada lado, cada cara toma el material de la zona segura más cercana, donde cruzar una arista
    cóncava (ranura) cuesta mucho. Así la frontera cae en el fondo de la ranura y no en dientes de sierra.
    """
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import dijkstra

    n = len(mesh.faces)
    adj = mesh.face_adjacency
    names = {m: i for i, m in enumerate(MATERIALS)}
    lab = np.array([names[m] for m in mats])
    differ = lab[adj[:, 0]] != lab[adj[:, 1]]
    band = np.zeros(n, bool)
    band[adj[differ].ravel()] = True
    g = coo_matrix((np.ones(len(adj)), (adj[:, 0], adj[:, 1])), shape=(n, n))
    g = (g + g.T).tocsr()
    for _ in range(band_rings):
        band = band | (g @ band.astype(float) > 0)
    crease = (~mesh.face_adjacency_convex) & (mesh.face_adjacency_angles > np.radians(crease_deg))
    inside = band[adj[:, 0]] | band[adj[:, 1]]
    w = np.where(crease, penalty, 1.0)[inside]
    a = adj[inside]
    G = coo_matrix((w, (a[:, 0], a[:, 1])), shape=(n, n)).tocsr()
    # Fuentes: caras fuera de la franja que tocan la franja.
    touch = (~band) & (g @ band.astype(float) > 0)
    src = np.nonzero(touch)[0]
    _, _, sources = dijkstra(G, directed=False, indices=src, min_only=True, return_predecessors=True)
    out = lab.copy()
    sel = band & (sources >= 0)
    out[sel] = lab[sources[sel]]
    return np.array(MATERIALS, dtype=object)[out]


def simplify(v, f, target):
    if len(f) <= target:
        return v, f
    s = pyfqmr.Simplify()
    s.setMesh(v, f)
    s.simplify_mesh(target_count=target, aggressiveness=5, preserve_border=True, verbose=False)
    v2, f2, _ = s.getMesh()
    return v2, f2


def boundary_loops(f):
    """Bucles de aristas de borde (aristas de una sola cara), en el sentido de las caras."""
    edges = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]])
    key = np.sort(edges, axis=1)
    _, inv, cnt = np.unique(key, axis=0, return_inverse=True, return_counts=True)
    border = edges[cnt[inv.ravel()] == 1]
    nxt = {}
    for a, b in border:
        nxt.setdefault(int(a), []).append(int(b))
    loops, seen = [], set()
    for a0 in list(nxt):
        if a0 in seen:
            continue
        loop, a = [], a0
        while a not in seen and a in nxt:
            seen.add(a)
            loop.append(a)
            a = nxt[a][0]
        if len(loop) >= 3:
            loops.append(loop)
    return loops


def cap_loop(v, loop):
    """Tapa un bucle de borde con un abanico desde su centro. Devuelve (vértices nuevos, caras)."""
    centre = v[loop].mean(axis=0)
    ci = len(v)
    faces = [[loop[(i + 1) % len(loop)], loop[i], ci] for i in range(len(loop))]
    return np.vstack([v, centre]), np.array(faces)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("glb")
    ap.add_argument("--height", type=float, default=0.155, help="alto del mando sin cable (m)")
    ap.add_argument("--body-tris", type=int, default=28000)
    ap.add_argument("--trigger-tris", type=int, default=2500)
    args = ap.parse_args()

    src = trimesh.load(args.glb).to_geometry()
    src.merge_vertices()
    lab = label_faces(src)
    print("caras: carcasa %d, cable %d, gatillo %d" % tuple(np.bincount(lab, minlength=3)))

    def part(sel):
        m = trimesh.Trimesh(src.vertices, src.faces[sel], process=False)
        m.remove_unreferenced_vertices()
        # Solo la pieza más grande (quita restos sueltos del corte).
        parts = m.split(only_watertight=False)
        return max(parts, key=lambda p: len(p.faces))

    body = part(lab == 0)
    trig = part(lab == 2)
    # Materiales en alta resolución, ajustados a las ranuras; luego se reduce cada material por separado
    # conservando sus bordes, así las líneas de color siguen las ranuras del modelo.
    hmats = snap_to_creases(body, material_of(body.triangles_center))
    vs, fs, ms = [], [], []
    off = 0
    for mn in MATERIALS:
        sel = hmats == mn
        if not sel.any():
            continue
        m = trimesh.Trimesh(body.vertices, body.faces[sel], process=False)
        m.remove_unreferenced_vertices()
        share = int(args.body_tris * sel.sum() / len(sel))
        v, f = simplify(m.vertices, m.faces, max(share, 200))
        vs.append(v)
        fs.append(f + off)
        ms += [mn] * len(f)
        off += len(v)
    merged = trimesh.Trimesh(np.vstack(vs), np.vstack(fs), process=False)
    merged.merge_vertices(digits_vertex=7)
    bv, bf = np.asarray(merged.vertices), np.asarray(merged.faces)
    face_mats = np.array(ms, dtype=object)
    tv, tf = simplify(trig.vertices, trig.faces, args.trigger_tris)

    # Tapas de la carcasa (donde estaban el gatillo y el cable); se pintan del color de la carcasa.
    cap_faces = []
    for loop in boundary_loops(bf):
        bv, cf = cap_loop(bv, loop)
        cap_faces.append(cf)
    n_open = len(cap_faces)
    if cap_faces:
        bf = np.vstack([bf] + cap_faces)

    # Gatillo: alarga el borde de arriba hacia dentro de la cabeza y lo tapa.
    for loop in boundary_loops(tf):
        top = np.array(loop)
        base = len(tv)
        up = tv[top] + np.array([0.0, 0.06, 0.0])
        tv = np.vstack([tv, up])
        k = len(top)
        side = []
        for i in range(k):
            a, b = top[i], top[(i + 1) % k]
            a2, b2 = base + i, base + (i + 1) % k
            side += [[b, a, a2], [b, a2, b2]]
        tf = np.vstack([tf, np.array(side)])
        tv, cf = cap_loop(tv, list(range(base, base + k)))
        tf = np.vstack([tf, cf])
    print("huecos tapados en la carcasa: %d; gatillo %d tris, carcasa %d tris" % (n_open, len(tf), len(bf)))

    mats = np.concatenate([face_mats, np.array(["body"] * (len(bf) - len(face_mats)), dtype=object)])
    body_m = trimesh.Trimesh(bv, bf, process=False)

    # Enderezar: eje de la goma de la empuñadura a +Y del modelo.
    rub = body_m.triangles_center[mats == "rubber"]
    lo, hi = rub[rub[:, 1] < np.percentile(rub[:, 1], 15)].mean(0), rub[rub[:, 1] > np.percentile(rub[:, 1], 85)].mean(0)
    axis = (hi - lo)[:2]
    tilt = np.arctan2(axis[0], axis[1])  # giro en Z que pone el eje vertical
    ct, st = np.cos(tilt), np.sin(tilt)
    Rz = np.array([[ct, -st, 0], [st, ct, 0], [0, 0, 1]])
    grip_centre = rub.mean(0)
    # Centro del puño: algo por encima del centro de la goma (el índice queda en el gatillo).
    hand = grip_centre + (hi - lo) / np.linalg.norm(hi - lo) * 0.08
    all_v = np.vstack([bv, tv])
    height = np.ptp((all_v - hand) @ Rz.T, axis=0)[1]
    scale = args.height / height
    # Modelo -> Unity: x->Y, y->Z, z->X (permutación cíclica, sin reflexión).
    P = np.array([[0, 0, 1], [1, 0, 0], [0, 1, 0]])
    T = P @ Rz

    def to_unity(p):
        return ((np.asarray(p) - hand) @ T.T) * scale

    def dir_unity(d):
        d = np.asarray(d) @ T.T
        return d / np.linalg.norm(d)

    pivot = to_unity(PIN)

    def write(name, v, f, mat_names, mats_per_face=None, origin=np.zeros(3)):
        m = trimesh.Trimesh(v, f, process=False)
        normals = m.vertex_normals @ T.T
        uv = to_unity(v) - origin
        subs = []
        for mn in mat_names:
            sel = np.ones(len(f), bool) if mats_per_face is None else (mats_per_face == mn)
            if sel.any():
                subs.append({"material": mn, "triangles": f[sel].ravel().tolist()})
        data = {
            "name": name,
            "vertices": np.round(uv, 5).ravel().tolist(),
            "normals": np.round(normals, 4).ravel().tolist(),
            "submeshes": subs,
        }
        with open(os.path.join(OUT, name + ".json"), "w") as fh:
            json.dump(data, fh, separators=(",", ":"))
        print(name, len(v), "vértices", len(f), "triángulos")

    write("mando_body", bv, bf, MATERIALS, mats)
    write("mando_trigger", tv, tf, ["trigger"], None, origin=pivot)

    uv_all = to_unity(all_v)
    rig = {
        "triggerPivot": np.round(pivot, 5).tolist(),
        "triggerAxis": np.round(dir_unity([0, 0, 1]), 5).tolist(),
        "cableExit": np.round(to_unity(NECK), 5).tolist(),
        "cableDir": np.round(dir_unity(NECK_DIR), 5).tolist(),
        "top": np.round([0.0, 0.0, float(uv_all[:, 2].max())], 5).tolist(),
        "boundsMin": np.round(uv_all.min(0), 4).tolist(),
        "boundsMax": np.round(uv_all.max(0), 4).tolist(),
        "scale": round(float(scale), 6),
    }
    with open(os.path.join(OUT, "mando_rig.json"), "w") as fh:
        json.dump(rig, fh, indent=1)
    print(json.dumps(rig))


if __name__ == "__main__":
    main()
