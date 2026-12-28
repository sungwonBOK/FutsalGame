"""두피 표면을 부풀려 헤어스타일 메시(OBJ)를 만든다. 좌표는 head 뼈 기준.

사용: python build_hair.py <BASE.bin이 있는 폴더> <AfricanFootballPlayer 폴더>
"""
import sys, numpy as np
from PIL import Image
from scipy import ndimage as nd
from mesh_export import load
S, C = sys.argv[1], sys.argv[2]
OUT = C + '/Appearance/Hair/'
HEAD = np.array([0, 1.625, -.011]); MID = np.array([0, 1.695, -.012])
HAIR = np.array([[0, 1.756], [30, 1.758], [48, 1.745], [58, 1.724], [66, 1.702], [74, 1.690], [90, 1.703], [112, 1.692], [130, 1.648], [150, 1.614], [180, 1.606]])
rng = np.random.default_rng(3)
ss = lambda e0, e1, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - e0) / (e1 - e0), 0, 1))

def weld(P, T):
    _, first, inv = np.unique(np.round(P, 5), axis=0, return_index=True, return_inverse=True)
    T = inv.reshape(-1)[T]; return P[first], T[(T[:, 0] != T[:, 1]) & (T[:, 1] != T[:, 2]) & (T[:, 0] != T[:, 2])]
def normals(P, T):
    f = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); n = np.zeros_like(P)
    for i in range(3): np.add.at(n, T[:, i], f)
    return n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-12)
def subdivide(P, T):
    e = np.sort(np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]), 1)
    u, inv = np.unique(e, axis=0, return_inverse=True); inv = inv.reshape(-1); k = len(T)
    a, b, c = (inv[i * k:(i + 1) * k] + len(P) for i in range(3))
    return np.vstack([P, P[u].mean(1)]), np.vstack([np.c_[T[:, 0], a, c], np.c_[T[:, 1], b, a], np.c_[T[:, 2], c, b], np.c_[a, b, c]])
def relax(P, T, n):
    for _ in range(n):
        s = np.zeros_like(P); c = np.zeros(len(P))
        for i in range(3):
            for j in range(3):
                if i != j: np.add.at(s, T[:, i], P[T[:, j]]); np.add.at(c, T[:, i], 1)
        P = P * .5 + s / c[:, None] * .5
    return P

a, subs = load(S + '/BASE.bin')
P, T = weld(a[:, :3].astype(float), np.vstack([subs[0], subs[3]]))
keep = (P[T][:, :, 1] > 1.58).all(1); T = T[keep]
def used(P, T):
    u, i = np.unique(T, return_inverse=True); return P[u], i.reshape(-1, 3)
P, T = used(P, T)
for _ in range(2): P, T = subdivide(P, T)
P = relax(P, T, 3)
def edge(P):
    t = np.degrees(np.arctan2(abs(P[:, 0]), P[:, 2] - .005)); return P[:, 1] - np.interp(t, *HAIR.T)
T = T[(edge(P)[T] > -.006).all(1)]; P, T = used(P, T)
Nn = normals(P, T)
if (Nn * (P - MID)).sum() < 0: T = T[:, ::-1]; Nn = -Nn
D = edge(P); R = P - MID; X, Y, Z = P[:, 0], P[:, 1], P[:, 2] + .012
UP = np.array([0, 1., 0]); BACK = np.array([0, 0, -1.])

class Noise:
    def __init__(s, scale): s.g = nd.gaussian_filter(rng.standard_normal((48,) * 3), 1, mode='wrap'); s.g /= abs(s.g).max(); s.k = scale
    def __call__(s, Q): return nd.map_coordinates(s.g, (Q * s.k).T % 48, order=1, mode='grid-wrap')
clump, curl, fine = Noise(110), Noise(260), Noise(600)

def shell(h, lean=None, cut=.0008):
    """h: 두피에서의 높이(m). 경계와 h가 0인 곳은 피부 밑으로 넣어 숨긴다."""
    V = P + Nn * (h - .003 * (h < cut))[:, None]
    if lean is not None: V = V + lean
    k = (h[T] > cut).any(1) if (h < cut).any() else np.ones(len(T), bool)
    return used(V, T[k])
top = ss(1.735, 1.765, Y)
rim = lambda w=.014: ss(-.003, w, D)
def tube(path, r):
    k = 7; path = np.asarray(path); V = []; F = []
    for i, p in enumerate(path):
        d = path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]; d /= np.linalg.norm(d) + 1e-9
        s = np.cross(d, [.3, .1, 1.]); s /= np.linalg.norm(s); u = np.cross(d, s)
        for j in range(k): q = 2 * np.pi * j / k; V.append(p + (r[i]) * (np.cos(q) * s + np.sin(q) * u))
        if i: F += [t for j in range(k) for t in ([(i - 1) * k + j, i * k + j, i * k + (j + 1) % k], [(i - 1) * k + j, i * k + (j + 1) % k, (i - 1) * k + (j + 1) % k])]
    V = np.array(V); F = np.array(F); n = normals(V, F)
    c = np.repeat(path, k, 0)
    return V, (F if ((V - c) * n).sum() > 0 else F[:, ::-1])
def join(*m):
    V, F, o = [], [], 0
    for v, f in m: V.append(v); F.append(f + o); o += len(v)
    return np.vstack(V), np.vstack(F)
def sphere(c, r, n=28):
    th, ph = np.meshgrid(np.linspace(0, np.pi, n), np.linspace(0, 2 * np.pi, n), indexing='ij')
    d = np.stack([np.sin(th) * np.cos(ph), np.cos(th), np.sin(th) * np.sin(ph)], -1).reshape(-1, 3)
    i, j = np.meshgrid(np.arange(n - 1), np.arange(n - 1), indexing='ij'); q = (i * n + j).ravel()
    F = np.vstack([np.c_[q, q + 1, q + n], np.c_[q + 1, q + n + 1, q + n]])
    V = d * r * (1 + .05 * np.cos(ph.ravel() * 9 + th.ravel() * 5))[:, None] + c
    if (normals(V, F) * d).sum() < 0: F = F[:, ::-1]
    return weld(V, F)

groove = lambda s, w, amp: amp * np.cos(s * 2 * np.pi / w)
front = ss(-.02, .085, Z)
styles = {}
styles['Crew'] = shell(rim() * (.004 + .011 * top) + rim() * .0022 * clump(P) * top)
s = X + .25 * Z; part = np.exp(-((X + .034) / .0035) ** 2) * ss(1.74, 1.755, Y)
styles['SidePart'] = shell(rim() * (.006 + .016 * top * (.75 + .5 * ss(-.034, .03, X))) * (1 - .8 * part) + rim() * groove(Z + .4 * X + .006 * clump(P), .009, .0011), lean=(rim() * top * .008)[:, None] * np.array([1, 0, 0]))
styles['Quiff'] = shell(rim(.01) * (.004 + top * (.014 + .030 * front ** 1.5)) + rim() * top * (groove(X + .006 * clump(P), .010, .0018)), lean=(rim() * top * front)[:, None] * (UP * .010 + BACK * .006))
styles['SlickBack'] = shell(rim(.012) * (.008 + .006 * top) + rim() * groove(np.arctan2(X, Y - 1.66) * .1 + .003 * clump(P), .0068, .0013))
ridge = np.clip(1 - (abs(X) / .021) ** 2.5, 0, 1)
styles['Mohawk'] = shell(rim(.02) * ridge * (.040 + .012 * front + .006 * clump(P)) * ss(1.63, 1.72, Y), lean=None)
ball = MID + [0, .022, -.012]; dirs = P - ball; dirs /= np.linalg.norm(dirs, axis=1, keepdims=True)
round_ = ball + dirs * (.140 + .004 * curl(P) + .002 * fine(P))[:, None]
styles['Afro'] = shell(np.full(len(P), .001) * (rim(.02) > 0), lean=(round_ - P) * (rim(.022) ** .7)[:, None])
styles['CurlyTop'] = shell(rim(.012) * top * (.024 + .012 * curl(P) + .005 * clump(P)) + rim() * .002)
styles['Cornrows'] = shell(rim(.008) * (.0032 + .0042 * abs(np.cos(np.arctan2(X, Y - 1.67) * 9.5))) * (.9 + .25 * np.cos(Z * 2 * np.pi / .006)))
V, F = styles['SlickBack']; styles['Bun'] = join((V, F), sphere(np.array([0, 1.775, -.088]), .030))
# 어깨 위까지 내려오는 머리: 매끈한 윗머리 + 귀 뒤로 도는 커튼
th = np.radians(np.linspace(82, 278, 90)); yy = np.linspace(1.755, 1.535, 40)
def curtain(off):
    g = []
    for i, y in enumerate(yy):
        f = i / 39; rx = np.interp(y, [1.535, 1.60, 1.70, 1.755], [.074, .083, .086, .066]) + off; rz = np.interp(y, [1.535, 1.60, 1.70, 1.755], [.082, .098, .108, .085]) + off
        w = .0022 * np.cos(th * 34 + 2 * np.sin(f * 5)) * min(1, f * 3)
        yb = y - (.012 * np.cos(th * 9) * f)
        g.append(np.c_[(rx + w) * np.sin(th), yb, -.012 + (rz + w) * np.cos(th)])
    return np.array(g)
o, inn = curtain(.0), curtain(-.012); m, k = o.shape[:2]; V = np.vstack([o.reshape(-1, 3), inn.reshape(-1, 3)]); F = []
for i in range(m - 1):
    for j in range(k - 1): q = i * k + j; F += [[q, q + 1, q + k], [q + 1, q + k + 1, q + k]]
F = np.array(F); 
if (normals(V, F)[:m * k] * (V[:m * k] - MID)).sum() < 0: F = F[:, ::-1]
F2 = F[:, ::-1] + m * k; B = []
loop = [(m - 1) * k + j for j in range(k)]
for p, q in zip(loop[:-1], loop[1:]): B += [[p, q, p + m * k], [q, q + m * k, p + m * k], [q, p, p + m * k], [q + m * k, q, p + m * k]]
for c in (0, k - 1):
    for i in range(m - 1): p, q = i * k + c, (i + 1) * k + c; B += [[p, q, p + m * k], [q, q + m * k, p + m * k], [q, p, p + m * k], [q + m * k, q, p + m * k]]
styles['Long'] = join(styles['SlickBack'], (V, np.vstack([F, F2])), (V.copy(), np.array(B)))
# 드레드: 두피에서 솟아 옆·뒤로 떨어지는 가닥
cand = np.where((D > .008))[0]; roots = []; rng.shuffle(cand)
for i in cand:
    if all(np.linalg.norm(P[i] - P[j]) > .0135 for j in roots): roots.append(i)
tubes = []
for i in roots:
    out = R[i] * [1, 0, 1]; out[2] -= .02 + .05 * ss(.0, .08, Z[i]) * (abs(X[i]) < .05); out /= np.linalg.norm(out) + 1e-9
    L = .075 + .05 * rng.random(); p = P[i] - Nn[i] * .003; v = Nn[i] * .9 + out * .5; path = [p]
    for q in range(8):
        v = v * .72 + np.array([0, -1., 0]) * .30 + out * .10; p = p + v / np.linalg.norm(v) * L / 8
        e = (p - MID) / [.083, .108, .110]; l = np.linalg.norm(e)
        if l < 1.0: p = MID + e / l * [.083, .108, .110]
        path.append(p)
    tubes.append(tube(path, np.array([.0052, .0056, .0055, .0054, .0053, .0051, .0048, .004, .0012])))
styles['Locs'] = join(shell(rim() * .004), *tubes)

for name, (V, F) in styles.items():
    n = normals(V, F); V = V - HEAD; r = V + HEAD - MID
    uv = np.c_[np.arctan2(r[:, 0], r[:, 2]) / np.pi * 3, r[:, 1] * 12]
    with open(OUT + f'Hair{name}.obj', 'w') as f:   # Unity의 OBJ 가져오기가 X를 뒤집으므로 미리 뒤집어 쓴다
        f.write(f'o Hair{name}\n')
        f.writelines('v %.5f %.5f %.5f\n' % (-v[0], v[1], v[2]) for v in V)
        f.writelines('vt %.4f %.4f\n' % tuple(t) for t in uv)
        f.writelines('vn %.4f %.4f %.4f\n' % (-q[0], q[1], q[2]) for q in n)
        f.writelines('f %d/%d/%d %d/%d/%d %d/%d/%d\n' % tuple(np.repeat(t[::-1] + 1, 3)) for t in F)
    print(name, len(V), len(F), 'roots', len(roots) if name == 'Locs' else '')
g = np.random.default_rng(1).standard_normal((512, 512)); g = nd.gaussian_filter(g, (14, .8), mode='wrap'); g = .78 + .12 * g / g.std()
Image.fromarray((np.clip(g, .35, 1) * 255).astype('u1')).convert('RGB').save(C + '/Appearance/Textures/HairStrands.png')
