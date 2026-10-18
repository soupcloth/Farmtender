# 사람 행인 픽셀아트: 32x32 칸, 16 PPU, 발은 맨 아래에서 2px 위(줄 29). 빛은 왼쪽 위.
# 층(피부, 머리, 상의, 하의, 신발)마다 그려 게임에서 색을 곱해 칠한다. 모양(shape)은 전체 실루엣 (전조등 빛 받기용).
# face는 색을 곱하지 않는 얼굴 덧그림(눈, 속눈썹, 입술)이다.
# 그림 한 장 = 가로 5칸(대기, 걷기 1~4) x 세로 3줄(정면, 뒷모습, 옆-오른쪽) = 160x96
#
# 그리는 법 (사용자가 정함: 스타듀밸리·데이브 더 다이버 풍의 현실적인 비율과 미형, 귀여운 큰 머리는 쓰지 않는다):
# - 키 29px, 머리는 머리카락 포함 9줄(몸의 약 1/3.5), 어깨 폭 10~12px. 남자는 어깨가 곧고, 여자는 허리가 잘록하다.
# - 얼굴은 작게: 1px 눈동자와 머리색 눈썹, 옅은 코 그늘, 작은 입. 여자는 속눈썹과 입술 색.
# - 부위마다 둥근 입체로 보고 왼쪽 위 빛을 계산해 여러 단계로 칠하고, 단계 경계에 디더링을 조금 섞는다.
# - 층의 단계 색은 회색이 아니라 색을 띤다: 그림자는 차갑게(보라 쪽), 밝은 면은 따뜻하게(노랑 쪽). 게임에서 곱하면 색이 옮겨 간다.
# - 외곽선은 전체 실루엣 가장자리에만 1px이고 부위 색의 짙은 색이다. 같은 층 부위끼리(팔과 몸통)는 짙은 줄로 나눈다.
# 실행: python Tools/PixelArt/people.py  → Assets/Sprites/Characters/People에 PNG를 덮어쓰고 미리보기(people_preview.png)를 만든다.
#       python Tools/PixelArt/people.py --preview <파일>  → 미리보기만 만든다.
import math, os, sys
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
from pngio import write, read, scale
LAYERS = ['skin', 'hair', 'top', 'bottom', 'shoes']
FOOT = 29
OUT, DARK, SHADE, BASE, LIGHT, HIGH = range(6)

# 단계 색 (게임에서 층의 색을 곱한다). 바탕이 255보다 낮아야 밝은 면과 반짝임이 바탕보다 밝게 보인다
# 외곽선(첫 값)은 라쿤처럼 검정이 아니라 부위 색의 약 60~70% 밝기다 (사용자가 정함)
CLOTH_RAMP = [(132, 112, 136), (158, 140, 168), (192, 178, 198), (226, 220, 218), (246, 240, 226), (255, 252, 238)]
SKIN_RAMP = [(170, 112, 102), (204, 156, 144), (226, 196, 184), (244, 232, 224), (254, 246, 238), (255, 252, 248)]
RAMPS = {'skin': SKIN_RAMP, 'hair': CLOTH_RAMP, 'top': CLOTH_RAMP, 'bottom': CLOTH_RAMP, 'shoes': CLOTH_RAMP}

# 얼굴 덧그림 색 (곱하지 않는다)
EYE = (36, 26, 34, 255)
LASH = (60, 40, 46, 220)
LIPS = (196, 116, 112, 255)

LIGHT_DIR = (-0.55, -0.7, 0.72)
_n = math.sqrt(sum(c * c for c in LIGHT_DIR))
LIGHT_DIR = tuple(c / _n for c in LIGHT_DIR)


def span(rows):
    # [(y, x0, x1), ...] → 픽셀 집합
    return {(x, y) for y, x0, x1 in rows for x in range(x0, x1 + 1)}


def box(x0, y0, x1, y1, round_top=False, round_bottom=False):
    s = span([(y, x0, x1) for y in range(y0, y1 + 1)])
    if round_top:
        s -= {(x0, y0), (x1, y0)}
    if round_bottom:
        s -= {(x0, y1), (x1, y1)}
    return s


def mirror(cells):
    # 가운데(15.5)를 기준으로 좌우를 뒤집은 자리
    return {(31 - x, y) for x, y in cells}


class Frame:
    def __init__(self):
        self.pix = {}    # (x, y) → [층, 단계, 부위]
        self.face = {}   # (x, y) → RGBA

    def paint(self, part, layer, cells, form='ball', shift=0, dither=True, soft=0.0):
        # 부위를 둥근 입체(ball) 또는 세운 원통(cyl)으로 보고 빛을 계산해 단계를 정한다
        cells = {(x, y) for x, y in cells if 0 <= x < 32 and 0 <= y < 32}
        if not cells:
            return
        xs = [x for x, _ in cells]
        ys = [y for _, y in cells]
        cx, cy = (min(xs) + max(xs) + 1) / 2, (min(ys) + max(ys) + 1) / 2
        rx, ry = max(1.0, (max(xs) - min(xs) + 1) / 2), max(1.0, (max(ys) - min(ys) + 1) / 2)
        for x, y in cells:
            nx = (x + 0.5 - cx) / rx
            ny = (y + 0.5 - cy) / ry if form == 'ball' else -0.35 + 0.25 * (y + 0.5 - cy) / ry
            nx, ny = max(-1, min(1, nx)), max(-1, min(1, ny))
            nz = math.sqrt(max(0.08, 1 - nx * nx - ny * ny))
            ln = math.sqrt(nx * nx + ny * ny + nz * nz)
            i = (nx * LIGHT_DIR[0] + ny * LIGHT_DIR[1] + nz * LIGHT_DIR[2]) / ln
            i = soft + (1 - soft) * i   # soft: 얼굴처럼 그늘을 옅게
            tone = SHADE
            for t, th in ((LIGHT, 0.80), (BASE, 0.42), (SHADE, 0.10)):
                if i > th:
                    tone = t
                    # 단계 경계에서는 바둑판으로 섞어 부드럽게 넘어간다
                    if dither and i - th < 0.05 and (x + y) % 2 == 0:
                        tone = t - 1
                    break
            else:
                tone = DARK
            self.pix[(x, y)] = [layer, max(DARK, min(HIGH, tone + shift)), part]

    def tone(self, x, y, tone, layer=None, part=None):
        # 한 픽셀의 단계를 바꾼다 (층을 주면 그 층으로 새로 칠한다)
        if layer is not None:
            self.pix[(x, y)] = [layer, tone, part or layer]
        elif (x, y) in self.pix:
            self.pix[(x, y)][1] = tone

    def darken(self, cells, by=1, floor=DARK):
        for c in cells:
            if c in self.pix:
                self.pix[c][1] = max(floor, self.pix[c][1] - by)

    def seam(self, part, tone=DARK):
        # 같은 층의 다른 부위와 맞닿은 칸을 짙게 해 나눈다 (예: 몸통 위의 팔)
        for (x, y), (layer, t, p) in list(self.pix.items()):
            if p != part:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                o = self.pix.get((x + dx, y + dy))
                if o and o[0] == layer and o[2] != part:
                    self.pix[(x, y)][1] = min(t, tone)
                    break

    def outline(self):
        # 실루엣 가장자리(위아래좌우 중 빈 칸에 닿은 픽셀)만 외곽선
        edge = [c for c in self.pix if any((c[0] + dx, c[1] + dy) not in self.pix for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))]
        for c in edge:
            self.pix[c][1] = OUT
        for c in list(self.face):
            if c not in self.pix or c in edge:
                del self.face[c]


LEG = {0: (0, 0), 1: (0, -1), 2: (0, 0), 3: (-1, 0), 4: (0, 0)}
SWING = {0: 0, 1: -1, 2: 0, 3: 1, 4: 0}


def head_cells(top):
    # 머리 8x7 (x 12~19, 줄 top+1 ~ top+7), 턱은 좁게. 키 29px에 머리 약 1/3.5
    return span([(top + 1, 13, 18)] + [(top + y, 12, 19) for y in range(2, 6)] + [(top + 6, 13, 18), (top + 7, 14, 17)])


def shine(f, y, x0, x1):
    # 머리카락 윤기: 빛 쪽(왼쪽)에 짧게 끊어진 밝은 줄
    for x in range(x0, x1 + 1):
        c = (x, y)
        if c in f.pix and f.pix[c][0] == 'hair' and (x - x0) % 3 != 2:
            f.tone(*c, HIGH if x < (x0 + x1) // 2 else LIGHT)


def front_face(f, top, kind):
    # 눈은 1px 눈동자 + 눈썹(머리색), 코는 옅은 그늘, 입은 작게. 여자는 속눈썹으로 눈을 한 칸 넓힌다
    for ex, lash in ((14, 13), (17, 18)):
        f.face[(ex, top + 4)] = EYE
        if kind == 1:
            f.face[(lash, top + 3)] = LASH   # 눈꼬리 위 속눈썹
    brows = ((13, top + 3), (14, top + 3), (17, top + 3), (18, top + 3)) if kind == 0 else ((14, top + 3), (17, top + 3))
    for c in brows:
        if c in f.pix and f.pix[c][0] == 'skin':
            f.tone(*c, SHADE if kind == 0 else BASE, 'hair', 'brow')
    f.tone(16, top + 5, SHADE)                     # 코 그늘
    if kind == 1:
        f.face[(15, top + 6)] = LIPS
        f.face[(16, top + 6)] = LIPS
    else:
        f.tone(15, top + 6, SHADE)
        f.tone(16, top + 6, SHADE)


def front(f, kind, back, step, bob):
    # kind 0 = 남자: 옆가르마 짧은 머리, 깃 셔츠, 바지 / 1 = 여자: 어깨 아래 긴 머리, 블라우스, 무릎 치마
    top = 1 + bob
    ll, rl = LEG[step]
    sw = SWING[step]

    if kind == 1 and not back:   # 긴 머리 뒷부분 (목과 어깨 옆으로 보인다)
        f.paint('hairback', 'hair', span([(top + y, 11, 20) for y in range(3, 13)] + [(top + 13, 12, 19)]), shift=-1)

    # 다리와 신발
    for side, extra in ((-1, ll), (1, rl)):
        sy = FOOT + extra
        if kind == 0:
            x0, x1 = (12, 15) if side < 0 else (16, 19)
            f.paint('leg%d' % side, 'bottom', box(x0, top + 17, x1, sy - 2), form='cyl', soft=0.15)
            f.paint('shoe%d' % side, 'shoes', box(x0 - (1 if side < 0 else 0), sy - 2, x1 + (1 if side > 0 else 0), sy, round_top=True))
            f.tone(x0 + (0 if side < 0 else 1), sy - 2, LIGHT)
        else:
            x0, x1 = (12, 14) if side < 0 else (17, 19)
            f.paint('leg%d' % side, 'skin', box(x0, top + 20, x1, sy - 2), form='cyl', soft=0.5)
            f.paint('shoe%d' % side, 'shoes', box(x0, sy - 1, x1, sy, round_top=True))
            f.tone(x0 + 1, sy - 1, HIGH)
    if kind == 0:
        for y in range(top + 18, FOOT - 2):   # 두 다리 사이: 위는 주름, 아래는 틈
            if y < top + 21:
                f.tone(15, y, DARK)
            else:
                f.pix.pop((15, y), None)
                f.pix.pop((16, y), None)
        f.paint('waist', 'bottom', box(12, top + 15, 19, top + 17), form='cyl', soft=0.15)
        for x in range(12, 20):               # 허리띠와 버클
            f.tone(x, top + 15, DARK)
        f.tone(15, top + 15, HIGH)
        f.tone(16, top + 15, LIGHT)
    else:
        # 허리에서 퍼지는 A라인 치마 (무릎 위까지)
        skirt = span([(top + 15, 13, 18), (top + 16, 12, 19), (top + 17, 12, 19), (top + 18, 11, 20), (top + 19, 11, 20)]) - {(11, top + 19), (20, top + 19)}
        f.paint('skirt', 'bottom', skirt, soft=0.35)
        for x in range(13, 19):
            f.tone(x, top + 15, SHADE)                 # 허리선
        for x, y0 in ((14, 17), (17, 17)):            # 주름
            for y in range(top + y0, top + 20):
                f.darken({(x, y)})

    # 몸통: 남자는 어깨가 넓고 곧게, 여자는 허리를 잘록하게
    if kind == 0:
        torso = span([(top + 8, 12, 19)] + [(top + y, 11, 20) for y in range(9, 13)] + [(top + y, 12, 19) for y in range(13, 16)])
    else:
        torso = span([(top + 8, 13, 18), (top + 9, 12, 19), (top + 10, 12, 19), (top + 11, 12, 19), (top + 12, 13, 18), (top + 13, 13, 18), (top + 14, 13, 18), (top + 15, 13, 18)])
    f.paint('torso', 'top', torso, soft=0.2)
    if not back:
        if kind == 0:   # 셔츠 깃, 목이 보이는 브이, 단추 줄
            for c in ((14, top + 8), (17, top + 8), (14, top + 9), (17, top + 9)):
                f.tone(*c, HIGH)
            f.tone(15, top + 9, SHADE, 'skin', 'neck')
            f.tone(16, top + 9, SHADE, 'skin', 'neck')
            for y in (top + 11, top + 13):
                f.tone(16, y, SHADE)
        else:           # 둥근 깃과 가슴 아래 그늘
            for c in ((14, top + 8), (17, top + 8)):
                f.tone(*c, HIGH)
            for x in range(13, 19):
                f.darken({(x, top + 12)})
    f.paint('neck', 'skin', box(15, top + 7, 16, top + 8), shift=-1, dither=False)

    # 팔 (다리와 반대로 흔든다)과 손
    for side, d in ((-1, sw), (1, -sw)):
        if kind == 0:
            ax0 = 9 if side < 0 else 20
            ay = top + 9
        else:
            ax0 = 10 if side < 0 else 19
            ay = top + 9
        # 반소매: 소매 아래로 팔뚝과 손이 보여 몸통과 팔이 나뉜다
        out = (side if d < 0 else 0)   # 앞으로 흔드는 팔은 팔뚝 아래가 바깥으로 한 칸
        f.paint('arm%d' % side, 'skin', box(ax0, top + 11, ax0 + 2, top + 14), form='cyl', shift=0 if side < 0 else -1, soft=0.4)
        f.paint('fore%d' % side, 'skin', box(ax0 + out, top + 15, ax0 + 2 + out, top + 17 + d, round_bottom=True), form='cyl',
                shift=(0 if side < 0 else -1) - (1 if d > 0 else 0), soft=0.4)
        f.paint('sleeve%d' % side, 'top', box(ax0, ay, ax0 + 2, top + 11, round_top=True), form='cyl', shift=0 if side < 0 else -1, soft=0.2)
        f.seam('sleeve%d' % side, SHADE if side < 0 else DARK)
        for x in range(ax0, ax0 + 3):
            f.tone(x, top + 11, SHADE if side < 0 else DARK)   # 소매 끝단

    # 머리
    f.paint('head', 'skin', head_cells(top), soft=0.5)
    if back:
        if kind == 0:
            hair = head_cells(top) | span([(top, 13, 18), (top + 1, 12, 19), (top + 2, 11, 20), (top + 3, 11, 20)])
            hair -= {(14, top + 7), (15, top + 7), (16, top + 7), (17, top + 7)}   # 목덜미
            hair |= {(14, top + 6), (17, top + 6)}
        else:
            hair = head_cells(top) | span([(top, 13, 18), (top + 1, 12, 19)] + [(top + y, 11, 20) for y in range(2, 13)] + [(top + 13, 12, 19)])
        f.paint('hair', 'hair', hair)
        shine(f, top + 1, 12, 18)
        for x in (13, 16, 18):                 # 머리카락 결
            for y in range(top + 3, top + (13 if kind == 1 else 6)):
                if (x, y) in f.pix and f.pix[(x, y)][0] == 'hair' and (x + y) % 3:
                    f.darken({(x, y)})
        return

    if kind == 0:
        # 옆가르마(왼쪽)에서 오른쪽으로 넘긴 앞머리
        hair = span([(top, 13, 18), (top + 1, 12, 19), (top + 2, 11, 20), (top + 3, 16, 20)]) | {(11, top + 3), (12, top + 3), (11, top + 4), (20, top + 4)}
    else:
        # 가운데 가르마, 얼굴 양옆으로 내려오는 긴 머리
        hair = span([(top, 13, 18), (top + 1, 12, 19), (top + 2, 11, 20)]) | {(13, top + 3), (18, top + 3)}
        for y in range(3, 13):
            hair |= {(11, top + y), (12, top + y), (19, top + y), (20, top + y)}
        hair |= {(13, top + 7), (18, top + 7)}
        hair -= {(15, top + 1), (16, top + 1)}
    f.paint('hair', 'hair', hair)
    if kind == 1:
        f.tone(15, top + 1, DARK, 'hair', 'hair')   # 가르마
        f.tone(16, top + 1, SHADE, 'hair', 'hair')
    shine(f, top + 1, 12, 18)
    for c in ((14, top + 2), (17, top + 2)):        # 앞머리 가닥
        f.darken({c})
    front_face(f, top, kind)


# 옆 걸음 (라쿤 옆 걷기와 같은 순서): 칸마다 (가까운 다리, 먼 다리)의 (발목 x, 들기, 무릎 x 또는 None, 뒤꿈치 들기)
# 0 대기 / 1 가까운 다리 앞·먼 다리 뒤 / 2 가까운 다리 딛고 먼 다리 지나감 / 3 가까운 다리 뒤·먼 다리 앞 / 4 먼 다리 딛고 가까운 다리 지나감
SIDE_GAIT = {
    0: ((15, 0, None, False), (14, 0, None, False)),
    1: ((19, 0, None, False), (11, 1, None, True)),
    2: ((15, 0, None, False), (14, 2, 17, False)),
    3: ((11, 1, None, True), (19, 0, None, False)),
    4: ((14, 2, 17, False), (15, 0, None, False)),
}
# 팔은 같은 쪽 다리와 반대로: (가까운 팔 손 x 이동, 먼 팔 손 x 이동)
SIDE_SWING = {0: (0, 0), 1: (-3, 3), 2: (0, 0), 3: (3, -3), 4: (0, 0)}


def limb(hx, hy, ax, ay, w, kx=None):
    # 관절(hx, hy)에서 끝(ax, ay)까지 w칸 굵기의 비스듬한 팔다리. kx를 주면 가운데 높이에서 그 x로 꺾인다 (굽힌 무릎)
    cells = set()
    ky = (hy + ay) // 2
    for y in range(hy, ay + 1):
        if kx is None:
            t = (y - hy) / max(1, ay - hy)
            x = hx + (ax - hx) * t
        elif y <= ky:
            x = hx + (kx - hx) * (y - hy) / max(1, ky - hy)
        else:
            x = kx + (ax - kx) * (y - ky) / max(1, ay - ky)
        x0 = int(round(x))
        cells |= {(x0 + i, y) for i in range(w)}
    return cells


def side_leg(f, kind, top, name, gait, near):
    ax, lift, kx, heel = gait
    sh = 0 if near else -1
    shoe_h = 3 if kind == 0 else 2
    hip_y = top + (17 if kind == 0 else 16)
    ank_y = FOOT - shoe_h - lift
    w = 4 if kind == 0 else 3
    layer = 'bottom' if kind == 0 else 'skin'
    f.paint(name, layer, limb(14, hip_y, ax, ank_y, w, kx), form='cyl', shift=sh, soft=0.15 if kind == 0 else 0.5, dither=False)
    shoe = box(ax, ank_y + 1, ax + w, ank_y + shoe_h, round_top=True)
    if heel:   # 뒤꿈치를 들고 발끝으로 땅을 민다
        shoe |= {(ax + w - 1, FOOT), (ax + w, FOOT)}
    f.paint(name + 'shoe', 'shoes', shoe, shift=sh)
    if kind == 1:
        f.tone(ax + 1, ank_y + 1, HIGH)


def side(f, kind, step, bob):
    top = 1 + bob
    near_gait, far_gait = SIDE_GAIT[step]
    near_swing, far_swing = SIDE_SWING[step]

    if kind == 1:   # 긴 머리는 등 뒤로
        f.paint('hairback', 'hair', span([(top + y, 11, 15) for y in range(3, 13)] + [(top + 13, 12, 14)]), shift=-1)

    # 먼 팔 (몸 뒤, 어둡게): 몸 밖으로 흔들 때만 보인다
    if far_swing:
        f.paint('farfore', 'skin', limb(15, top + 12, 15 + far_swing, top + 17, 2), form='cyl', shift=-1, soft=0.4, dither=False)

    # 다리: 먼 다리 먼저 (가까운 다리가 가린다), 먼 다리는 어둡게
    side_leg(f, kind, top, 'farleg', far_gait, False)
    side_leg(f, kind, top, 'nearleg', near_gait, True)
    if kind == 0:
        f.paint('waist', 'bottom', box(13, top + 15, 18, top + 17), form='cyl', soft=0.15)
        for x in range(13, 19):
            f.tone(x, top + 15, DARK)
    else:
        f.paint('skirt', 'bottom', span([(top + 15, 13, 18), (top + 16, 13, 18), (top + 17, 12, 19), (top + 18, 12, 19), (top + 19, 12, 20)]), soft=0.35)
        for y in range(top + 17, top + 20):
            f.darken({(16, y)})

    # 몸통 (옆에서 보면 얇다. 여자는 가슴과 허리 선)
    if kind == 0:
        torso = span([(top + 8, 14, 18)] + [(top + y, 13, 18) for y in range(9, 16)])
    else:
        torso = span([(top + 8, 14, 17), (top + 9, 14, 18), (top + 10, 14, 19), (top + 11, 14, 18), (top + 12, 14, 17), (top + 13, 14, 17), (top + 14, 14, 17), (top + 15, 14, 17)])
    f.paint('torso', 'top', torso, soft=0.2)
    f.tone(17, top + 8, HIGH)   # 깃
    f.paint('neck', 'skin', box(15, top + 7, 16, top + 8), shift=-1, dither=False)

    # 가까운 팔과 손: 어깨에서 손까지 비스듬히 흔든다 (앞으로 흔들면 손이 조금 올라간다)
    hand_y = top + 17 - (1 if abs(near_swing) >= 3 else 0)
    f.paint('fore', 'skin', limb(15, top + 11, 15 + near_swing, hand_y, 2), form='cyl', soft=0.4, dither=False)
    ax = 14 + (1 if near_swing > 0 else -1 if near_swing < 0 else 0)
    f.paint('sleeve', 'top', box(ax, top + 9, ax + 2, top + 11, round_top=True), form='cyl', soft=0.2)
    f.seam('sleeve')
    for x in range(ax, ax + 3):
        f.tone(x, top + 11, SHADE)

    # 머리 (얼굴이 오른쪽): 뒤통수가 둥글고 코가 한 칸 나온다
    head = span([(top + 1, 13, 18)] + [(top + y, 12, 19) for y in range(2, 6)] + [(top + 6, 13, 19), (top + 7, 14, 18)]) | {(20, top + 4)}
    f.paint('head', 'skin', head, soft=0.5)
    if kind == 0:
        hair = span([(top, 13, 18), (top + 1, 12, 19), (top + 2, 11, 20), (top + 3, 11, 15), (top + 4, 11, 14), (top + 5, 11, 14), (top + 6, 12, 13)])
        hair |= {(18, top + 3), (19, top + 3)}
    else:
        hair = span([(top, 13, 18), (top + 1, 12, 19), (top + 2, 11, 20), (top + 3, 11, 15)] + [(top + y, 11, 14) for y in range(4, 8)])
        hair |= {(19, top + 3)}
    f.paint('hair', 'hair', hair)
    shine(f, top + 1, 13, 18)
    f.darken({(16, top + 2)})
    # 귀
    f.tone(15, top + 4, SHADE, 'skin', 'ear')
    f.tone(15, top + 5, DARK, 'skin', 'ear')
    # 눈썹, 눈, 입
    f.tone(18, top + 3, SHADE if kind == 0 else BASE, 'hair', 'brow')
    f.face[(18, top + 4)] = EYE
    if kind == 1:
        f.face[(19, top + 3)] = LASH
        f.face[(19, top + 6)] = LIPS
    else:
        f.tone(19, top + 6, SHADE)


def sheet(kind):
    frames = []
    for row in range(3):
        for col in range(5):
            f = Frame()
            bob = 1 if col in (1, 3) else 0   # 라쿤처럼 보폭이 큰 칸에서 몸이 1px 내려간다
            if row == 2:
                side(f, kind, col, bob)
            else:
                front(f, kind, row == 1, col, bob)
            f.outline()
            frames.append(f)
    return frames


def layer_image(frames, layer):
    img = [[(0, 0, 0, 0)] * 160 for _ in range(96)]
    for i, f in enumerate(frames):
        ox, oy = (i % 5) * 32, (i // 5) * 32
        if layer == 'face':
            for (x, y), c in f.face.items():
                img[oy + y][ox + x] = c
            continue
        for (x, y), (l, t, _) in f.pix.items():
            if layer == 'shape':
                img[oy + y][ox + x] = (255, 255, 255, 255)
            elif l == layer:
                img[oy + y][ox + x] = RAMPS[l][t] + (255,)
    return img


def composite(f, look):
    # 미리보기용: 게임처럼 층마다 색을 곱하고 얼굴 덧그림을 얹는다
    out = {}
    for (x, y), (l, t, _) in f.pix.items():
        c, r = look[LAYERS.index(l)], RAMPS[l][t]
        out[(x, y)] = tuple(c[k] * r[k] // 255 for k in range(3))
    for (x, y), c in f.face.items():
        a = c[3] / 255
        b = out[(x, y)]
        out[(x, y)] = tuple(int(c[k] * a + b[k] * (1 - a)) for k in range(3))
    return out


LOOKS = [((236, 196, 160), (92, 62, 44), (168, 84, 70), (62, 80, 112), (70, 52, 44)),
         ((242, 212, 182), (180, 140, 80), (90, 130, 150), (110, 90, 70), (60, 56, 60)),
         ((178, 128, 92), (40, 36, 36), (196, 160, 82), (78, 74, 70), (52, 50, 56)),
         ((214, 168, 128), (130, 70, 46), (150, 96, 120), (52, 56, 70), (90, 66, 50))]

if __name__ == '__main__':
    out = os.path.join(ROOT, 'Assets', 'Sprites', 'Characters', 'People')
    preview = os.path.join(os.path.dirname(__file__), 'people_preview.png')
    if '--preview' in sys.argv:
        out, preview = None, sys.argv[sys.argv.index('--preview') + 1]
    sheets = []
    for kind in (0, 1):
        frames = sheet(kind)
        sheets.append(frames)
        if out:
            os.makedirs(out, exist_ok=True)
            for l in LAYERS + ['shape', 'face']:
                write(os.path.join(out, 'Person%d_%s.png' % (kind, l)), 160, 96, layer_image(frames, l))
    rac_path = os.path.join(ROOT, 'Assets', 'Sprites', 'Characters', '_Pose_Racoon_idle.png')
    rows = 4
    canvas = [[(72, 98, 58, 255)] * (16 * 32) for _ in range(rows * 32)]
    for r in range(rows):
        frames, look = sheets[r % 2], LOOKS[r]
        for i, f in enumerate(frames):
            for (x, y), c in composite(f, look).items():
                canvas[r * 32 + y][i * 32 + x] = c + (255,)
        w, h, rac = read(rac_path)
        for y in range(32):
            for x in range(32):
                if rac[y][x][3] > 0:
                    canvas[r * 32 + y][15 * 32 + x] = rac[y][x]
    write(preview, 16 * 32 * 4, rows * 32 * 4, scale(canvas, 4))
    print('ok')
