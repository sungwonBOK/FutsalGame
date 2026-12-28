"""두피 표면을 부풀려 헤어스타일 메시(OBJ)를 만든다. 좌표는 head 뼈 기준.

사용: python build_hair.py <BASE.bin이 있는 폴더> <AfricanFootballPlayer 폴더>
"""
import sys, numpy as np
from PIL import Image
from scipy import ndimage as nd
from scipy.spatial import cKDTree
from scipy.interpolate import PchipInterpolator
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
        f = i / 39; rx = PchipInterpolator([1.535, 1.60, 1.66, 1.70, 1.755], [.076, .087, .0935, .090, .066])(y) + off; rz = np.interp(y, [1.535, 1.60, 1.70, 1.755], [.082, .098, .108, .085]) + off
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

# ---- 앞머리, 뒷머리, 가닥을 조합한 스타일 ----
turn = np.degrees(np.arctan2(abs(X), P[:, 2] - .005))   # 0=정면, 90=옆, 180=뒤
face = a[:, :3][(a[:, 2] > .02) & (a[:, 1] > 1.60) & (a[:, 1] < 1.80)]
def on_face(x, y):
    """정면에서 본 (x, y) 자리의 피부 깊이 z."""
    d, i = cKDTree(face[:, :2]).query(np.c_[x, y], k=6); w = 1 / (d + 1e-4)
    return (face[i, 2] * w).sum(1) / w.sum(1)
def fringe(V, F, drop, band, lift, wide=62):
    """이마 경계 근처의 껍질을 이마를 따라 drop(m)만큼 내린다. V는 shell()을 자르기 전 정점 순서여야 한다."""
    w = ss(band, 0, D) * ss(wide + 14, wide - 8, turn)
    y = V[:, 1] - drop * w; z = on_face(V[:, 0], y) + lift * ss(-.004, .012, D) + .0012
    return np.c_[V[:, 0], y, V[:, 2] * (1 - w) + np.maximum(z, V[:, 2] * (1 - w) + z * w) * w], F
def full(h, lean=None): V = P + Nn * h[:, None]; return (V if lean is None else V + lean), T
def drape(top_y, low_y, t0, t1, off=0., wave=.0022, ragged=.012, waves=34):
    """귀 옆이나 뒤로 떨어지는 두께 있는 머리 한 장."""
    th = np.radians(np.linspace(t0, t1, 90)); ys = np.linspace(top_y, low_y, 40); L = []
    for o in (off, off - .012):
        for i, y in enumerate(ys):
            f = i / 39; k = [1.535, 1.60, 1.66, 1.70, 1.755]
            rx = PchipInterpolator(k, [.077, .087, .0935, .090, .066])(y) + o; rz = PchipInterpolator(k, [.084, .097, .107, .110, .085])(y) + o
            tuck = .016 * ss(.30, 0, f)
            r = -tuck + wave * np.cos(th * waves + 2 * np.sin(f * 5)) * min(1, f * 3)
            L.append(np.c_[(rx + r) * np.sin(th), y - ragged * np.cos(th * 9) * f, -.012 + (rz + r) * np.cos(th)])
    V = np.vstack(L); n = 90; m = 40; F = []
    for i in range(m - 1):
        for j in range(n - 1): q = i * n + j; F += [[q, q + 1, q + n], [q + 1, q + n + 1, q + n]]
    F = np.array(F)
    if (normals(V, F)[:m * n] * (V[:m * n] - MID)).sum() < 0: F = F[:, ::-1]
    rim_ = [(m - 1) * n + j for j in range(n)]; B = []
    for line in (rim_, [i * n for i in range(m)], [i * n + n - 1 for i in range(m)]):
        for p, q in zip(line[:-1], line[1:]):
            B += [[p, q, p + m * n], [q, q + m * n, p + m * n], [q, p, p + m * n], [q + m * n, q, p + m * n]]
    return join((V, np.vstack([F, F[:, ::-1] + m * n])), (V.copy(), np.array(B)))
def strand(p, v, length, r, pull=.30, steps=8, body=(.083, .108, .110), bump=0):
    """p에서 v 방향으로 나와 중력으로 떨어지고 머리를 뚫지 않는 가닥."""
    path = [p]
    for q in range(steps):
        v = v * .72 + np.array([0, -1., 0]) * pull; p = p + v / np.linalg.norm(v) * length / steps
        e = (p - MID) / body; l = np.linalg.norm(e)
        if l < 1: p = MID + e / l * body
        path.append(p)
    taper = np.r_[np.ones(steps - 1), .8, .25]
    if bump: taper = taper * (1 + bump * np.cos(np.arange(steps + 1) * np.pi))
    return tube(path, r * taper)
def spread(mask, gap):
    c = np.where(mask)[0]; rng.shuffle(c); out = []
    for i in c:
        if all(np.linalg.norm(P[i] - P[j]) > gap for j in out): out.append(i)
    return out
chop = lambda x, w: np.clip(.5 + .35 * np.cos(x * 2 * np.pi / w + 5 * clump(P)) + .5 * curl(P), 0, 1)
messy = rim() * top * (.0045 * clump(P) + .0025 * curl(P))
styles['Crop'] = fringe(*full(rim(.01) * (.0025 + .013 * top) + messy), .020 + .010 * chop(X, .017), .030, .006)
styles['SoftMohawk'] = shell(rim(.01) * np.maximum(.0025, .0028 + top * np.clip(1 - (abs(X) / .046) ** 2.2, 0, 1) * (.018 + .014 * front) + messy + top * groove(X, .009, .0012)), lean=(rim() * top * front)[:, None] * (UP * .004))
styles['Fringe'] = fringe(*full(rim(.012) * (.010 + .010 * top) + rim() * groove(np.arctan2(X, Z + .03) * .1 + .004 * clump(P), .0085, .0012)), .043 + .008 * chop(X, .014), .045, .009)
split = ss(.002, .040, abs(X))
styles['Curtains'] = fringe(*full(rim(.012) * (.010 + .012 * top) * (.55 + .45 * ss(0, .010, abs(X))) + rim() * groove(np.arctan2(X, Z + .05) * .1, .0085, .0013)), .004 + .060 * split ** 1.3 + .004 * chop(X, .012), .050, .011, 74)
styles['Wavy'] = join(fringe(*full(rim(.012) * (.015 + .007 * top + .0030 * np.cos(Y * 2 * np.pi / .026 + 3 * clump(P)))), .004 + .040 * split, .045, .011, 74), drape(1.752, 1.592, 86, 274, .001, .0026, .008, 20))
styles['Mullet'] = join(fringe(*full(rim(.01) * (.004 + .015 * top) + messy), .014 + .010 * chop(X, .018), .026, .006), drape(1.715, 1.550, 112, 248, -.0065, .0022, .010, 40))
styles['CurlyMid'] = shell(rim(.014) * (.020 + .008 * top + .012 * curl(P) + .005 * clump(P)))
flat = ss(1.728, 1.748, Y) * ss(-.002, .009, D)
styles['HighTop'] = shell(np.full(len(P), .0015) * (flat > .02), lean=np.c_[X * .06 * flat, (1.824 - Y) * flat + .0025 * curl(P) * flat, (P[:, 2] + .012) * .04 * flat])
styles['Twists'] = join(shell(rim() * (.003 + .003 * top)), *[strand(P[i] - Nn[i] * .003, Nn[i] + np.array([rng.normal(0, .35), .35, rng.normal(0, .35)]), .034 + .012 * rng.random(), .0043, .12, 6, bump=.16) for i in spread((top > .42) & (D > .006), .0100)])
nape = spread((turn > 105) & (D > .004) & (D < .018), .0125)
styles['BraidsBack'] = join(styles['Cornrows'], *[strand(P[i] - Nn[i] * .002, Nn[i] * .5 + BACK * .6, .115 + .02 * rng.random(), .0052, .45, 16, bump=.17) for i in nape])
knot = np.array([0, 1.735, -.118])
tail = [strand(knot + [.010 * np.cos(q), .010 * np.sin(q), 0], np.array([.16 * np.cos(q), .25 + .2 * np.sin(q), -1.]), .165 + .02 * rng.random(), .0085, .62, 12, (.083, .120, .112)) for q in np.linspace(0, 2 * np.pi, 11)[:-1]]
styles['Ponytail'] = join(styles['SlickBack'], sphere(knot, .015, 16), *tail)
over = ss(1.715, 1.735, Y)
styles['TopKnot'] = join(shell(rim(.012) * over * (.007 + .005 * top + groove(np.arctan2(X, Z + .05) * .1, .0068, .0012))), sphere(np.array([0, 1.805, -.050]), .026))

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
