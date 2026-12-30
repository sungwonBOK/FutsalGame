"""유니폼 무늬와 주름 텍스처를 만든다. 색은 넣지 않고 자리만 나눠, 팀 색은 게임이 실행 중에 입힌다.

Kit*.png: r 보조색, g 강조색, b 어둡게 할 정도 / Kit*Folds.png: 주름과 봉제선의 법선
좌표는 원본 옷본(1024x1024)의 픽셀이다. 사용: python build_kit.py <AfricanFootballPlayer 폴더>
"""
import sys, numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd
OUT = sys.argv[1] + '/Appearance/Textures/'
N, K = 2048, 2           # 완성 크기, 옷본 1픽셀당 픽셀
rng = np.random.default_rng(21)
Y, X = np.mgrid[0:N, 0:N] / K
ss = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
noise = lambda s: (lambda n: n / n.std())(nd.gaussian_filter(rng.standard_normal((N, N)), s))

def shape(points):
    im = Image.new('L', (N * 2, N * 2)); ImageDraw.Draw(im).polygon([(x * K * 2, y * K * 2) for x, y in points], fill=255)
    return np.asarray(im.resize((N, N), Image.BOX), float) / 255
def near(points, margin):
    """꺾은선 둘레만 잘라 계산할 범위."""
    p = np.array(points, float); low, high = (p.min(0) - margin) * K, (p.max(0) + margin) * K
    return np.s_[max(int(low[1]), 0):max(int(high[1]), 1), max(int(low[0]), 0):max(int(high[0]), 1)]
def distance(points, area=np.s_[:, :]):
    """꺾은선까지의 거리(옷본 픽셀)."""
    p = np.array(points, float); x, y = X[area], Y[area]; best = np.full(x.shape, 1e9)
    for a, b in zip(p[:-1], p[1:]):
        d = b - a; t = np.clip(((x - a[0]) * d[0] + (y - a[1]) * d[1]) / (d @ d + 1e-9), 0, 1)
        best = np.minimum(best, np.hypot(x - a[0] - t * d[0], y - a[1] - t * d[1]))
    return best
def curve(points, steps=9):
    """점들을 부드럽게 잇는다(Catmull-Rom)."""
    p = np.array([points[0], *points, points[-1]], float); out = []
    for i in range(1, len(p) - 2):
        for t in np.linspace(0, 1, steps, endpoint=False):
            out.append(.5 * (2 * p[i] + (p[i + 1] - p[i - 1]) * t + (2 * p[i - 1] - 5 * p[i] + 4 * p[i + 1] - p[i + 2]) * t * t + (3 * p[i] - p[i - 1] - 3 * p[i + 1] + p[i + 2]) * t ** 3))
    return out + [tuple(p[-2])]
def stroke(points, width):
    p = curve(points); area = near(p, width); out = np.zeros((N, N))
    out[area] = ss(width / 2 + .6, width / 2 - .6, distance(p, area))
    return out

class Piece:
    def __init__(self): self.second, self.accent, self.dark, self.height = (np.zeros((N, N)) for _ in range(4))
    def add_second(self, m): self.second = np.maximum(self.second, m); self.accent *= 1 - m
    def add_accent(self, m): self.accent = np.maximum(self.accent, m); self.second *= 1 - m
    def fold(self, points, width, depth):
        """한쪽은 가파르고 한쪽은 완만한 천 주름. 양 끝으로 갈수록 사라진다."""
        p = np.array(curve(points)); a, b = p[0], p[-1]; area = near(p, width * 4); x, y = X[area], Y[area]; d = distance(p, area)
        along = np.clip(((x - a[0]) * (b - a)[0] + (y - a[1]) * (b - a)[1]) / ((b - a) @ (b - a)), 0, 1)
        side = np.sign((x - a[0]) * (b - a)[1] - (y - a[1]) * (b - a)[0])
        self.height[area] += depth * np.exp(-(d / np.where(side > 0, width, width * 1.9)) ** 2) * np.sin(np.pi * np.clip(along, .02, .98)) ** .7
    def save(self, name, strength):
        h = nd.gaussian_filter(self.height, 1.6)
        gy, gx = np.gradient(h); n = np.stack([-gx * strength, gy * strength, np.ones((N, N))], 2); n /= np.linalg.norm(n, axis=2, keepdims=True)
        hollow = np.clip((nd.gaussian_filter(h, 14) - h) * .5, 0, .35)
        put = lambda file, x: Image.fromarray((np.clip(x, 0, 1) * 255 + .5).astype('u1')).save(OUT + file + '.png')
        put(name, np.stack([self.second, self.accent, np.clip(self.dark + hollow, 0, 1)], 2)); put(name + 'Folds', n * .5 + .5)

# ---- 상의 ----
shirt = Piece()
FRONT, BACK, SLEEVES = 252, 774, (254, 726)
# 밑단에서 위로 흩어지는 각진 조각 무늬. 바탕색을 조금 어둡게만 한다.
cell = 46; shard = np.zeros((N, N))
for turn, weight in ((.52, .6), (-.52, .4)):
    u, v = X * np.cos(turn) + Y * np.sin(turn), -X * np.sin(turn) + Y * np.cos(turn); r = np.random.default_rng(3).random((64, 64))
    shard += weight * r[(np.floor(u / cell).astype(int)) % 64, (np.floor(v / (cell * 1.9)).astype(int)) % 64]
shirt.dark = .42 * shard * ss(560, 980, Y)
for centre in (FRONT, BACK):
    back = centre == BACK
    neck, top = (84, 262) if back else (92, 262)
    # 어깨를 감싸는 보조색 요크와 그 경계의 강조선
    edge = [(neck, top - 14), (neck + 22, 330), (neck + 72, 392), (262, 440)]
    for side in (1, -1):
        line = [(centre + side * x, y) for x, y in edge]
        shirt.add_second(shape(curve(line) + [(centre + side * 262, 200), (centre + side * neck, 200)]))
        # 옆구리: 겨드랑이에서 좁게 시작해 밑단에서 넓어진다
        flank = [(centre + side * x, y) for x, y in ((206, 440), (196, 560), (204, 700), (182, 850), (146, 1000))]
        shirt.add_second(shape(curve(flank) + [(centre + side * 262, 1000), (centre + side * 262, 430)]))
        shirt.add_accent(stroke(flank, 7) * ss(436, 470, Y)); shirt.add_accent(stroke(line, 8))
# 가슴을 가로지르는 꺾쇠 두 줄(앞면만)
for low, thick, tone in ((566, 40, 1.), (626, 16, 1.)):
    band = shape([(FRONT - 200, low - 74), (FRONT, low), (FRONT + 200, low - 74), (FRONT + 200, low - 74 + thick), (FRONT, low + thick), (FRONT - 200, low - 74 + thick)])
    inside = (X > 0) * (abs(X - FRONT) < np.interp(Y, [430, 560, 700], [205, 192, 200]))
    shirt.add_second(band * inside * (1 - shirt.accent) * tone)
# 가슴 문장: 방패 안의 번개
crest = [(300, 428), (330, 418), (360, 428), (358, 468), (330, 496), (302, 468)]
shirt.add_accent(shape(crest)); inner = [(330 + (x - 330) * .82, 456 + (y - 456) * .82) for x, y in crest]
shirt.add_second(shape(inner)); shirt.add_accent(shape([(338, 430), (318, 460), (329, 460), (322, 484), (344, 452), (332, 452)]))
# 등번호 7
seven = [(714, 452), (842, 452), (842, 500), (776, 706), (722, 706), (786, 500), (714, 500)]
grown = nd.gaussian_filter(nd.binary_dilation(shape(seven) > .5, iterations=9).astype(float), 1)
shirt.add_second(grown); shirt.add_accent(shape(seven))
# 소매: 끝단과 바깥 줄
for centre in SLEEVES:
    shirt.add_second((Y < 250) * (abs(X - centre) < 236) * ss(188, 189.5, Y + 13 * ((X - centre) / 200) ** 2 * -1 + 8))
    shirt.add_accent((Y < 250) * (abs(X - centre) < 236) * (abs(Y - 13 * ((X - centre) / 200) ** 2 + 8 - 181) < 3.5))
    for side in (1, -1): shirt.add_second(shape([(centre + side * 26, 0), (centre + side * 44, 0), (centre + side * 30, 186), (centre + side * 16, 186)]))
    shirt.height += .55 * ss(2.5, 0, abs(Y - 206)) * (Y < 250)
# 목 띠는 보조색
shirt.add_second(((X > 497) & (X < 530) & (Y > 520) & (Y < 990)).astype(float))
# 밑단 두 줄 봉제
shirt.height -= .5 * ss(2.2, 0, abs(Y - (955 + 14 * (1 - abs(X - FRONT) / 240)))) * (X < 496)
shirt.height -= .5 * ss(2.2, 0, abs(Y - (965 - 22 * (1 - abs(X - BACK) / 240)))) * (X > 532)
for centre in (FRONT, BACK):
    for side in (1, -1):
        at = lambda *p: [(centre + side * x, y) for x, y in p]
        # 겨드랑이에서 가슴 아래로 당겨지는 주름
        for k in range(5):
            y = 506 + k * 26 + rng.uniform(-6, 6); reach = rng.uniform(80, 170)
            shirt.fold(at((226, y), (226 - reach * .5, y + 20 + k * 9), (226 - reach, y + 52 + k * 16)), rng.uniform(6, 10), rng.uniform(3, 5.5) * (1 - .12 * k))
        # 허리로 늘어지는 긴 주름
        for k in range(4):
            x = 38 + k * 50 + rng.uniform(-14, 14); y = rng.uniform(590, 690)
            shirt.fold(at((x, y), (x + rng.uniform(-18, 26), y + 130), (x + rng.uniform(-8, 40), min(y + rng.uniform(220, 330), 950))), rng.uniform(9, 16), rng.uniform(2.6, 5))
        # 밑단 위에 접히는 주름
        for k in range(4):
            y = 800 + k * 38 + rng.uniform(-10, 10)
            shirt.fold(at((214, y - 16), (120, y + rng.uniform(8, 26)), (rng.uniform(10, 60), y + rng.uniform(-4, 20))), rng.uniform(7, 12), rng.uniform(2.4, 4.6))
        shirt.fold(at((150, 300), (120, 380), (150, 460)), 13, 3)
for centre in SLEEVES:
    for k in range(9):
        x = centre + rng.uniform(-180, 180); y = rng.uniform(70, 120)
        shirt.fold([(x, y), (x + rng.uniform(-30, 30), y + 45), (x + rng.uniform(-60, 60), y + 95)], rng.uniform(7, 12), rng.uniform(2.5, 5))
shirt.height += .5 * noise(26) + .16 * noise(9)
shirt.save('KitShirt', .55)

# ---- 하의 ----
shorts = Piece()
legs = ((122, 480, 240, 588, 1, -1), (516, 908, 240, 588, -1, 1), (90, 485, 660, 1006, 1, -1), (514, 925, 660, 1006, -1, 1))
for x0, x1, y0, y1, outer, _ in legs:
    out = x0 if outer > 0 else x1; box = (X > x0 - 12) & (X < x1 + 12) & (Y > y0 - 44) & (Y < y1 + 12); u = (X - out) * outer
    panel = np.interp(Y, [y0, y0 + 190, y1], [26, 38, 104])
    shorts.add_second(ss(1, -1, u - panel) * box); shorts.add_accent(ss(4.2, 3, abs(u - panel - 5)) * box)
    shorts.add_accent((abs(Y - (y1 - 13)) < 3) * box * (u > panel)); shorts.height -= .5 * ss(2.2, 0, abs(Y - (y1 - 22))) * box
    for k in range(8):
        a = rng.uniform(40, 330); top = y0 + rng.uniform(0, 60)
        shorts.fold([(out + outer * a, top), (out + outer * (a + rng.uniform(-30, 24)), top + 130), (out + outer * (a + rng.uniform(-50, 40)), top + rng.uniform(220, 310))], rng.uniform(8, 15), rng.uniform(2.5, 5.5))
    for k in range(4):
        y = y0 + 170 + k * 30
        shorts.fold([(out + outer * 350, y), (out + outer * 240, y + 18), (out + outer * rng.uniform(120, 170), y + 60)], rng.uniform(7, 11), rng.uniform(3, 5.5))
waist = (Y < 196) & (X > 205) & (X < 830); shorts.height += waist * .5 * np.sin(X * 1.1)
shorts.height += .5 * noise(26) + .16 * noise(9)
shorts.save('KitShorts', .55)

# ---- 양말 ----
socks = Piece()
socks.height = .55 * np.sin(X * 2 * np.pi / 7.2) * (Y > 34)
socks.add_second((Y < 64).astype(float)); socks.add_accent(((Y > 64) & (Y < 71)).astype(float))
for k, thick in ((92, 16), (118, 7)): socks.add_accent(((Y > k) & (Y < k + thick)).astype(float))
socks.add_second(ss(596, 600, Y))
socks.dark = .25 * ss(480, 600, Y) * (Y < 650)
for k in range(26):
    x, y = rng.uniform(30, 990), rng.uniform(470, 610); socks.fold([(x - 60, y), (x, y + rng.uniform(-10, 14)), (x + 60, y + rng.uniform(-12, 12))], rng.uniform(5, 8), rng.uniform(2, 4))
socks.save('KitSocks', .6)
