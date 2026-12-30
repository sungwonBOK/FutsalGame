"""캐릭터 외형용 텍스처 생성: 피부색을 뺀 중립 피부, 머리·수염·눈썹 마스크, 홍채, 속눈썹.

사용: python build_textures.py <BASE.bin이 있는 폴더> <AfricanFootballPlayer 폴더>
BASE.bin은 Unity 메뉴 Tools/Futsal/Appearance/Export Mesh For Art Scripts 로 만든다.
"""
import sys, os, numpy as np
from PIL import Image
from scipy import ndimage as nd
from mesh_export import load
S, C = sys.argv[1], sys.argv[2]
SRC, OUT = C + '/Textures/', C + '/Appearance/Textures/'
N = 1024
rng = np.random.default_rng(7)
a, subs = load(S + '/BASE.bin')
lin = lambda x: np.where(x <= .04045, x / 12.92, ((x + .055) / 1.055) ** 2.4)
srgb = lambda x: np.where(x <= .0031308, x * 12.92, 1.055 * np.clip(x, 1e-9, None) ** (1 / 2.4) - .055)
img = lambda n: np.asarray(Image.open(SRC + n).convert('RGB').resize((N, N)), float) / 255
def save(n, x): Image.fromarray((np.clip(x, 0, 1) * 255 + .5).astype('u1')).save(OUT + n)
ss = lambda e0, e1, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - e0) / (e1 - e0), 0, 1))

def raster(ids):
    """UV 공간에 3D 위치를 굽는다. (위치맵, 덮인 영역)"""
    P = np.zeros((N, N, 3)); M = np.zeros((N, N), bool)
    for i in ids:
        for t in subs[i]:
            uv = a[t, 6:8] - np.floor(a[t, 6:8].mean(0)); p = a[t, :3]
            x, y = uv[:, 0] * N, (1 - uv[:, 1]) * N
            x0, x1, y0, y1 = int(max(x.min() - 1, 0)), int(min(x.max() + 2, N)), int(max(y.min() - 1, 0)), int(min(y.max() + 2, N))
            if x1 <= x0 or y1 <= y0: continue
            X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
            d = (y[1] - y[2]) * (x[0] - x[2]) + (x[2] - x[1]) * (y[0] - y[2])
            if abs(d) < 1e-9: continue
            u = ((y[1] - y[2]) * (X - x[2]) + (x[2] - x[1]) * (Y - y[2])) / d
            v = ((y[2] - y[0]) * (X - x[2]) + (x[0] - x[2]) * (Y - y[2])) / d
            k = (u > -.02) & (v > -.02) & (u + v < 1.02)
            q = u[..., None] * p[0] + v[..., None] * p[1] + (1 - u - v)[..., None] * p[2]
            P[y0:y1, x0:x1][k] = q[k]; M[y0:y1, x0:x1] |= k
    i = nd.distance_transform_edt(~M, return_distances=False, return_indices=True)
    return P[i[0], i[1]], M

def fill_out(x, m):
    i = nd.distance_transform_edt(~m, return_distances=False, return_indices=True)
    return x[i[0], i[1]]

HAIR = np.array([[0, 1.743], [30, 1.746], [48, 1.735], [58, 1.715], [66, 1.697], [72, 1.672], [82, 1.674], [90, 1.688], [100, 1.684], [110, 1.655], [125, 1.628], [150, 1.608], [180, 1.602]])
BEARD_TOP = np.array([[0, 1.597], [14, 1.598], [20, 1.616], [35, 1.622], [55, 1.638], [70, 1.672], [82, 1.676], [90, 1.60], [180, 1.0]])
def angle(P): return np.degrees(np.arctan2(abs(P[..., 0]), P[..., 2] - .005))
def scalp(P): return ss(-.004, .005, P[..., 1] - np.interp(angle(P), *HAIR.T))
def beard(P):
    t = angle(P)
    low = np.interp(t, [0, 30, 60, 85], [1.560, 1.562, 1.575, 1.61])
    return ss(-.004, .004, np.interp(t, *BEARD_TOP.T) - P[..., 1]) * ss(-.006, .008, P[..., 1] - low) * (t < 88)
def strands(s=.8, lo=.55):
    n = nd.gaussian_filter(rng.standard_normal((N, N)), (s * 2.2, s * .6)); n /= n.std()
    return np.clip(lo + (1 - lo) * (.5 + .55 * n), 0, 1)

# ---- 피부 ----
faceP, faceM = raster([0, 1, 4]); lipP, lipM = raster([1]); torsoP, torsoM = raster([3])
face = img('FACE.jpg'); lum = face.mean(2)
box = np.zeros((N, N), bool); box[455:530, 280:470] = box[455:530, 560:745] = True
base = nd.median_filter(lum, 5); around = nd.gaussian_filter(np.where(box, 0, lum), 40) / nd.gaussian_filter((~box).astype(float), 40)
brow = np.clip((around * .86 - lum) / (around * .62), 0, 1) * box
brow = nd.gaussian_filter(brow, .7)
hole = nd.binary_dilation(brow > .06, iterations=7)
w = nd.gaussian_filter((~hole).astype(float), 9) + 1e-6
patch = np.stack([nd.gaussian_filter(face[..., c] * ~hole, 9) / w for c in range(3)], 2)
grain = face - np.stack([nd.gaussian_filter(face[..., c], 3) for c in range(3)], 2)
soft = nd.gaussian_filter(hole.astype(float), 3)[..., None]
face = face * (1 - soft) + (patch + np.roll(grain, -110, 0)) * soft
mean = lin(face[250:450, 350:680]).mean((0, 1))
def even(x, keep):
    """사진에서 온 얼룩과 그늘을 고르게 편다. 모공 같은 잔결은 남기고, keep(입술 등)은 건드리지 않는다."""
    blur = lambda s: np.stack([nd.gaussian_filter(x[..., c], s, mode='nearest') for c in range(3)], 2)
    return x - (blur(4) - x[~keep].mean(0)) * .82 * (1 - nd.gaussian_filter(keep.astype(float), 6))[..., None]
def neutral(x, m, power=.7, keep=np.zeros((N, N), bool)):
    x = even(fill_out(x, nd.binary_erosion(m, iterations=9)), keep)
    return srgb(np.clip(.62 * (lin(x) / mean) ** power, 0, 1))
save('SkinFace.png', neutral(face, faceM, keep=nd.binary_dilation(lipM, iterations=4))); save('SkinTorso.png', neutral(img('TORSO.jpg'), torsoM))
_, am = raster([8, 11]); save('SkinArms.png', neutral(img('ARMS.jpg'), am))
_, lm = raster([5, 14]); save('SkinLegs.png', neutral(img('LEGS.jpg'), lm))

# ---- 털 마스크 ----
x, y, z = abs(faceP[..., 0]), faceP[..., 1], faceP[..., 2]
notlip = 1 - nd.gaussian_filter(nd.binary_dilation(lipM, iterations=3).astype(float), 2)
front = z > .07
must = ss(-.001, .003, np.interp(x, [0, .02, .034, .04], [1.6385, 1.637, 1.624, 1.612]) - y) * ss(-.001, .003, y - np.interp(x, [0, .02, .03, .036], [1.627, 1.623, 1.610, 1.606])) * front * notlip * (1 - ss(.034, .039, x))
goat = ss(0, .005, np.interp(x, [0, .012, .022, .028], [1.598, 1.600, 1.597, 1.585]) - y) * ss(-.004, .004, y - 1.560) * (1 - ss(.020, .027, x)) * notlip
goat = np.maximum(goat, 0) * (z > .04)
full = np.maximum(beard(faceP) * notlip, must)
S1 = strands()
save('FaceHairMask.png', np.stack([scalp(faceP) * strands(.7, .7), full * S1, must * S1, goat * S1], 2))
def warp(sy, shear):
    o = np.zeros((N, N))
    for x0, x1, sg in ((280, 470, 1), (560, 745, -1)):
        k = brow[:, x0:x1]; Y, X = np.mgrid[0:N, 0:x1 - x0].astype(float)
        cx = np.arange(x1 - x0); line = np.array([np.average(np.arange(N), weights=k[:, i] + 1e-9) if k[:, i].sum() > .5 else np.nan for i in cx])
        ok = ~np.isnan(line); line = np.polyval(np.polyfit(cx[ok], line[ok], 3), cx); tgt = line * (1 - shear) + line[ok].mean() * shear
        o[:, x0:x1] = nd.map_coordinates(k, [line[None] + (Y - tgt[None]) / sy, X], order=1)
    return o
save('FaceBrowMask.png', np.stack([brow, warp(1.45, 0), warp(.6, 0), warp(1.05, .75)], 2))
tz = np.zeros((N, N)); save('TorsoHairMask.png', np.stack([scalp(torsoP) * (torsoP[..., 1] > 1.58) * strands(.7, .7), beard(torsoP) * S1 * (torsoP[..., 1] > 1.54), tz, tz], 2))

# ---- 눈 ----
eye = img('EYES.jpg'); g = eye.mean(2); save('Iris.png', np.repeat(np.clip(g * 1.55, 0, 1)[..., None], 3, 2))
lash = np.asarray(Image.open(SRC + 'EYELASHES.jpg').convert('L'), float) / 255
# 원본의 검은 바탕이 완전한 0이 아니라 눈꺼풀에 막처럼 남으므로 잘라낸다.
save('Eyelashes.png', np.dstack([np.zeros((N, N, 3)), np.clip((lash - .235) / .765, 0, 1)]))


# ---- 피부 세부: r 주름, g 주근깨, b 눈가 음영, a 입술 ----
hy = y - 1.6252  # 머리 뼈 기준 높이
noise = nd.gaussian_filter(rng.standard_normal((N, N)), 6); noise /= noise.std()
def line(points, width, strength):
    """앞에서 본 (x, y) 꺾은선을 따라 양끝이 흐려지는 선을 그린다."""
    p = np.array(points, float); best = np.full((N, N), 9.); along = np.zeros((N, N))
    seg = np.r_[0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))]
    for k in range(len(p) - 1):
        d = p[k + 1] - p[k]; t = np.clip(((x - p[k, 0]) * d[0] + (hy - p[k, 1]) * d[1]) / (d @ d), 0, 1)
        q = np.hypot(x - p[k, 0] - t * d[0], hy - p[k, 1] - t * d[1]); c = q < best
        best = np.where(c, q, best); along = np.where(c, (seg[k] + t * (seg[k + 1] - seg[k])) / seg[-1], along)
    return (.55 * np.exp(-(best / width) ** 2) + .45 * np.exp(-(best / (width * 3)) ** 2)) * ss(0, .18, along) * ss(0, .25, 1 - along) * strength * np.clip(1 + .22 * noise, .4, 1.3)
folds = [
    ([(.0165, .031), (.024, .020), (.031, .006), (.0345, -.008)], .0016, .85), ([(.030, -.012), (.0325, -.024), (.031, -.036)], .0013, .55),
    ([(.005, .080), (.006, .088), (.0055, .098)], .0011, .6),
    ([(.016, .0515), (.023, .0475), (.032, .0462), (.043, .050)], .0016, .6), ([(.018, .046), (.028, .0405), (.039, .041)], .0014, .35),
    ([(.0505, .066), (.057, .071), (.063, .077)], .0009, .6), ([(.051, .0625), (.058, .0632), (.0645, .0645)], .0009, .65), ([(.0505, .059), (.057, .0555), (.063, .051)], .0009, .6),
    ([(.044, .030), (.050, .015), (.051, -.002)], .0014, .35)]
folds += [([(-.004, h), (.012, h + .0022), (.027, h + .001), (.043, h - .0045)], .0011, s) for h, s in ((.106, .6), (.116, .65), (.127, .5))]
wrinkle = np.max([line(*f) for f in folds], 0) * (z > .035)
spots = np.zeros((N, N)); k = rng.integers(0, N, (2600, 2)); size = rng.uniform(.25, 1, 2600)
for s in (1.3, 2.1):
    layer = np.zeros((N, N)); pick = size > .6 if s > 2 else size <= .6
    np.add.at(layer, (k[pick, 0], k[pick, 1]), size[pick] * 2 * np.pi * s * s); spots = np.maximum(spots, nd.gaussian_filter(layer, s))
freckle = np.clip(spots, 0, 1) * np.exp(-((x - .026) / .026) ** 2 - ((hy - .036) / .021) ** 2) * notlip
eyeR = np.hypot((x - .0307) / .0225, (hy - .0635) / np.where(hy > .0635, .0125, .0095))
shade = np.exp(-((eyeR - .72) / .28) ** 2) * (z > .05) * np.where(hy > .0635, .85, .5)
lips = nd.gaussian_filter(lipM.astype(float), 1.2)
detail = np.stack([wrinkle, freckle, shade, lips], 2)
Image.fromarray((np.clip(detail, 0, 1) * 255 + .5).astype('u1'), 'RGBA').save(OUT + 'FaceDetailMask.png')
