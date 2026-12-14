"""Copia en Python de RailRush.Track.TrackPath (solo rectas, cambios de carril y curvas): planta en ejes de la
pista (sale del origen hacia +Z; yaw en grados, + = derecha) y alturas con Hermite monótono, igual que en C#."""
import numpy as np, json

SURFACE_HEIGHT = 0.012

def fwd(yaw):
    a = np.radians(yaw); return np.array([np.sin(a), np.cos(a)])

def right(yaw):
    a = np.radians(yaw); return np.array([np.cos(a), -np.sin(a)])

class Path:
    def __init__(self, layout):
        self.pieces = layout['pieces']
        self.lengths = []
        for p in self.pieces:
            self.lengths.append(abs(np.radians(p['ang'])) * p['r'] if p['t'] == 'C' else max(0.001, p['len']))
        self.start_pos, self.start_yaw, self.start_h, self.start_s = [], [], [], []
        pos = np.zeros(2); yaw = 0.0; h = 0.0; s = 0.0
        for i, p in enumerate(self.pieces):
            self.start_pos.append(pos.copy()); self.start_yaw.append(yaw); self.start_h.append(h); self.start_s.append(s)
            pos, yaw = self.eval_piece(i, self.lengths[i])
            h += p.get('rise', 0.0); s += self.lengths[i]
        self.length = s
        self.closure = pos.copy(); self.closure_yaw = yaw
        n = len(self.pieces)
        grade = [p.get('rise', 0.0) / self.lengths[i] for i, p in enumerate(self.pieces)]
        self.joint = np.zeros(n + 1)
        for i in range(n + 1):
            gp = grade[(i - 1) % n]; gn = grade[i % n]
            self.joint[i] = 0.0 if gp * gn <= 0 else 2 * gp * gn / (gp + gn)

    def eval_piece(self, i, t):
        p = self.pieces[i]; p0 = self.start_pos[i]; y0 = self.start_yaw[i]
        if p['t'] == 'C':
            r = p['r']; side = np.sign(p['ang']); th = np.degrees(t / r)
            c = p0 - side * r * right(y0); yaw = y0 - side * th
            return c + side * r * right(yaw), yaw
        return p0 + fwd(y0) * t, y0

    def height(self, i, u):
        L = self.lengths[i]; h0 = self.start_h[i]; h1 = h0 + self.pieces[i].get('rise', 0.0)
        m0 = self.joint[i] * L; m1 = self.joint[i + 1] * L
        u2 = u * u; u3 = u2 * u
        return (2*u3 - 3*u2 + 1) * h0 + (u3 - 2*u2 + u) * m0 + (-2*u3 + 3*u2) * h1 + (u3 - u2) * m1

    def samples(self, step=0.005):
        """(s, x, z, h, yaw, pieceIndex) cada `step` metros. La corrección de cierre se reparte como en C#."""
        n = int(np.ceil(self.length / step)); out = []
        for k in range(n + 1):
            s = min(k * self.length / n, self.length)
            i = int(np.searchsorted(self.start_s, s, side='right') - 1); i = min(max(i, 0), len(self.pieces) - 1)
            t = min(max(s - self.start_s[i], 0.0), self.lengths[i])
            pos, yaw = self.eval_piece(i, t)
            pos = pos - self.closure * (s / self.length)
            out.append((s, pos[0], pos[1], self.height(i, t / self.lengths[i]), yaw, i))
        return np.array(out)

def load(path):
    with open(path) as f: return json.load(f)

if __name__ == '__main__':
    import sys
    lay = load(sys.argv[1]); P = Path(lay)
    print('longitud %.3f m, hueco de cierre %.4f m, rumbo final %.3f' % (P.length, np.hypot(*P.closure), P.closure_yaw % 360))
