"""
Escenario del bosque (Circuito del Lago), paso 1: del OBJ de Meshy a mallas listas para hornear.

  python3 build_forest.py escenariobosque.obj lago_layout.json salida/

1. Lee el OBJ (sopa de 7,5 M triángulos sin UV), suelda los vértices repetidos y lo pasa a metros del juego y a ejes de
   la pista: escala ×2, la pradera a la altura del tablero (y = 0) y la salida en el origen mirando a +Z.
2. Calcula el suelo sin árboles (mapa de alturas con apertura morfológica) para saber qué es vegetación o roca.
3. Esculpe el terreno a lo largo del trazado (copia de TrackPath en trackpath.py): plataforma plana bajo la pista,
   desmonte (paredes de roca) donde el terreno es más alto y terraplén donde es más bajo, salvo en el puente.
   Quita los árboles y matas que pisarían la pista y baja los que quedan en un desmonte.
4. Guarda la malla esculpida en alta (con máscaras en los colores de vértice para el horneado), la malla reducida
   para Quest (unos 300 000 triángulos), la de colisión y el mapa de alturas del suelo para el juego.
El paso 2 (bake_forest.py, con Blender) desenvuelve la malla reducida y hornea color, normales y oclusión.
"""
import json, os, sys, time
import numpy as np
import pandas as pd
import pyfqmr, trimesh
from scipy.ndimage import grey_opening, gaussian_filter, distance_transform_edt
from scipy.spatial import cKDTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import trackpath

# Plataforma y taludes alrededor de la pista (metros del juego).
FLAT_HALF = 0.118      # media anchura llana: pista (7,8 cm) + pianos + un margen
VEG_CLEAR = 0.135      # árboles, matas y rocas que empiezan más cerca de la pista se quitan
CUT_SLOPE = 1.6        # pared del desmonte (alto / ancho)
FILL_SLOPE = 0.7       # talud del terraplén
GROUND_BELOW = 0.002   # la plataforma queda 2 mm por debajo de la base de la pista
PAD_R = 0.13           # radio llano del helipuerto (TrackScenery.HelipadRadius = 0,11 m)
VEG_MIN = 0.012        # más alto que el suelo de alrededor = vegetación o roca
TARGET_TRIS = 300_000
GRID = 0.0025          # mapa de alturas de trabajo
GAME_GRID = 0.01       # mapa de alturas que lee el juego


def log(*a):
    print(time.strftime('%H:%M:%S'), *a, flush=True)


def load_obj(path):
    df = pd.read_csv(path, sep=' ', header=None, comment='#', names=['t', 'a', 'b', 'c'], dtype={'t': str},
                     engine='c', low_memory=False)
    v = df[df.t == 'v'][['a', 'b', 'c']].to_numpy(np.float64)
    f = df[df.t == 'f'][['a', 'b', 'c']].astype(str)
    f = f.apply(lambda s: s.str.split('/').str[0]).astype(float).astype(np.int64).to_numpy() - 1
    return v, f


def weld(v, f):
    q = np.round(v / 1e-6).astype(np.int64)
    u, inv = np.unique(q, axis=0, return_inverse=True)
    inv = inv.ravel()
    vw = np.zeros((len(u), 3)); np.add.at(vw, inv, v); vw /= np.bincount(inv)[:, None]
    fw = inv[f]
    ok = (fw[:, 0] != fw[:, 1]) & (fw[:, 1] != fw[:, 2]) & (fw[:, 0] != fw[:, 2])
    return vw, fw[ok]


def to_track(v, f, scene):
    """OBJ (diestro, Y arriba) -> ejes de Unity (zurdo) y de la pista."""
    S = scene['obj_scale']; y0 = scene['obj_meadow_y']
    X = -v[:, 0] * S; Y = (v[:, 1] - y0) * S; Z = v[:, 2] * S
    sx, sz = scene['start_xz']; X -= sx; Z -= sz
    th = np.radians(-scene['start_yaw'])
    x2 = X * np.cos(th) + Z * np.sin(th); z2 = -X * np.sin(th) + Z * np.cos(th)
    return np.stack([x2, Y, z2], 1), f[:, ::-1].copy()   # espejo: se invierte el orden de los triángulos


class Grid:
    def __init__(self, v, res):
        self.res = res
        self.x0 = v[:, 0].min() - res; self.z0 = v[:, 2].min() - res
        self.nx = int((v[:, 0].max() - self.x0) / res) + 3; self.nz = int((v[:, 2].max() - self.z0) / res) + 3

    def idx(self, x, z):
        ix = np.clip(((x - self.x0) / self.res).astype(int), 0, self.nx - 1)
        iz = np.clip(((z - self.z0) / self.res).astype(int), 0, self.nz - 1)
        return iz, ix

    def sample(self, A, x, z):
        """Bilineal."""
        fx = (x - self.x0) / self.res - 0.5; fz = (z - self.z0) / self.res - 0.5
        ix = np.clip(np.floor(fx).astype(int), 0, self.nx - 2); iz = np.clip(np.floor(fz).astype(int), 0, self.nz - 2)
        tx = np.clip(fx - ix, 0, 1); tz = np.clip(fz - iz, 0, 1)
        return (A[iz, ix] * (1 - tx) * (1 - tz) + A[iz, ix + 1] * tx * (1 - tz)
                + A[iz + 1, ix] * (1 - tx) * tz + A[iz + 1, ix + 1] * tx * tz)


def top_heightmap(v, f, grid, n_samples=36_000_000):
    m = trimesh.Trimesh(v, f, process=False)
    H = np.full(grid.nz * grid.nx, -9.0)
    up = m.face_normals[:, 1] > -0.2      # la cara de abajo del bloque no cuenta (si no, sale por los huecos del muestreo)
    for k in range(6):
        p, fi = trimesh.sample.sample_surface(m, n_samples // 6, seed=k)
        p = p[up[fi]]
        iz, ix = grid.idx(p[:, 0], p[:, 2])
        np.maximum.at(H, iz * grid.nx + ix, p[:, 1])
    H = H.reshape(grid.nz, grid.nx)
    miss = H < -8
    H[miss] = np.nan
    ind = distance_transform_edt(np.isnan(H), return_distances=False, return_indices=True)
    return H[tuple(ind)]




def veg_components(f, veg):
    import scipy.sparse as sp
    from scipy.sparse.csgraph import connected_components
    n = len(veg)
    e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]])
    e = e[veg[e[:, 0]] & veg[e[:, 1]]]
    A = sp.coo_matrix((np.ones(len(e), np.int8), (e[:, 0], e[:, 1])), shape=(n, n))
    _, lab = connected_components(A, directed=False)
    return np.where(veg, lab, -1)


def spread_kill(f, veg, kill, max_part=60000):
    """Si se quita algún vértice de un objeto, se quita el objeto entero (salvo los enormes, que son varios árboles
    y rocas pegados: en esos solo se amplía un poco la zona)."""
    lab = veg_components(f, veg)
    k = kill.copy()
    hit = np.unique(lab[kill & veg])
    sizes = np.bincount(lab[veg])
    small = hit[sizes[hit] <= max_part]
    k |= np.isin(lab, small) & veg
    log('objetos quitados enteros', len(small), 'de', len(hit))
    return k

# Clases de vegetación (canal A / 4).
CLS_GROUND, CLS_ROCK, CLS_FOLIAGE, CLS_TRUNK, CLS_TUFT = 0, 1, 2, 3, 4


def classify(v, f, veg, above):
    """Separa la vegetación en objetos (componentes conexas de vértices de vegetación) y decide por su forma:
    árbol (alto: copa y tronco), mata de hierba (muy rugosa para su tamaño) o roca (compacta)."""
    import scipy.sparse as sp
    from scipy.sparse.csgraph import connected_components
    n = len(v)
    e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]])
    e = e[veg[e[:, 0]] & veg[e[:, 1]]]
    A = sp.coo_matrix((np.ones(len(e), np.int8), (e[:, 0], e[:, 1])), shape=(n, n))
    k, lab = connected_components(A, directed=False)
    lab = np.where(veg, lab, -1)
    cls = np.zeros(n, np.float64)
    ids = lab[veg]
    order = np.argsort(ids); ids_s = ids[order]; idx = np.nonzero(veg)[0][order]
    starts = np.r_[0, np.nonzero(np.diff(ids_s))[0] + 1, len(ids_s)]
    # Área de cada vértice (un tercio de sus triángulos) para medir lo rugoso.
    tri_a = 0.5 * np.linalg.norm(np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]]), axis=1)
    va = np.zeros(n); np.add.at(va, f.ravel(), np.repeat(tri_a / 3, 3))
    stats = []
    for a, b in zip(starts[:-1], starts[1:]):
        ii = idx[a:b]
        if len(ii) < 8:
            cls[ii] = CLS_TUFT; continue
        p = v[ii]; hgt = above[ii].max()
        wx = np.ptp(p[:, 0]); wz = np.ptp(p[:, 2]); wd = max(wx, wz, 1e-3)
        area = va[ii].sum(); bumpy = area / (wd * wd + 2 * wd * hgt)
        if hgt > 0.12:
            # Árbol (a veces pegado a rocas): copa arriba; abajo, tronco si es empinado y estrecho, si no roca.
            c = CLS_FOLIAGE
            hv = above[ii]
            cl = np.full(len(ii), CLS_FOLIAGE, np.float64)
            low = hv < np.maximum(0.30 * hgt, 0.05)
            cl[low] = CLS_ROCK
            cxz = np.array([np.median(p[:, 0]), np.median(p[:, 2])])
            rr = np.hypot(p[:, 0] - cxz[0], p[:, 2] - cxz[1])
            cl[low & (rr < 0.05)] = CLS_TRUNK
            cls[ii] = cl
        elif hgt < 0.05 and wd < 0.08:
            c = CLS_TUFT; cls[ii] = c
        else:
            c = CLS_ROCK; cls[ii] = c
        stats.append((len(ii), hgt, wd, bumpy, c))
    st = np.array(stats) if stats else np.zeros((0, 5))
    for c, name in ((CLS_FOLIAGE, 'árboles'), (CLS_ROCK, 'rocas'), (CLS_TUFT, 'matas')):
        log(name, int((st[:, 4] == c).sum()) if len(st) else 0)
    np.save('/tmp/forest_classes.npy', st)
    return cls


def main(obj, layout_path, out):
    os.makedirs(out, exist_ok=True)
    layout = trackpath.load(layout_path)
    scene = layout['scene']
    log('leyendo', obj)
    v, f = load_obj(obj)
    log('vértices', len(v), 'triángulos', len(f))
    v, f = weld(v, f)
    v, f = to_track(v, f, scene)
    log('soldado:', len(v), 'vértices', len(f), 'triángulos; tamaño', (v.max(0) - v.min(0)).round(3))

    grid = Grid(v, GRID)
    H = top_heightmap(v, f, grid)
    # Suelo sin árboles (apertura morfológica):
    #  - G (45 cm, más ancho que las copas grandes): para saber qué es vegetación o roca y para esculpir;
    #  - Gs (20 cm, respeta las orillas finas del lago): suelo que lee el juego (pilares, agua, colisión).
    G = gaussian_filter(grey_opening(H, size=(int(0.45 / GRID) | 1,) * 2), 2.0)
    Gs = gaussian_filter(grey_opening(H, size=(int(0.20 / GRID) | 1,) * 2), 2.0)
    log('suelo calculado', G.shape)

    # Trazado.
    P = trackpath.Path(layout)
    smp = P.samples(0.004)
    bridge = np.array([layout['pieces'][int(i)].get('bridge', False) for i in smp[:, 5]])
    tree = cKDTree(smp[:, 1:3])

    def corridor(x, z):
        d, k = tree.query(np.stack([x, z], 1))
        return d, smp[k, 3], bridge[k]

    pad = layout.get('helipad')

    def new_ground(g, d, h, br, x=None, z=None):
        base = h - GROUND_BELOW
        e = np.maximum(d - FLAT_HALF, 0.0)
        hi = base + CUT_SLOPE * e
        lo = np.where(br, -9.0, base - FILL_SLOPE * e)
        out = np.clip(g, lo, hi)
        if pad is not None and x is not None:
            # Helipuerto: llano a la altura del suelo en su centro, con talud suave alrededor.
            dp = np.hypot(x - pad[0], z - pad[1])
            e2 = np.maximum(dp - PAD_R, 0.0)
            out = np.clip(out, pad_y - 1.0 * e2, pad_y + 1.0 * e2)
        return out

    # Suelo nuevo en el mapa de trabajo (para bajar árboles y para el juego).
    gz, gx = np.meshgrid(grid.z0 + (np.arange(grid.nz) + 0.5) * GRID, grid.x0 + (np.arange(grid.nx) + 0.5) * GRID, indexing='ij')
    d_g, h_g, b_g = corridor(gx.ravel(), gz.ravel())
    pad_y = float(grid.sample(G, np.array([pad[0]]), np.array([pad[1]]))[0]) if pad is not None else 0.0
    G2 = new_ground(G.ravel(), d_g, h_g, b_g, gx.ravel(), gz.ravel()).reshape(G.shape)
    Gs2 = new_ground(Gs.ravel(), d_g, h_g, b_g, gx.ravel(), gz.ravel()).reshape(G.shape)

    # Vértices.
    x, y, z = v[:, 0], v[:, 1], v[:, 2]
    g = grid.sample(G, x, z); g2 = grid.sample(G2, x, z)
    d, h, br = corridor(x, z)
    above = y - g
    veg = above > VEG_MIN
    base = h - GROUND_BELOW
    # Vegetación que pisa la pista (o la tapa a poca altura): fuera.
    kill = veg & ((d < VEG_CLEAR) | ((d < VEG_CLEAR + 0.05) & (y < base + 0.20)))
    # Árboles y matas sobre un desmonte: bajarlos vértice a vértice los estira; se quitan (la pared queda de roca).
    kill |= veg & (g2 - g < -0.008)
    # Helipuerto del comisario: círculo llano y sin vegetación.
    pad = layout.get('helipad')
    if pad is not None:
        dp = np.hypot(x - pad[0], z - pad[1])
        kill |= veg & (dp < PAD_R + 0.03)
    # Suelo: se recorta al talud. Vegetación que queda: baja lo mismo que su suelo (desmontes).
    ny = new_ground(y, d, h, br, x, z)
    # Copas de árboles muy grandes cuentan como "suelo" con la apertura de 45 cm: si el talud las recorta saldrían
    # paredes de rayas. Se miran con el suelo de 20 cm y se quitan como la vegetación.
    gs = grid.sample(Gs, x, z)
    veg_s = veg | ((y - gs) > 0.03)
    kill |= veg_s & ~veg & (ny < y - 0.005)
    # Un árbol o una roca se quita entero o no se toca: aplastar solo una parte deja "cortinas" estiradas.
    kill = spread_kill(f, veg_s, kill)
    veg = veg_s
    y_new = np.where(veg, y + (g2 - g), ny)
    # Lo quitado se aplasta contra el suelo nuevo (el modelo no tiene suelo debajo de los árboles: borrarlo dejaría
    # agujeros); al reducir la malla esas capas se funden con el suelo.
    y_new = np.where(kill, g2 - 0.001, y_new)
    cut = np.clip(y - y_new, 0, None) * (~veg)  # cuánto se ha rebajado (paredes del desmonte)
    v2 = np.stack([x, y_new, z], 1)
    f2 = f
    np.save('/tmp/forest_dy.npy', np.c_[x, z, y_new - y, kill, veg, d])
    log('aplastados', int(kill.sum()), 'vértices de vegetación; rebaje máximo %.3f m' % cut.max())

    # Clases para pintar: cada mancha conexa de vegetación es un objeto (árbol, roca, mata).
    cls = classify(v, f, veg & ~kill, above)
    # Máscaras (colores de vértice): R = altura sobre el suelo, G = rebaje, B = profundidad bajo el agua, A = clase.
    water = layout.get('waterLevel', -0.07)
    above2 = np.where(veg & ~kill, above, 0.0)
    col = np.stack([np.clip(above2 / 0.40, 0, 1), np.clip(cut / 0.15, 0, 1), np.clip((water - y_new) / 0.10, 0, 1),
                    cls / 4.0], 1)
    used = np.unique(f2)
    remap = -np.ones(len(v2), np.int64); remap[used] = np.arange(len(used))
    v2 = v2[used]; col = col[used]; f2 = remap[f2]
    hi = trimesh.Trimesh(v2, f2, vertex_colors=(col * 255).astype(np.uint8), process=False)
    hi.export(os.path.join(out, 'bosque_alta.ply'))
    log('alta guardada', len(v2), len(f2))

    def decimate(target, aggr=7, src=None):
        s = pyfqmr.Simplify(); s.setMesh(*(src or (v2, f2)))
        s.simplify_mesh(target_count=target, aggressiveness=aggr, preserve_border=False, verbose=0, max_iterations=400)
        vv, ff, _ = s.getMesh()
        return vv, ff

    lv, lf = decimate(TARGET_TRIS)
    trimesh.Trimesh(lv, lf, process=False).export(os.path.join(out, 'bosque_baja.obj'))
    log('reducida', len(lv), len(lf))

    # Suelo para el juego (pilares, helipuerto...): rejilla de 1 cm con el suelo esculpido sin vegetación.
    step = int(round(GAME_GRID / GRID))
    Gg = Gs2[::step, ::step]
    # Lámina de agua: rectángulo de la mancha más grande por debajo del nivel del agua (el lago).
    from scipy.ndimage import label
    wl, nw = label(Gg < water - 0.002)
    border = np.unique(np.r_[wl[0], wl[-1], wl[:, 0], wl[:, -1]])
    cnt = np.bincount(wl.ravel()); cnt[0] = 0; cnt[border] = 0   # lo de fuera del bloque no es el lago
    big = int(np.argmax(cnt))
    iz, ix = np.nonzero(wl == big)
    gx0 = grid.x0 + GRID * 0.5; gz0 = grid.z0 + GRID * 0.5
    water_rect = [gx0 + (ix.min() - 2) * GAME_GRID, gz0 + (iz.min() - 2) * GAME_GRID,
                  gx0 + (ix.max() + 2) * GAME_GRID, gz0 + (iz.max() + 2) * GAME_GRID]
    log('lago', np.round(water_rect, 3))
    # Colisión: el suelo (sin árboles) como rejilla de 2 cm. Los coches que salen volando caen en la pradera o el agua.
    st = 2
    Hc = Gg[::st, ::st]; nzc, nxc = Hc.shape
    xs = gx0 + np.arange(nxc) * GAME_GRID * st; zs = gz0 + np.arange(nzc) * GAME_GRID * st
    XX, ZZ = np.meshgrid(xs, zs)
    cv = np.stack([XX.ravel(), Hc.ravel(), ZZ.ravel()], 1)
    ii = np.arange(nzc * nxc).reshape(nzc, nxc)
    a = ii[:-1, :-1].ravel(); b = ii[:-1, 1:].ravel(); c = ii[1:, :-1].ravel(); d4 = ii[1:, 1:].ravel()
    cf = np.r_[np.stack([a, c, b], 1), np.stack([b, c, d4], 1)]   # sentido de Unity: normales hacia arriba
    np.savez(os.path.join(out, 'bosque_colision.npz'), v=cv, f=cf)
    log('colisión', len(cv), len(cf))
    np.savez(os.path.join(out, 'bosque_suelo.npz'), h=Gg.astype(np.float32), x0=gx0, z0=gz0,
             res=GAME_GRID, water=water, water_rect=np.array(water_rect))
    np.savez(os.path.join(out, 'debug_maps.npz'), H=H, G=G, G2=G2, x0=grid.x0, z0=grid.z0, res=GRID)
    log('hecho')


if __name__ == '__main__':
    main(*sys.argv[1:4])
