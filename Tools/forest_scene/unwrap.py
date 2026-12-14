"""UV de la malla reducida con xatlas, por trozos de 3 × 3 en paralelo (entera tarda demasiado) y cada trozo en su
casilla del atlas. Devuelve, por triángulo, los índices de los vértices originales (F sobre O) y la UV de cada esquina."""
import numpy as np
from multiprocessing import Pool

TILES = 3


def _unwrap(args):
    import xatlas
    v, f, res = args
    atlas = xatlas.Atlas()
    atlas.add_mesh(v.astype(np.float32), f.astype(np.uint32))
    co = xatlas.ChartOptions(); co.max_iterations = 1
    po = xatlas.PackOptions(); po.resolution = res; po.padding = 3; po.bilinear = True
    atlas.generate(co, po)
    vmap, idx, uv = atlas[0]
    return vmap, idx, uv


def unwrap(v, f, size=4096, workers=4):
    cen = v[f].mean(1)
    x0, x1 = v[:, 0].min(), v[:, 0].max(); z0, z1 = v[:, 2].min(), v[:, 2].max()
    tx = np.clip(((cen[:, 0] - x0) / (x1 - x0) * TILES).astype(int), 0, TILES - 1)
    tz = np.clip(((cen[:, 2] - z0) / (z1 - z0) * TILES).astype(int), 0, TILES - 1)
    tile = tz * TILES + tx
    jobs, maps = [], []
    cell = size // TILES
    for t in range(TILES * TILES):
        ft = f[tile == t]
        used, inv = np.unique(ft, return_inverse=True)
        jobs.append((v[used], inv.reshape(-1, 3), cell - 8)); maps.append(used)
    with Pool(workers) as p:
        res = p.map(_unwrap, jobs)
    V, F, UV, T = [], [], [], []
    base = 0
    for t, ((vmap, idx, uv), used) in enumerate(zip(res, maps)):
        cx, cz = t % TILES, t // TILES
        # Casilla del atlas con 4 px de margen a cada lado.
        u = (cx * cell + 4 + uv[:, 0] * (cell - 8)) / size
        w = (cz * cell + 4 + uv[:, 1] * (cell - 8)) / size
        V.append(used[vmap]); UV.append(np.stack([u, w], 1)); F.append(idx + base); T.append(np.full(len(idx), t))
        base += len(vmap)
    O = np.concatenate(V); F = np.concatenate(F); UV = np.concatenate(UV)
    return O[F], UV[F], np.concatenate(T)


if __name__ == '__main__':
    import sys, time, trimesh
    m = trimesh.load(sys.argv[1], process=False)
    t = time.time()
    F, UV, T = unwrap(np.asarray(m.vertices), np.asarray(m.faces))
    print('UV', time.time() - t, 's', len(F), 'triángulos')
