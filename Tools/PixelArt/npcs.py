# 사람 NPC(행인, 펍 손님) 픽셀아트: 캐릭터마다 완성된 색 그림 한 장 (게임에서 색을 곱하지 않는다).
# 한 장 = 32x32 칸이 가로 5칸(대기, 걷기 1~4) x 세로 3줄(정면, 뒷모습, 옆-오른쪽) = 160x96, 16 PPU, 발은 맨 아래에서 2px 위(줄 29).
#
# 만드는 법 (사용자가 정함: 미형의 서부 농장 사람들, 라쿤과 같은 픽셀 밀도·화풍):
# 1. 캐릭터 디자인은 SpriteCook으로 뽑은 정면·뒷모습·옆모습 시안(npcs/concepts/*_turn.png)이다.
#    SpriteCook은 크기 지정을 따르지 않고 40~240px로 그리므로, 시안을 비율 그대로(가로를 늘리지 않는다) 키 26~30px로 줄인다.
#    칸마다 가장 많은 시안 색을 골라(평균을 내지 않는다) 경계와 짙은 선을 또렷하게 남기고 튀는 점을 지운다.
# 2. 줄인 그림 위에 손으로 그린 덧칠(npcs/art/*.txt)을 얹는다. 얼굴(1px 눈동자, 머리색 눈썹, 코 그늘, 작은 입),
#    머리카락 결, 옷 등 이 크기에서 뭉개지는 곳은 모두 손으로 다시 그린다.
# 3. 외곽선은 실루엣 가장자리에만 1px이고 부위 색의 약 60% 밝기다 (라쿤처럼 연하게, 검정이 아니다).
# 4. 걷기 칸은 라쿤 걷기처럼 만든다: 정면·뒷모습은 1·3칸에서 몸이 1px 내려가고 뒷발 뒤꿈치를 든다.
#    옆모습은 엉덩이에서 발목까지 비스듬히 벌린 보폭(1·3칸, 몸 1px 내려감), 지나가는 다리의 무릎 굽힘(2·4칸),
#    팔은 같은 쪽 다리와 반대로 흔든다. 옆 다리와 팔은 관절 자리로 새로 그린다 (색은 그 캐릭터의 바지·장화·소매에서 뽑는다).
#
# 덧칠 파일 형식:
#   palette:            글자 R G B (덧칠에서 쓸 색)
#   front: / back: / side:
#     clear| 0-29       이 줄들은 줄인 그림을 지우고 덧칠만 쓴다
#     shift| 1          다 칠한 뒤 가로로 옮긴다 (몸 중심을 x 15.5에 맞출 때)
#     12| 5:abc 13:de   12번 줄, 칸 5(=x 9)부터 a,b,c를 칠한다. '.'은 지우기, ','는 그대로 두기. 칸 = x - 4
#
# 실행 (Pillow, numpy 필요):  python Tools/PixelArt/npcs.py
#   → Assets/Sprites/Characters/People/Npc_<이름>.png, Npc_<이름>_shape.png(빛 받기용 실루엣)와 미리보기(npcs_preview.png)
#   python Tools/PixelArt/npcs.py --preview  → 미리보기만 만든다
import colorsys, os, sys
from collections import Counter
import numpy as np
from PIL import Image, ImageEnhance

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
CONCEPTS = os.path.join(HERE, 'npcs', 'concepts')
ART = os.path.join(HERE, 'npcs', 'art')
OUT_DIR = os.path.join(ROOT, 'Assets', 'Sprites', 'Characters', 'People')
RACCOON = os.path.join(ROOT, 'Assets', 'Sprites', 'Characters', '_Pose_Racoon_idle.png')
FOOT = 29
VIEWS = ['front', 'back', 'side']

# 이름: (시안 파일, 키 px (모자 포함), 가로 배율, 시안 보정(채도, 대비))
CHARS = {
    'cowboy':   ('cowboy', 30, 1.0, (1.0, 1.0)),    # 잘생긴 젊은 카우보이
    'farmgirl': ('girl', 28, 1.0, (1.0, 1.0)),       # 금발 땋은 머리 농장 아가씨
    'beauty':   ('woman', 28, 1.0, (1.0, 1.0)),     # 흑발 웨이브 미인 (블라우스 + 코르셋)
    'jacket':   ('man', 29, 1.0, (1.0, 1.0)),        # 가죽 재킷 청년
    'grandpa':  ('grandpa', 29, 1.0, (1.0, 1.08)),   # 밀짚모자 농부 할아버지
    'grandma':  ('grandma', 26, 1.0, (1.1, 1.35)),   # 은발 올림머리 할머니 (몸은 전부 손그림)
    'rancher':  ('rancher', 30, 1.0, (1.0, 1.08)),   # 콧수염 목장 아저씨
    'cowgirl':  ('cowgirl', 29, 1.0, (1.0, 1.0)),    # 붉은 머리 카우걸
    'rodeo':    ('rodeo', 29, 1.0, (1.0, 1.0)),      # 갈색 포니테일 로데오 걸 (검은 모자, 체크 셔츠, 데님 반바지)
    'platinum': ('platinum', 30, 1.0, (1.0, 1.0)),   # 백금발 웨스턴 걸 (흰 모자, 술 장식 재킷, 나팔 청바지)
    'gunslinger': ('gunslinger', 30, 1.0, (1.0, 1.0)),  # 더스터 코트 건슬링어
}

# 걷기 정보: hip=정면·뒷모습에서 몸이 내려갈 때 기준 줄(치마는 치마 끝), hip_side=옆 다리 시작 줄,
# arm=옆모습 가까운 팔 (x0, x1, 어깨 줄, 손 아래 줄), hem_side=옆 치마 끝 줄, leg_w=옆 다리 굵기,
# boot_extra=긴 장화가 발목 위로 올라오는 줄 수, bare_legs=맨다리(반바지)라 다리 색을 피부에서 뽑는다
WALK = {
    'cowboy':   dict(hip=21, hip_side=21, arm=(11, 13, 13, 21)),
    'farmgirl': dict(hip=26, hip_side=26, arm=(15, 17, 12, 20), hem_side=26),
    'beauty':   dict(hip=27, hip_side=27, arm=(15, 17, 12, 20), hem_side=27),
    'jacket':   dict(hip=21, hip_side=20, arm=(14, 16, 12, 20)),
    'grandpa':  dict(hip=22, hip_side=22, arm=(12, 14, 13, 22), leg_w=4),
    'grandma':  dict(hip=27, hip_side=27, arm=(13, 15, 14, 20), hem_side=27),
    'rancher':  dict(hip=21, hip_side=21, arm=(13, 15, 12, 21), leg_w=4),
    'cowgirl':  dict(hip=20, hip_side=20, arm=(15, 17, 14, 20), boot_extra=2),
    'rodeo':    dict(hip=21, hip_side=21, arm=(15, 17, 13, 20), boot_extra=2, bare_legs=True),
    'platinum': dict(hip=20, hip_side=20, arm=(15, 17, 13, 20)),
    'gunslinger': dict(hip=26, hip_side=26, arm=(14, 16, 12, 21), hem_side=26),
}


def lum(c):
    return 0.3 * c[0] + 0.59 * c[1] + 0.11 * c[2]


# ---------- 1. 시안 줄이기 ----------

def figures(path):
    # 시안 한 장에서 빈 세로줄로 나뉜 인물(정면, 뒷모습, 옆) 셋을 잘라 낸다
    a = np.array(Image.open(path).convert('RGBA'))
    on = (a[:, :, 3] > 0).any(0)
    segs, start = [], None
    for x, v in enumerate(list(on) + [False]):
        if v and start is None:
            start = x
        elif not v and start is not None:
            if x - start >= 3:
                segs.append((start, x))
            start = None
    out = []
    for s, e in segs:
        rows = np.where((a[:, s:e, 3] > 0).any(1))[0]
        out.append(Image.fromarray(a[rows[0]:rows[-1] + 1, s:e]))
    return out


def enhance(img, sat, con):
    alpha = img.split()[3]
    rgb = ImageEnhance.Contrast(ImageEnhance.Color(img.convert('RGB')).enhance(sat)).enhance(con)
    out = rgb.convert('RGBA')
    out.putalpha(alpha)
    return out


def joint_palette(figs, n=24):
    # 세 모습이 같은 색을 쓰도록 함께 색을 고른다
    px = np.concatenate([np.array(f)[np.array(f)[:, :, 3] > 0][:, :3] for f in figs])
    strip = Image.fromarray(px.reshape(1, -1, 3).astype(np.uint8))
    q = strip.quantize(colors=n, method=Image.Quantize.MEDIANCUT)
    p = q.getpalette()[:n * 3]
    return np.array([p[i:i + 3] for i in range(0, len(p), 3)], float)


def reduce(fig, h, wscale, pal, thr=0.45, dark_weight=1.6):
    # 칸마다 그 안의 원본 픽셀에서 가장 많은 팔레트 색을 고른다 (평균을 내면 경계가 번져 흐릿해진다).
    # 짙은 색(선)은 가중치를 주어 1px 선이 사라지지 않게 한다
    a = np.array(fig).astype(float)
    H, W = a.shape[:2]
    w = max(4, round(W * h / H * wscale))
    rgb = a[:, :, :3].reshape(-1, 3)
    idx = np.argmin(((rgb[:, None, :] - pal[None]) ** 2).sum(2), 1).reshape(H, W)
    solid = a[:, :, 3] > 127
    weight = np.where(pal @ np.array([0.3, 0.59, 0.11]) < 70, dark_weight, 1.0)
    out = np.zeros((h, w, 4), np.uint8)
    for y in range(h):
        y0 = int(y * H / h); y1 = max(y0 + 1, int((y + 1) * H / h))
        for x in range(w):
            x0 = int(x * W / w); x1 = max(x0 + 1, int((x + 1) * W / w))
            m = solid[y0:y1, x0:x1]
            if m.mean() < thr:
                continue
            cnt = np.bincount(idx[y0:y1, x0:x1][m], minlength=len(pal)) * weight
            out[y, x, :3] = pal[np.argmax(cnt)]
            out[y, x, 3] = 255
    return out


def denoise(a):
    # 네 이웃 모두와 다른 외톨이 점을 이웃 색으로 바꾼다
    h, w = a.shape[:2]
    out = a.copy()
    for y in range(h):
        for x in range(w):
            if a[y, x, 3] == 0:
                continue
            nb = [tuple(a[y + dy, x + dx, :3]) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))
                  if 0 <= x + dx < w and 0 <= y + dy < h and a[y + dy, x + dx, 3]]
            c = tuple(a[y, x, :3])
            if len(nb) == 4 and c not in nb:
                best = max(set(nb), key=nb.count)
                if nb.count(best) >= 3:
                    out[y, x, :3] = best
    return out


def place(a):
    # 32x32 칸 가운데, 발이 줄 29에 오게 놓는다
    cell = np.zeros((32, 32, 4), np.uint8)
    h, w = a.shape[:2]
    x0 = 16 - w // 2 if w % 2 == 0 else 16 - (w + 1) // 2
    y0 = FOOT + 1 - h
    for y in range(h):
        for x in range(w):
            if a[y, x, 3] and 0 <= y + y0 < 32 and 0 <= x + x0 < 32:
                cell[y + y0, x + x0] = a[y, x]
    return cell


def darken(c, f=0.6):
    h, s, v = colorsys.rgb_to_hsv(*[x / 255 for x in c])
    r, g, b = colorsys.hsv_to_rgb(h, min(1, s + 0.08), v * f)
    return (round(r * 255), round(g * 255), round(b * 255))


def outline(a):
    # 실루엣 가장자리 픽셀만 부위 색의 짙은 색으로 (이미 어두운 픽셀은 그대로)
    h, w = a.shape[:2]
    out = a.copy()
    for y in range(h):
        for x in range(w):
            if a[y, x, 3] == 0:
                continue
            edge = any(not (0 <= x + dx < w and 0 <= y + dy < h) or a[y + dy, x + dx, 3] == 0
                       for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
            c = tuple(int(v) for v in a[y, x, :3])
            if edge and lum(c) > 60:
                out[y, x, :3] = darken(c)
    return out


_base = {}


def base(name):
    if name not in _base:
        src, h, ws, (sat, con) = CHARS[name]
        figs = [enhance(f, sat, con) for f in figures(os.path.join(CONCEPTS, src + '_turn.png'))]
        pal = joint_palette(figs)
        _base[name] = {v: place(denoise(reduce(f, h, ws, pal))) for v, f in zip(VIEWS, figs)}
    return _base[name]


# ---------- 2. 손그림 덧칠 ----------

def parse(path):
    pal, views, cur = {}, {}, None
    for raw in open(path, encoding='utf-8'):
        line = raw.split('#')[0].rstrip()
        if not line.strip():
            continue
        if not line.startswith(' ') and line.endswith(':'):
            cur = line[:-1]
            if cur != 'palette':
                views[cur] = {'clear': [], 'rows': [], 'shift': 0}
            continue
        if cur == 'palette':
            p = line.split()
            pal[p[0]] = tuple(int(v) for v in p[1:4])
            continue
        y, rest = line.strip().split('|', 1)
        if y.strip() == 'shift':
            views[cur]['shift'] = int(rest)
            continue
        if y.strip() == 'clear':
            a, b = rest.strip().split('-')
            views[cur]['clear'].append((int(a), int(b)))
            continue
        for s in rest.split():
            x, chars = s.split(':', 1)
            views[cur]['rows'].append((int(y), int(x), chars))
    return pal, views


def idle(name, view):
    a = base(name)[view].copy()
    path = os.path.join(ART, name + '.txt')
    if os.path.exists(path):
        pal, views = parse(path)
        v = views.get(view)
        if v:
            for y0, y1 in v['clear']:
                a[y0:y1 + 1] = 0
            for y, x0, chars in v['rows']:
                for i, ch in enumerate(chars):
                    x = x0 + i + 4
                    if ch == ',':
                        continue
                    if ch == '.':
                        a[y, x] = 0
                    else:
                        a[y, x, :3] = pal[ch]
                        a[y, x, 3] = 255
            if v['shift']:
                a = np.roll(a, v['shift'], axis=1)
    return a


# ---------- 3. 걷기 칸 ----------

def bob(a, hip):
    # hip 줄까지 1px 내린다 (그 아래 다리·발은 그대로라 다리가 1줄 짧아 보인다)
    b = a.copy()
    b[1:hip + 1] = a[0:hip]
    b[0] = 0
    return b


def lift_foot(a, left, rows=4):
    # 한쪽 발(왼쪽 = x 16 미만)을 1px 든다
    b = a.copy()
    xs = slice(0, 16) if left else slice(16, 32)
    seg = a[FOOT - rows + 1:FOOT + 1, xs].copy()
    b[FOOT - rows + 1:FOOT + 1, xs] = 0
    keep = b[FOOT - rows:FOOT, xs]
    m = seg[:, :, 3] > 0
    keep[m] = seg[m]
    b[FOOT - rows:FOOT, xs] = keep
    return b


def front_frames(a, hip):
    return [a] + [lift_foot(bob(a, hip), left=(f == 1)) if f in (1, 3) else a.copy() for f in range(1, 5)]


def colours(a, y0, y1, x0=0, x1=31, n=3, skip=None):
    # 영역에서 가장 많이 쓴 색 n개 (어두운 것부터)
    cnt = Counter()
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            if a[y, x, 3]:
                c = tuple(int(v) for v in a[y, x, :3])
                if not (skip and skip(c)):
                    cnt[c] += 1
    top = [c for c, _ in cnt.most_common(n)]
    while len(top) < n:
        top.append(top[-1] if top else (0, 0, 0))
    return sorted(top, key=lum)


def mul(c, f):
    return tuple(max(0, min(255, int(v * f))) for v in c)


def is_skin(c):
    # 살색: 빨강이 가장 크고 초록이 빨강의 55% 이상 (빨간 옷은 초록이 낮아 걸리지 않는다)
    return c[0] > 150 and c[0] > c[1] + 25 and c[1] > c[2] and c[1] > c[0] * 0.55


def is_dark(c):
    return lum(c) < 38


def put(a, x, y, c):
    if 0 <= x < 32 and 0 <= y < 32:
        a[y, x, :3] = c
        a[y, x, 3] = 255


def draw_leg(a, hx, hy, knee, ankle, lift, pants, boots, heel=False, w=3, boot_extra=0):
    # 엉덩이(hx, hy) → 무릎 → 발목을 잇는 다리와 장화(발목 아래 3줄, 밑창이 줄 29).
    # knee/ankle은 엉덩이 기준 가로 이동, heel은 뒤꿈치 들기, boot_extra는 긴 장화가 발목 위로 올라오는 줄 수
    ay = FOOT - 3 - lift
    ky = (hy + ay) // 2
    for y in range(hy, ay + 1):
        if y <= ky:
            x = hx + knee * (y - hy) / max(1, ky - hy)
        else:
            x = hx + knee + (ankle - knee) * (y - ky) / max(1, ay - ky)
        x = int(round(x))
        c = boots if y > ay - boot_extra else pants
        put(a, x - 1, y, c[2]); put(a, x, y, c[1]); put(a, x + 1, y, c[0])
        if w >= 4 and y < ay - 1:
            put(a, x + 1, y, pants[1]); put(a, x + 2, y, pants[0])
    x = hx + ankle
    dk, bs, lt = boots
    if heel:
        put(a, x - 1, ay + 1, lt); put(a, x, ay + 1, bs); put(a, x + 1, ay + 1, dk)
        put(a, x, ay + 2, bs); put(a, x + 1, ay + 2, bs); put(a, x + 2, ay + 2, dk)
        put(a, x + 1, ay + 3, dk); put(a, x + 2, ay + 3, dk)
    else:
        put(a, x - 1, ay + 1, lt); put(a, x, ay + 1, bs); put(a, x + 1, ay + 1, dk)
        put(a, x - 1, ay + 2, lt); put(a, x, ay + 2, bs); put(a, x + 1, ay + 2, bs); put(a, x + 2, ay + 2, dk)
        for i in range(5):
            put(a, x - 1 + i, ay + 3, dk)


def draw_skirt_foot(a, x, lift, heel, bt):
    # 치마 아래로 보이는 장화
    for y in range(FOOT - 2, FOOT - 1 - lift):
        put(a, x - 1, y, bt[2]); put(a, x, y, bt[1]); put(a, x + 1, y, bt[0])
    if heel:
        put(a, x, FOOT - 1, bt[1]); put(a, x + 1, FOOT - 1, bt[1]); put(a, x + 1, FOOT, bt[0]); put(a, x + 2, FOOT, bt[0])
    else:
        put(a, x - 1, FOOT - 1 - lift, bt[2]); put(a, x, FOOT - 1 - lift, bt[1])
        put(a, x + 1, FOOT - 1 - lift, bt[1]); put(a, x + 2, FOOT - 1 - lift, bt[0])
        for i in range(4):
            put(a, x - 1 + i, FOOT - lift, bt[0])


def draw_arm(a, sx, sy, hand_dx, hy, sleeve, skin):
    # 어깨(sx, sy)에서 손(가로 hand_dx, 줄 hy)까지 3px 팔: 소매(밝음·보통·짙음), 소맷부리, 손 2줄
    n = hy - sy
    for r in range(n + 1):
        y = sy + r
        x = int(round(sx + hand_dx * r / max(1, n)))
        if r >= n - 1:
            put(a, x - 1, y, skin[1]); put(a, x, y, skin[1]); put(a, x + 1, y, skin[0])
        elif r == n - 2:
            put(a, x - 1, y, sleeve[2]); put(a, x, y, sleeve[2]); put(a, x + 1, y, sleeve[1])
        else:
            put(a, x - 1, y, sleeve[2]); put(a, x, y, sleeve[1]); put(a, x + 1, y, sleeve[0])


# 칸: (가까운 다리 knee, ankle, lift, heel), (먼 다리 ...), 팔 흔들기(앞 +), 몸 내려감
STRIDE = {
    1: ((1, 3, 0, False), (-1, -3, 0, True), -2, 1),
    2: ((0, 0, 0, False), (1, -1, 2, False), 0, 0),
    3: ((-1, -3, 0, True), (1, 3, 0, False), 2, 1),
    4: ((1, -1, 2, False), (0, 0, 0, False), 0, 0),
}


def side_frames(a, m):
    hip = m['hip_side']
    ax0, ax1, ay0, ay1 = m['arm']
    skirt = m.get('hem_side')
    ys = range(FOOT - 1, FOOT + 1) if skirt else range(hip + 1, FOOT - 2)
    xs = [x for y in ys for x in range(32) if a[y, x, 3]]
    hx = int(round(sum(xs) / len(xs))) if xs else 15
    tall = m.get('boot_extra', 0)
    pants = None if skirt else colours(a, hip + 1, FOOT - 3 - tall, skip=lambda c: (is_skin(c) and not m.get('bare_legs')) or is_dark(c))
    boots = colours(a, FOOT - 2, FOOT, skip=is_dark)
    sleeve = colours(a, ay0, ay1 - 3, ax0, ax1, skip=lambda c: is_skin(c) or is_dark(c))
    skin = colours(a, ay0, ay1 + 1, ax0, ax1, n=2, skip=lambda c: not is_skin(c))
    # 바탕: 다리와 가까운 팔을 지운 몸 (팔 자리는 그 줄 몸통에서 가장 많은 색으로 메운다)
    body = a.copy()
    cut = (skirt + 1) if skirt else hip + 1
    body[cut:] = 0
    for y in range(ay0, min(ay1, cut - 1) + 1):
        row = [tuple(int(v) for v in a[y, x, :3]) for x in range(32)
               if a[y, x, 3] and not (ax0 <= x <= ax1) and not is_dark(tuple(int(v) for v in a[y, x, :3]))]
        for x in range(ax0, ax1 + 1):
            if row and a[y, ax0 - 1, 3] and a[y, ax1 + 1, 3]:
                body[y, x, :3] = Counter(row).most_common(1)[0][0]
                body[y, x, 3] = 255
            else:
                body[y, x] = 0
    frames = [a.copy()]
    for f in range(1, 5):
        (nk, na, nl, nh), (fk, fa, fl, fh), swing, down = STRIDE[f]
        out = np.zeros_like(a)
        if skirt:
            for (an, l, h), dim in (((fa, fl, fh), 0.75), ((na, nl, nh), 1.0)):
                draw_skirt_foot(out, hx + an, l, h, tuple(mul(c, dim) for c in boots))
            b = bob(body, skirt) if down else body.copy()
            sh = {1: 1, 3: -1}.get(f, 0)   # 치마 끝을 걸음에 맞춰 살짝 흔든다
            if sh:
                for y in range(skirt - 1, skirt + 1 + down):
                    b[y] = np.roll(b[y], sh, axis=0)
        else:
            w = m.get('leg_w', 3)
            draw_leg(out, hx - 1, hip + down, fk, fa, fl, tuple(mul(c, 0.72) for c in pants),
                     tuple(mul(c, 0.72) for c in boots), heel=fh, w=w, boot_extra=tall)
            draw_leg(out, hx, hip + down, nk, na, nl, pants, boots, heel=nh, w=w, boot_extra=tall)
            b = bob(body, hip) if down else body
        mk = b[:, :, 3] > 0
        out[mk] = b[mk]
        draw_arm(out, (ax0 + ax1) // 2, ay0 + down, swing, ay1 + down, sleeve, skin)
        frames.append(out)
    return frames


def sheet(name):
    m = WALK[name]
    rows = []
    for v in VIEWS:
        a = idle(name, v)
        fr = side_frames(a, m) if v == 'side' else front_frames(a, m['hip'])
        rows.append([outline(f) for f in fr])
    img = Image.new('RGBA', (160, 96), (0, 0, 0, 0))
    for r, row in enumerate(rows):
        for c, f in enumerate(row):
            img.alpha_composite(Image.fromarray(f), (c * 32, r * 32))
    return img


def shape(img):
    # 빛 받기용 실루엣 (흰색)
    a = np.array(img)
    out = np.zeros_like(a)
    out[a[:, :, 3] > 0] = (255, 255, 255, 255)
    return Image.fromarray(out)


def preview(sheets, path, zoom=4):
    # 캐릭터마다 한 줄: 15칸 + 라쿤
    rac = Image.open(RACCOON).convert('RGBA')
    W, H = 15 * 32 + 40, 32 * len(sheets)
    out = Image.new('RGBA', (W, H), (110, 140, 80, 255))
    for i, s in enumerate(sheets):
        for r in range(3):
            for c in range(5):
                out.alpha_composite(s.crop((c * 32, r * 32, c * 32 + 32, r * 32 + 32)), ((r * 5 + c) * 32, i * 32))
        out.alpha_composite(rac, (15 * 32 + 6, i * 32))
    out.resize((W * zoom, H * zoom), Image.NEAREST).save(path)


def main():
    only_preview = '--preview' in sys.argv
    sheets = []
    for name in CHARS:
        s = sheet(name)
        sheets.append(s)
        if not only_preview:
            s.save(os.path.join(OUT_DIR, f'Npc_{name}.png'))
            shape(s).save(os.path.join(OUT_DIR, f'Npc_{name}_shape.png'))
    preview(sheets, os.path.join(HERE, 'npcs_preview.png'))
    print('done' + (' (preview only)' if only_preview else f' → {OUT_DIR}'))


if __name__ == '__main__':
    main()
