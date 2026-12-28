"""캐릭터 외형용 텍스처 생성: 피부색을 뺀 중립 피부, 머리·수염·눈썹 마스크, 홍채, 속눈썹, 팀 유니폼.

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

HAIR = np.array([[0, 1.754], [30, 1.757], [48, 1.744], [58, 1.722], [66, 1.700], [72, 1.672], [82, 1.672], [90, 1.700], [112, 1.690], [130, 1.645], [150, 1.612], [180, 1.604]])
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
def neutral(x, m, power=.7):
    x = fill_out(x, nd.binary_erosion(m, iterations=9))
    return srgb(np.clip(.62 * (lin(x) / mean) ** power, 0, 1))
save('SkinFace.png', neutral(face, faceM)); save('SkinTorso.png', neutral(img('TORSO.jpg'), torsoM))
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
save('Eyelashes.png', np.dstack([np.zeros((N, N, 3)), lash]))

# ---- 유니폼: 파란 부분만 붉게 바꾼 레드팀 버전 ----
sh = img('SHIRT_15.jpg'); b = sh[..., 2]; r = sh[..., 0]; blue = np.clip((b - r) * 1.7, 0, 1)[..., None]
red = np.stack([b * 1.12, sh[..., 1] * .9 + .02, r * .9 + .03], 2)
save('ShirtRed.png', sh * (1 - blue) + red * blue)
save('ShirtBlue.png', sh * (1 - blue) + np.stack([r + .03, sh[..., 1] + b * .22, b * 1.2], 2) * blue)
