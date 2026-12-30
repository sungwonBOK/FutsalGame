"""얼굴을 가까이서 볼 때 필요한 고해상도 텍스처를 만든다. build_textures.py 다음에 실행한다.

SkinFace(색), FaceHairMask·TorsoHairMask·FaceBrowMask(More)(짧은 털 가닥), FaceRelief(높이·주름·그늘·윤기),
ScalpMap·TorsoScalpMap·BeardMap(털이 나는 자리), SkinPores(반복 모공 법선)

사용: python build_skin_detail.py <BASE.bin이 있는 폴더> <AfricanFootballPlayer 폴더>
"""
import sys, numpy as np
from PIL import Image
from scipy import ndimage as nd
from scipy.spatial import cKDTree
from mesh_export import load
S, C = sys.argv[1], sys.argv[2]
OUT = C + '/Appearance/Textures/'
N = 2048
rng = np.random.default_rng(11)
a, subs = load(S + '/BASE.bin')
ss = lambda e0, e1, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - e0) / (e1 - e0), 0, 1))
noise = lambda s: (lambda n: n / n.std())(nd.gaussian_filter(rng.standard_normal((N, N)), s, mode='wrap'))
def resize(im, size):
    """알파도 자료로 쓰므로, 투명도를 곱하지 않게 채널마다 따로 줄이거나 키운다."""
    return Image.merge(im.mode, [c.resize((size, size), Image.BICUBIC) for c in im.split()])
def save(name, x, size=None):
    im = Image.fromarray((np.clip(x, 0, 1) * 255 + .5).astype('u1'))
    (resize(im, size) if size else im).save(OUT + name + '.png')
def read(name): return np.asarray(resize(Image.open(OUT + name + '.png'), N), float) / 255

# 앞머리·옆머리·목덜미의 머리 경계 높이. build_textures.py의 HAIR와 같다.
HAIR = np.array([[0, 1.743], [30, 1.746], [48, 1.735], [58, 1.715], [66, 1.697], [72, 1.672], [82, 1.674], [90, 1.688], [100, 1.684], [110, 1.655], [125, 1.628], [150, 1.608], [180, 1.602]])
angle = lambda P: np.degrees(np.arctan2(abs(P[..., 0]), P[..., 2] - .005))

def raster(ids, values):
    """UV 공간에 정점 값을 굽고, 덮이지 않은 곳은 가장 가까운 값으로 채운다."""
    k = values.shape[1]; V = np.zeros((N, N, k), 'f4'); M = np.zeros((N, N), bool)
    for i in ids:
        for t in subs[i]:
            uv = a[t, 6:8] - np.floor(a[t, 6:8].mean(0)); q = values[t]
            x, y = uv[:, 0] * N, (1 - uv[:, 1]) * N
            x0, x1, y0, y1 = int(max(x.min() - 1, 0)), int(min(x.max() + 2, N)), int(max(y.min() - 1, 0)), int(min(y.max() + 2, N))
            d = (y[1] - y[2]) * (x[0] - x[2]) + (x[2] - x[1]) * (y[0] - y[2])
            if x1 <= x0 or y1 <= y0 or abs(d) < 1e-9: continue
            X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
            u = ((y[1] - y[2]) * (X - x[2]) + (x[2] - x[1]) * (Y - y[2])) / d
            v = ((y[2] - y[0]) * (X - x[2]) + (x[0] - x[2]) * (Y - y[2])) / d
            c = (u > -.02) & (v > -.02) & (u + v < 1.02)
            V[y0:y1, x0:x1][c] = (u[..., None] * q[0] + v[..., None] * q[1] + (1 - u - v)[..., None] * q[2])[c]
            M[y0:y1, x0:x1] |= c
    i = nd.distance_transform_edt(~M, return_distances=False, return_indices=True)
    return V[i[0], i[1]], M

def open_sky(ids, rays=96, reach=.05):
    """정점에서 바깥이 얼마나 트여 있는지(0~1). 콧구멍, 입술 사이, 귓속, 눈가가 어두워진다."""
    use = np.unique(np.concatenate([subs[i].ravel() for i in ids])); T = np.concatenate([subs[i] for i in ids])
    A, B, D = (a[T[:, k], :3].astype(float) for k in range(3)); centre = (A + B + D) / 3; tree = cKDTree(centre)
    g = np.pi * (1 + 5 ** .5) * np.arange(rays); z = np.sqrt((np.arange(rays) + .5) / rays); r = np.sqrt(1 - z * z)
    hemi = np.c_[r * np.cos(g), r * np.sin(g), z]; result = np.ones(len(a))
    for i in use:
        p, n = a[i, :3].astype(float), a[i, 3:6].astype(float); n /= np.linalg.norm(n) + 1e-9
        t = np.cross(n, [0, 1, 0] if abs(n[1]) < .9 else [1, 0, 0]); t /= np.linalg.norm(t); d = hemi @ np.array([t, np.cross(n, t), n])
        near = tree.query_ball_point(p, reach + .006); e1, e2, o = B[near] - A[near], D[near] - A[near], p + n * .0006 - A[near]
        h = np.cross(d[:, None], e2[None]); det = (e1[None] * h).sum(-1); f = 1 / np.where(abs(det) < 1e-14, 1e-14, det)
        u = f * (o[None] * h).sum(-1); q = np.cross(o, e1); v = f * (d @ q.T); dist = f * (e2 * q).sum(-1)[None]
        hit = np.where((u >= 0) & (v >= 0) & (u + v <= 1) & (dist > 0) & (dist < reach), dist, reach).min(1)
        result[i] = (hit / reach).mean()
    return result

FACE = [0, 1, 4]
sky = open_sky(FACE); lip = np.zeros(len(a)); lip[np.unique(subs[1])] = 1
face, faceM = raster(FACE, np.c_[a[:, :3], sky]); torso, torsoM = raster([3], np.c_[a[:, :3], sky])
P, sky = face[..., :3], face[..., 3]; Q = torso[..., :3]
lips = nd.gaussian_filter(raster([1], a[:, :3])[1].astype(float), 2.5)
x, y, z = abs(P[..., 0]), P[..., 1], P[..., 2]
hy, hz = y - 1.6252, z + .011   # 머리 뼈 기준

# ---- 짧은 털: 자라는 방향으로 누운 가닥을 하나씩 찍는다 ----
def strokes(field, where, count, length, width, dark=.75):
    gy, gx = np.gradient(nd.gaussian_filter(field, 4)); size = np.hypot(gx, gy) + 1e-9; gx, gy = gx / size, gy / size
    pick = np.flatnonzero(where > .02); seed = rng.choice(pick, count, p=where.ravel()[pick] / where.ravel()[pick].sum())
    sy, sx = np.divmod(seed, N); sy, sx = sy + rng.random(count), sx + rng.random(count); out = np.zeros((N, N))
    turn = rng.normal(0, .28, count); dx, dy = gx.ravel()[seed], gy.ravel()[seed]
    dx, dy = dx * np.cos(turn) - dy * np.sin(turn), dx * np.sin(turn) + dy * np.cos(turn)
    size = length * rng.uniform(.6, 1.2, count); strong = dark * rng.uniform(.55, 1, count)
    for s in np.arange(0, length * 1.2, .7):
        on = s < size; cx, cy = sx[on] + dx[on] * s, sy[on] + dy[on] * s; ix, iy = np.floor(cx).astype(int), np.floor(cy).astype(int)
        for ox in (0, 1):
            for oy in (0, 1):
                w = np.where(ox, cx - ix, 1 - cx + ix) * np.where(oy, cy - iy, 1 - cy + iy) * strong[on] * (1 - .6 * s / size[on])
                np.add.at(out, ((iy + oy) % N, (ix + ox) % N), w * .7 * width)
    return 1 - np.exp(-1.25 * out)
CROWN = np.array([0, 1.79, -.055])
old, oldT = read('FaceHairMask'), read('TorsoHairMask')
hairline = lambda P: P[..., 1] - np.interp(angle(P), *HAIR.T)
# 귓바퀴는 얼굴 텍스처의 위쪽 두 구석에 따로 펼쳐져 있다. 머리 경계보다 높은 귀 끝에 털이 칠해지지 않게 뺀다.
EAR = (np.arange(N)[:, None] < .22 * N) & (hz < .0155) & (hy < .078) & faceM
def scalp(P):
    # 경계가 자로 그은 듯하지 않게 조금씩 흔든다.
    return ss(-.0045, .0075, hairline(P) + .0016 * noise(9) + .0012 * noise(3))
crown, crownT = (np.linalg.norm(p - CROWN, axis=-1) for p in (P, Q))
soft = lambda m: np.clip(nd.gaussian_filter(m, 5) * 1.5, 0, 1)
beardF, mustF, goatF = (soft(old[..., k]) for k in (1, 2, 3))
down, downT = -P[..., 1] + .25 * x, -Q[..., 1]
scalpF = scalp(P) * ~EAR
top = strokes(crown, scalpF, 120000, 10, 1.15)
beard = strokes(down, beardF, 34000, 9, 1.1); must = strokes(down, mustF, 5200, 9, 1.15); goat = strokes(down, goatF, 8000, 9, 1.15)
under = lambda s, area, k: np.clip(s + (1 - s) * area * k, 0, 1)
save('FaceHairMask', np.stack([under(top, scalpF, .28), under(beard, beardF, .16) * (1 - lips), under(must, mustF, .2) * (1 - lips), under(goat, goatF, .2) * (1 - lips)], 2))
nape = scalp(Q) * (Q[..., 1] > 1.58); neck = soft(oldT[..., 1])
save('TorsoHairMask', np.stack([under(strokes(crownT, nape, 16000, 10, 1.15), nape, .28), under(strokes(downT, neck, 6000, 9, 1.1), neck, .16), 0 * neck, 0 * neck], 2), 1024)

# ---- 눈썹: 원래 눈썹의 가운뎃줄과 두께를 재서 모양 여덟 가지로 바꿔 그린다 ----
old = read('FaceBrowMask')[..., 0]; on = (old > .25) & (hz > .04); cuts = np.linspace(x[on].min(), x[on].max(), 25); mid = (cuts[1:] + cuts[:-1]) / 2
rows = [hy[on & (x >= lo) & (x < hi)] for lo, hi in zip(cuts[:-1], cuts[1:])]
low, high = (np.array([np.percentile(r, q) if len(r) else np.nan for r in rows]) for q in (6, 94)); ok = ~np.isnan(low)
line = np.polyfit(mid[ok], ((low + high) / 2)[ok], 3); thick = np.polyfit(mid[ok], (high - low)[ok] / 2, 3); u = (x - cuts[0]) / (cuts[-1] - cuts[0]); level = np.polyval(line, mid[ok]).mean()
def brow(shift=0., size=1., end=1., flat=0.):
    flat = max(flat, .3)
    centre = np.polyval(line, np.clip(x, cuts[0], cuts[-1])) * (1 - flat) + level * flat + shift + .0016 * (1 - 2 * np.clip(u, 0, 1))
    half = np.clip(np.polyval(thick, np.clip(x, cuts[0], cuts[-1])), .0009, None) * size * np.clip((end - u) / .28, .1, 1)
    area = ss(half + .0012, half - .0010, abs(hy - centre)) * ss(-.05, .07, u + .5 * (hy - centre) / .01 * .05) * ss(end + .02, end - .04, u) * (hz > .035)
    hair = strokes(x + (hy - centre) * (.9 - 1.5 * ss(-.002, .003, hy - centre)) + .8 * hy * np.clip(1 - 2.2 * u, 0, 1), area * (.35 + .65 * ss(half, 0, abs(hy - centre))), int(6200 * size * end), 17, 1.1, .8)
    return under(hair, nd.gaussian_filter(area, 2), .34)
save('FaceBrowMask', np.stack([brow(), brow(size=1.55), brow(size=.6), brow(flat=.75, size=1.05)], 2))
arch = np.clip(u, 0, 1)
save('FaceBrowMaskMore', np.stack([brow(.0030 * np.interp(arch, [0, .62, 1], [-.6, 1, -1.1]), 1.1), brow(.0022 * (1 - (2 * arch - 1) ** 2) - .0008), brow(size=1.2, end=.74), brow(.0012 - .0052 * arch ** 2)], 2))

# ---- 머리가 나는 자리: r 경계까지 거리, g 옆머리의 높이, b 이마선에서 뒤로 간 거리, a 정수리에서의 거리 ----
front = a[np.unique(subs[0]), :3].astype(float)
edge = front[(abs(hairline(front)) < .006) & (angle(front) < 64)]
def places(P):
    low = np.interp(angle(P), *HAIR.T); side = ss(60, 74, angle(P))
    rise = 1 - side * (1 - np.clip((P[..., 1] - low) / (1.772 - low), 0, 1))
    behind = cKDTree(edge).query(P.reshape(-1, 3))[0].reshape(P.shape[:2]) * (hairline(P) > 0)
    temple = np.exp(-((abs(P[..., 0]) - .050) / .020) ** 2) * ss(.0, .05, P[..., 2])
    behind = behind / (.085 * (1 + .9 * temple)) + side * ss(.03, -.01, P[..., 2])
    return np.stack([np.clip(.5 + hairline(P) / .03, 0, 1), rise, np.clip(behind, 0, 1), np.clip(np.linalg.norm(P - CROWN, axis=-1) / .10, 0, 1)], 2)
# 수염이 나는 자리: r 전체, g 콧수염, b 턱, a 턱끝에 가까운 정도(긴 수염의 길이)
chin = np.exp(-(x / .040) ** 2) * ss(.030, -.045, hy) * (hz > -.02)
save('BeardMap', np.stack([np.maximum(beardF, 0), mustF, goatF, chin], 2)[::4, ::4])
scalpPlaces = places(P[::4, ::4]); scalpPlaces[..., 0] *= ~EAR[::4, ::4]; save('ScalpMap', scalpPlaces); save('TorsoScalpMap', places(Q[::4, ::4]))

# ---- 색: 붉은 기, 얼룩, 입술 ----
skin = read('SkinFace')[..., :3]
near = lambda cx, cy, r: np.exp(-(((x - cx) ** 2 + (hy - cy) ** 2) / r ** 2)) * (hz > .02)
ears = raster([4], a[:, :3])[1]
red = .55 * near(.042, .018, .022) + .75 * near(.0, .031, .013) + .5 * near(.014, .026, .010) + .35 * near(0, -.045, .018) + .5 * nd.gaussian_filter(ears.astype(float), 4)
blotch = 1 + .006 * noise(38) + .005 * noise(14) + .008 * noise(5)
red = np.clip(red * (1 + .25 * noise(20)), 0, 1.2)
skin = skin * blotch[..., None] * (1 - red[..., None] * np.array([.0, .125, .115]))
yellow = near(.0, .10, .05)[..., None]; skin = skin * (1 - yellow * np.array([0, .005, .035]))
hollow = np.exp(-((x - .024) / .013) ** 2 - ((hy - .047) / .007) ** 2) * (hz > .05)
skin = skin * (1 - hollow[..., None] * np.array([.06, .085, .06]))
crack = nd.gaussian_filter(rng.standard_normal((N, N)), (9, 1.3)); crack /= crack.std()
skin = skin * (1 - lips[..., None] * (np.array([.02, .20, .17]) + .025 * crack[..., None]))
spots = np.zeros((N, N)); k = rng.integers(0, N, (150, 2)); np.add.at(spots, (k[:, 0], k[:, 1]), rng.uniform(3, 9, 150)); skin = skin * (1 - np.clip(nd.gaussian_filter(spots, 1.6), 0, .16)[..., None] * np.array([.6, .9, 1.]))
save('SkinFace', skin)

# ---- 높이: 모공과 잔결, 입술 주름 / 나이 주름 / 그늘 / 윤기 ----
grain = np.asarray(Image.open(C + '/Textures/FACE.jpg').convert('L').resize((N, N), Image.BICUBIC), float) / 255
grain = nd.gaussian_filter(grain, 1.2) - nd.gaussian_filter(grain, 7); inside = nd.binary_erosion(faceM, iterations=14); grain = np.clip(grain * inside / grain[inside].std(), -2.5, 2.5)
pit = np.zeros((N, N)); k = rng.integers(0, N, (52000, 2)); np.add.at(pit, (k[:, 0], k[:, 1]), rng.uniform(.4, 1, 52000)); pit = nd.gaussian_filter(pit, 1.5) * 9
porous = np.clip(.30 + 1.1 * near(0, .035, .024) + .9 * near(.030, .030, .020) + .5 * near(0, .1, .04) + .4 * near(0, -.045, .025), 0, 1.4)
height = .5 + (.030 * noise(1.6) * .6 + .034 * grain - .11 * np.clip(pit, 0, 1.5) * porous) * (1 - lips) + .075 * lips * crack
wrinkle = nd.gaussian_filter(read('FaceDetailMask')[..., 0], 2.0)
gloss = .62 + .20 * near(0, .1, .045) + .26 * near(0, .035, .022) + .08 * near(.035, .02, .02) + .30 * lips - .12 * soft(old[..., 1]) + .03 * noise(6)
save('FaceRelief', np.stack([height, wrinkle, np.clip(ss(.12, .80, sky), 0, 1), gloss], 2))

# ---- 몸에 반복해서 쓰는 모공 ----
M = 512
def tile(s): n = nd.gaussian_filter(rng.standard_normal((M, M)), s, mode='wrap'); return n / n.std()
pit = np.zeros((M, M)); k = rng.integers(0, M, (2600, 2)); np.add.at(pit, (k[:, 0], k[:, 1]), 1); pit = nd.gaussian_filter(pit, 2.2, mode='wrap'); pit /= pit.max()
cells = np.sort(cKDTree(np.vstack([k + [ox * M, oy * M] for ox in (-1, 0, 1) for oy in (-1, 0, 1)])).query(np.stack(np.mgrid[0:M, 0:M], -1).reshape(-1, 2), k=2)[0], 1)
crease = np.exp(-((cells[:, 1] - cells[:, 0]).reshape(M, M) / 1.6) ** 2)
h = nd.gaussian_filter(-.9 * pit - .55 * crease + .12 * tile(2), .8, mode='wrap'); gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)); gy = (np.roll(h, 1, 0) - np.roll(h, -1, 0))
n = np.stack([-gx * 2.2, -gy * 2.2, np.ones((M, M))], 2); n /= np.linalg.norm(n, axis=2, keepdims=True); save('SkinPores', n * .5 + .5)
