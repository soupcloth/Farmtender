# 사람 행인 픽셀아트: 32x32 칸, 16 PPU, 발은 맨 아래에서 2px 위(줄 29). 빛은 왼쪽 위.
# 층(피부, 머리, 상의, 하의, 신발)마다 그려 게임에서 색을 곱해 칠한다. 모양(shape)은 전체 실루엣 (전조등 빛 받기용).
# face는 색을 곱하지 않는 얼굴 덧그림(눈, 흰 반짝임, 분홍 볼터치, 입)이다.
# 그림 한 장 = 가로 5칸(대기, 걷기 1~4) x 세로 3줄(정면, 뒷모습, 옆-오른쪽) = 160x96
#
# 그리는 법 (라쿤 그림과 스타듀밸리 풍에 맞춤):
# - 머리가 큰 귀여운 비율(머리 약 12줄, 몸 약 16줄), 큰 눈에 흰 반짝임, 볼터치, 앞머리 끝이 뾰족한 머리카락과 윤기 띠.
# - 부위마다 둥근 입체로 보고 왼쪽 위 빛을 계산해 5단계로 칠하고, 단계 경계에 디더링을 조금 섞는다.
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
CLOTH_RAMP = [(92, 66, 96), (142, 122, 156), (186, 172, 194), (226, 220, 218), (246, 240, 226), (255, 252, 238)]
SKIN_RAMP = [(132, 74, 70), (196, 146, 136), (224, 192, 180), (244, 232, 224), (254, 246, 238), (255, 252, 248)]
RAMPS = {'skin': SKIN_RAMP, 'hair': CLOTH_RAMP, 'top': CLOTH_RAMP, 'bottom': CLOTH_RAMP, 'shoes': CLOTH_RAMP}

# 얼굴 덧그림 색 (곱하지 않는다)
EYE = (40, 28, 40, 255)
IRIS = (104, 70, 66, 255)
SPARK = (255, 255, 255, 255)
BLUSH = (238, 128, 138, 150)
MOUTH = (150, 72, 76, 255)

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
SIDE_LEG = {0: (0, 0), 1: (2, -2), 2: (0, 0), 3: (-2, 2), 4: (0, 0)}
SIDE_ARM = {0: 0, 1: -2, 2: 0, 3: 2, 4: 0}


def head_cells(top):
    # 둥근 큰 머리 14x12 (x 9~22)
    return span([(top, 12, 19), (top + 1, 10, 21)] + [(top + y, 9, 22) for y in range(2, 10)] +
                [(top + 10, 10, 21), (top + 11, 12, 19)])


def hair_cap(top):
    # 머리 위를 덮는 머리카락 덩어리 (머리보다 한 칸씩 부풀어 폭신하다)
    return span([(top - 1, 12, 19), (top, 10, 21), (top + 1, 9, 22), (top + 2, 8, 23), (top + 3, 8, 23), (top + 4, 8, 23)])


def shine(f, top, x0, x1, row):
    # 머리카락 윤기 띠: 밝은 쪽(왼쪽)일수록 진하게, 끊어진 띠로
    for x in range(x0, x1 + 1):
        c = (x, top + row + (1 if x > (x0 + x1) // 2 + 2 else 0))
        if c in f.pix and f.pix[c][0] == 'hair' and (x - x0) % 4 != 3:
            f.tone(*c, HIGH if x < (x0 + x1) // 2 else LIGHT)


def front_face(f, top):
    # 큰 눈 2x3: 위 속눈썹, 가운데 흰 반짝임(왼쪽 위), 아래 갈색 눈동자
    for ex in (11, 19):
        f.face[(ex, top + 6)] = EYE
        f.face[(ex + 1, top + 6)] = EYE
        f.face[(ex, top + 7)] = SPARK
        f.face[(ex + 1, top + 7)] = EYE
        f.face[(ex, top + 8)] = IRIS
        f.face[(ex + 1, top + 8)] = IRIS
    for bx in (10, 11, 20, 21):
        f.face[(bx, top + 9)] = BLUSH
    f.face[(15, top + 10)] = MOUTH
    f.face[(16, top + 10)] = MOUTH


def front(f, kind, back, step, bob):
    # kind 0 = 짧고 폭신한 머리, 셔츠와 바지 / 1 = 긴 머리, 블라우스와 치마
    top = 2 - bob
    ll, rl = LEG[step]
    sw = SWING[step]

    # 긴 머리는 몸 뒤로 넘긴다 (정면에선 머리와 팔 옆으로 보인다)
    if kind == 1 and not back:
        f.paint('hairback', 'hair', span([(top + y, 7, 24) for y in range(4, 15)] + [(top + 15, 8, 23)]), shift=-1)

    # 다리와 신발
    if kind == 0:
        for side, extra in ((-1, ll), (1, rl)):
            x0, x1 = (11, 15) if side < 0 else (16, 20)
            sy = FOOT + extra
            f.paint('leg%d' % side, 'bottom', box(x0, top + 20, x1, sy - 2), form='cyl')
            f.paint('shoe%d' % side, 'shoes', box(x0 - (1 if side < 0 else 0), sy - 2, x1 + (1 if side > 0 else 0), sy, round_top=True))
        for y in range(top + 20, FOOT - 2):   # 두 다리 사이 주름
            f.tone(15, y, DARK)
        f.paint('waist', 'bottom', box(11, top + 18, 20, top + 20), form='cyl')
        for x in range(11, 21):               # 허리띠
            f.tone(x, top + 18, DARK)
        f.tone(15, top + 18, LIGHT)
        f.tone(16, top + 18, LIGHT)
    else:
        for side, extra in ((-1, ll), (1, rl)):
            x0, x1 = (12, 14) if side < 0 else (17, 19)
            sy = FOOT + extra
            f.paint('leg%d' % side, 'skin', box(x0, top + 21, x1, sy - 2), form='cyl', soft=0.4)
            f.paint('shoe%d' % side, 'shoes', box(x0 - (1 if side < 0 else 0), sy - 2, x1 + (1 if side > 0 else 0), sy, round_top=True))
            f.tone(x0 + (0 if side < 0 else 1), sy - 2, HIGH)   # 구두 광택
        skirt = span([(top + 18, 12, 19), (top + 19, 11, 20), (top + 20, 11, 20), (top + 21, 10, 21), (top + 22, 10, 21)])
        f.paint('skirt', 'bottom', skirt)
        for x in (12, 15, 18):                # 주름
            for y in range(top + 20, top + 23):
                f.darken({(x + (1 if y > top + 20 and x > 15 else 0), y)})
        for x in range(10, 22):               # 밑단
            f.tone(x, top + 22, SHADE) if (x, top + 22) in f.pix else None

    # 몸통
    tx0, tx1 = (11, 20) if kind == 0 else (12, 19)
    torso = box(tx0, top + 12, tx1, top + 18, round_top=True)
    f.paint('torso', 'top', torso)
    for x in range(tx0, tx1 + 1):
        f.tone(x, top + 18, SHADE)            # 밑단 그림자
    if not back:
        if kind == 0:   # 브이넥 깃과 단추
            for c in ((13, top + 13), (18, top + 13), (14, top + 14), (17, top + 14)):
                f.tone(*c, LIGHT)
            for c in ((15, top + 13), (16, top + 13)):
                f.tone(*c, SHADE, 'skin', 'neck')
            f.tone(15, top + 15, DARK)
            f.tone(16, top + 15, DARK)
            f.tone(15, top + 17, DARK)
        else:           # 둥근 깃과 리본
            for c in ((13, top + 13), (18, top + 13), (14, top + 14), (17, top + 14)):
                f.tone(*c, HIGH)
            for c in ((15, top + 14), (16, top + 14), (14, top + 15), (17, top + 15)):
                f.tone(*c, DARK)
            f.tone(15, top + 15, SHADE)
            f.tone(16, top + 15, SHADE)
    f.paint('neck', 'skin', box(14, top + 12, 17, top + 12), shift=-1, dither=False)

    # 팔 (다리와 반대로 흔든다)과 손
    for side, d in ((-1, sw), (1, -sw)):
        ax0 = tx0 - 3 if side < 0 else tx1 + 1
        arm = box(ax0, top + 13, ax0 + 2, top + 17 + d, round_top=True)
        f.paint('arm%d' % side, 'top', arm, form='cyl', shift=0 if side < 0 else -1)
        f.seam('arm%d' % side, SHADE if side < 0 else DARK)   # 몸통 쪽 줄만 옅게 나눈다
        f.tone(ax0 + (1 if side < 0 else 1), top + 17 + d, SHADE)   # 소매 끝
        f.paint('hand%d' % side, 'skin', box(ax0, top + 18 + d, ax0 + 2, top + 19 + d, round_bottom=True))

    # 머리
    f.paint('head', 'skin', head_cells(top), soft=0.45)
    if back:
        hair = head_cells(top) | hair_cap(top) | span([(top + 10, 9, 22), (top + 11, 10, 21)])
        if kind == 1:
            hair |= span([(top + y, 9, 22) for y in range(12, 17)] + [(top + 17, 10, 21)])
        else:
            hair -= span([(top + 11, 13, 18)])   # 목덜미
        f.paint('hair', 'hair', hair)
        shine(f, top, 10, 21, 2)
        for x in (12, 15, 18):                   # 머리카락 결
            for y in range(top + 6, top + (16 if kind == 1 else 10)):
                if (x, y) in f.pix and f.pix[(x, y)][0] == 'hair' and (y + x) % 3:
                    f.darken({(x, y)})
        return

    if kind == 0:
        bangs = hair_cap(top) | span([(top + 5, 8, 10), (top + 5, 12, 14), (top + 5, 16, 19), (top + 5, 21, 23),
                                      (top + 6, 8, 9), (top + 6, 13, 13), (top + 6, 17, 18), (top + 6, 22, 23),
                                      (top + 7, 8, 8), (top + 7, 23, 23)])
    else:
        bangs = hair_cap(top) | span([(top + 5, 8, 11), (top + 5, 13, 15), (top + 5, 17, 18), (top + 5, 20, 23),
                                      (top + 6, 8, 10), (top + 6, 14, 14), (top + 6, 21, 23)])
        for y in range(7, 14):   # 얼굴 옆으로 내려오는 옆머리
            bangs |= {(8, top + y), (9, top + y), (22, top + y), (23, top + y)}
        bangs -= {(9, top + 13), (22, top + 13)}
    f.paint('hair', 'hair', bangs)
    shine(f, top, 10, 21, 2)
    for c in ((11, top + 4), (15, top + 4), (20, top + 4)):   # 앞머리 가닥 사이
        f.darken({c})
    front_face(f, top)


def side(f, kind, step, bob):
    top = 2 - bob
    fwd, bwd = SIDE_LEG[step]
    arm = SIDE_ARM[step]

    # 긴 머리는 등 뒤로
    if kind == 1:
        f.paint('hairback', 'hair', span([(top + y, 7, 13) for y in range(4, 15)] + [(top + 15, 8, 12), (top + 16, 9, 11)]), shift=-1)

    # 다리: 뒷다리 먼저 (앞다리가 가린다), 뒷다리는 어둡게
    for off, back_leg in ((bwd, True), (fwd, False)):
        x0 = 14 + off
        sh = -1 if back_leg else 0
        if kind == 0:
            f.paint('leg%d' % back_leg, 'bottom', box(x0, top + 20, x0 + 3, FOOT - 2), form='cyl', shift=sh)
        else:
            f.paint('leg%d' % back_leg, 'skin', box(x0 + 1, top + 21, x0 + 2, FOOT - 2), form='cyl', shift=sh, soft=0.4)
        f.paint('shoe%d' % back_leg, 'shoes', box(x0, FOOT - 2, x0 + 4, FOOT, round_top=True), shift=sh)
    if kind == 0:
        f.paint('waist', 'bottom', box(12, top + 18, 19, top + 20), form='cyl')
        for x in range(12, 20):
            f.tone(x, top + 18, DARK)
    else:
        f.paint('skirt', 'bottom', span([(top + 18, 12, 19), (top + 19, 11, 20), (top + 20, 11, 20), (top + 21, 10, 21), (top + 22, 10, 21)]))
        for y in range(top + 20, top + 23):
            f.darken({(14, y), (18, y)})

    # 몸통
    f.paint('torso', 'top', box(12, top + 12, 19, top + 18, round_top=True))
    for x in range(12, 20):
        f.tone(x, top + 18, SHADE)
    f.tone(18, top + 13, HIGH)   # 깃
    f.tone(19, top + 14, HIGH) if kind == 0 else f.tone(18, top + 14, DARK)
    f.paint('neck', 'skin', box(15, top + 12, 17, top + 12), shift=-1, dither=False)

    # 앞쪽 팔과 손 (앞뒤로 흔든다)
    ax = 14 + arm // 2
    f.paint('arm', 'top', box(ax, top + 13, ax + 2, top + 17, round_top=True), form='cyl')
    f.seam('arm')
    f.paint('hand', 'skin', box(14 + arm, top + 18, 16 + arm, top + 19, round_bottom=True))

    # 머리 (얼굴이 오른쪽)
    head = head_cells(top) | {(23, top + 7), (23, top + 8)}   # 코
    f.paint('head', 'skin', head, soft=0.45)
    hair = hair_cap(top) | span([(top + y, 8, 15 if y < 9 else 14) for y in range(5, 11)])
    hair |= span([(top + 5, 18, 23), (top + 6, 20, 22)]) if kind == 0 else span([(top + 5, 18, 23), (top + 6, 21, 23)])
    hair -= {(23, top + 4)}
    if kind == 0:
        hair |= {(9, top + 11), (10, top + 11)}
    f.paint('hair', 'hair', hair)
    shine(f, top, 10, 21, 2)
    for c in ((17, top + 4), (20, top + 4), (12, top + 7), (13, top + 9)):
        f.darken({c})
    # 귀
    f.tone(15, top + 6, SHADE, 'skin', 'ear')
    f.tone(15, top + 7, DARK, 'skin', 'ear')
    f.tone(16, top + 7, SHADE, 'skin', 'ear')
    # 눈, 볼, 입
    f.face[(20, top + 6)] = EYE
    f.face[(21, top + 6)] = EYE
    f.face[(20, top + 7)] = SPARK
    f.face[(21, top + 7)] = EYE
    f.face[(20, top + 8)] = IRIS
    f.face[(21, top + 8)] = IRIS
    f.face[(18, top + 9)] = BLUSH
    f.face[(19, top + 9)] = BLUSH
    f.face[(22, top + 10)] = MOUTH


def sheet(kind):
    frames = []
    for row in range(3):
        for col in range(5):
            f = Frame()
            bob = 1 if col in (2, 4) else 0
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
