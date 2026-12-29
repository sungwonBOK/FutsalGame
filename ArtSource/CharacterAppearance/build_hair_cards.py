"""머리카락 카드에 붙이는 가닥 텍스처 두 장(직모, 곱슬)을 만든다.

가로 8칸으로 나뉘며 0번 칸은 빈틈없이 꽉 차 있어 두피를 가리는 속머리에 쓴다. 위(v=1)가 머리끝이다.
r 가닥마다 다른 밝기, g 가닥 사이 깊이, a 투명도. 사용: python build_hair_cards.py <AfricanFootballPlayer 폴더>
"""
import sys, numpy as np
from PIL import Image
from scipy import ndimage as nd
OUT = sys.argv[1] + '/Appearance/Textures/'
N, COLUMNS = 1024, 8
W = N // COLUMNS
SCALE = 2   # 크게 그린 뒤 줄여 가장자리를 부드럽게 한다

def column(rng, index, curly):
    """가닥을 뒤에서 앞으로 겹쳐 그린다."""
    h, w = N * SCALE, W * SCALE; shade = np.zeros((h, w)); depth = np.zeros((h, w)); alpha = np.zeros((h, w))
    count = [90, 62, 54, 48, 42, 34, 24, 12][index]; v = np.arange(h) / h; X = np.arange(w)
    for s in range(count):
        level = s / count; start = rng.uniform(.10, .90) * w
        reach = 1.2 if index == 0 else rng.uniform(.55, 1.0) if s < count * .6 else rng.uniform(.75, 1.0)
        thick = rng.uniform(1.6, 3.4) * (1.6 if index == 0 else 1)
        if curly: path = start + rng.uniform(5, 15) * np.sin(v * rng.uniform(26, 52) + rng.uniform(0, 7)) * np.minimum(1, v * 6) + rng.normal(0, 8) * v
        else: path = start + rng.normal(0, 13) * v ** 1.5 + rng.uniform(0, 3.5) * np.sin(v * rng.uniform(3, 9) + rng.uniform(0, 7))
        path = w / 2 + (path - w / 2) * (1 - .35 * v * (index > 0))
        half = thick * np.clip((reach - v) / .30, 0, 1) ** .7
        cover = np.clip(half[:, None] + .7 - abs(X[None] - path[:, None]), 0, 1)
        round_ = 1 - .35 * np.clip(abs(X[None] - path[:, None]) / (half[:, None] + .5), 0, 1) ** 2
        tone = rng.uniform(.55, 1.0) * round_
        shade = shade * (1 - cover) + tone * cover; depth = depth * (1 - cover) + (.35 + .65 * level) * cover; alpha = np.maximum(alpha, cover)
    if index == 0:
        near = nd.distance_transform_edt(alpha < .5, return_distances=False, return_indices=True)
        shade, depth = shade[near[0], near[1]], np.where(alpha < .5, .3, depth); alpha[:] = 1
    else:
        near = nd.distance_transform_edt(alpha < .5, return_distances=False, return_indices=True); shade, depth = shade[near[0], near[1]], depth[near[0], near[1]]
    return np.stack([shade, depth, shade, alpha], 2)

for name, curly in (('HairStrands', False), ('HairCurls', True)):
    rng = np.random.default_rng(5)
    x = np.hstack([column(rng, i, curly) for i in range(COLUMNS)])[::-1]
    x = x.reshape(N, SCALE, N, SCALE, 4).mean((1, 3))
    Image.fromarray((np.clip(x, 0, 1) * 255 + .5).astype('u1'), 'RGBA').save(OUT + name + '.png')
