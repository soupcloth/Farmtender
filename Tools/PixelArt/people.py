# 사람 행인 픽셀아트: 32x32 칸, 16 PPU, 발은 맨 아래에서 2px 위(줄 29). 빛은 왼쪽 위.
# 층(피부, 머리, 상의, 하의, 신발)마다 회색조로 그려 게임에서 색을 곱해 칠한다. 모양(shape)은 전체 실루엣 (전조등 빛 받기용).
# 그림 한 장 = 가로 5칸(대기, 걷기 1~4) x 세로 3줄(정면, 뒷모습, 옆-오른쪽) = 160x96
# 실행: python Tools/PixelArt/people.py  → Assets/Sprites/Characters/People에 PNG를 덮어쓰고 미리보기(people_preview.png)를 만든다.
import os, sys
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
from pngio import write, read, scale
LAYERS = ['skin', 'hair', 'top', 'bottom', 'shoes']
O, S, B, L = 50, 150, 205, 245   # 외곽선, 그림자, 바탕, 밝은 면 (회색 값)
FOOT = 29


class Frame:
    def __init__(self):
        self.px = {l: {} for l in LAYERS}

    def set(self, layer, x, y, v):
        if 0 <= x < 32 and 0 <= y < 32:
            for l in LAYERS:   # 나중에 칠한 층이 앞 (같은 픽셀은 한 층만)
                self.px[l].pop((x, y), None)
            self.px[layer][(x, y)] = v

    def clear(self, x, y):
        for l in LAYERS:
            self.px[l].pop((x, y), None)

    def round(self, layer, x0, y0, x1, y1, bottom=True):
        # 모서리를 깎아 둥글게: 모서리 픽셀을 지우고 그 안쪽 대각선 픽셀을 외곽선으로
        corners = [(x0, y0, 1, 1), (x1, y0, -1, 1)]
        if bottom:
            corners += [(x0, y1, 1, -1), (x1, y1, -1, -1)]
        for x, y, dx, dy in corners:
            self.clear(x, y)
            self.set(layer, x + dx, y + dy, O)

    def rect(self, layer, x0, y0, x1, y1, v):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.set(layer, x, y, v)

    def box(self, layer, x0, y0, x1, y1, lit=True):
        # 외곽선 + 바탕, 오른쪽·아래는 그림자, 왼쪽은 밝게 (빛이 왼쪽 위)
        self.rect(layer, x0, y0, x1, y1, O)
        if x1 - x0 < 2 or y1 - y0 < 2:
            return
        self.rect(layer, x0 + 1, y0 + 1, x1 - 1, y1 - 1, B if lit else S)
        for y in range(y0 + 1, y1):
            self.set(layer, x1 - 1, y, S)
        for x in range(x0 + 1, x1):
            self.set(layer, x, y1 - 1, S)
        if lit:
            for y in range(y0 + 1, y1 - 1):
                self.set(layer, x0 + 1, y, L)


LEG = {0: (0, 0), 1: (1, -1), 2: (0, 0), 3: (-1, 1), 4: (0, 0)}
SWING = {0: 0, 1: -1, 2: 0, 3: 1, 4: 0}


def front(f, kind, back, step, bob):
    # kind 0 = 보통(짧은 머리, 키 28), 1 = 마른(긴 머리, 키 29)
    top = 2 - kind - bob
    cx = 16
    sw = 6 if kind == 0 else 5
    hip = top + 19
    ll, rl = LEG[step]
    # 다리와 신발
    for side, extra in ((-1, ll), (1, rl)):
        x0 = cx - 4 if side < 0 else cx
        f.box('bottom', x0, hip, x0 + 3, FOOT - 2 + max(0, extra), side < 0)
        sy = FOOT + min(0, extra)
        f.box('shoes', x0 - (1 if side < 0 else 0), sy - 2, x0 + 3 + (1 if side > 0 else 0), sy, side < 0)
    f.box('bottom', cx - sw + 1, hip - 1, cx + sw - 2, hip + 1)
    # 몸통과 팔 (팔은 다리와 반대로 흔든다)
    f.box('top', cx - sw, top + 11, cx + sw - 1, hip)
    for side, d in ((-1, SWING[step]), (1, -SWING[step])):
        ax = cx - sw - 2 if side < 0 else cx + sw - 1
        f.box('top', ax, top + 11, ax + 2, top + 16 + d, side < 0)
        f.box('skin', ax, top + 16 + d, ax + 2, top + 18 + d, side < 0)
    # 목과 머리
    f.rect('skin', cx - 1, top + 10, cx, top + 11, S)
    f.box('skin', cx - 5, top + 1, cx + 4, top + 10)
    f.round('skin', cx - 5, top + 1, cx + 4, top + 10)
    f.round('top', cx - sw, top + 11, cx + sw - 1, hip, bottom=False)   # 둥근 어깨
    if back:
        hb = top + (12 if kind == 1 else 9)
        f.box('hair', cx - 5, top, cx + 4, hb)
        f.round('hair', cx - 5, top, cx + 4, hb)
        f.set('hair', cx - 2, top + 2, L)
        f.set('hair', cx - 3, top + 3, L)
        return
    f.rect('hair', cx - 4, top, cx + 3, top, O)
    f.rect('hair', cx - 5, top + 1, cx + 4, top + 2, O)
    f.rect('hair', cx - 4, top + 1, cx + 3, top + 3, B)
    f.rect('hair', cx - 3, top + 1, cx - 1, top + 1, L)
    for y in range(top + 3, top + (12 if kind == 1 else 6)):   # 옆머리
        f.set('hair', cx - 5, y, O)
        f.set('hair', cx + 4, y, O)
        if kind == 1:
            f.set('hair', cx - 4, y, B)
            f.set('hair', cx + 3, y, S)
    f.set('skin', cx - 3, top + 6, O)     # 눈
    f.set('skin', cx + 2, top + 6, O)
    f.set('skin', cx - 1, top + 8, S)     # 입
    f.set('skin', cx, top + 8, S)


SIDE_LEG = {0: (0, 0), 1: (2, -2), 2: (0, 0), 3: (-2, 2), 4: (0, 0)}


def side(f, kind, step, bob):
    top = 2 - kind - bob
    cx = 16
    hip = top + 19
    fwd, bwd = SIDE_LEG[step]
    for off, lit in ((bwd, False), (fwd, True)):   # 뒷다리 먼저 (앞다리가 가린다)
        x0 = cx - 2 + off
        f.box('bottom', x0, hip, x0 + 3, FOOT - 2, lit)
        f.box('shoes', x0, FOOT - 2, x0 + 5, FOOT, lit)
    f.box('top', cx - 4, top + 11, cx + 3, hip)
    f.box('bottom', cx - 4, hip - 1, cx + 3, hip + 1)
    arm = {0: 0, 1: -2, 2: 0, 3: 2, 4: 0}[step]
    f.box('top', cx - 1 + arm // 2, top + 11, cx + 1 + arm // 2, top + 16)
    f.box('skin', cx - 1 + arm, top + 16, cx + 1 + arm, top + 18)
    f.rect('skin', cx, top + 10, cx + 1, top + 11, S)
    f.box('skin', cx - 4, top + 1, cx + 5, top + 10)   # 얼굴이 오른쪽
    f.round('skin', cx - 4, top + 1, cx + 5, top + 10)
    f.round('top', cx - 4, top + 11, cx + 3, hip, bottom=False)
    f.set('skin', cx + 5, top + 6, B)                  # 코
    f.set('skin', cx + 3, top + 5, O)                  # 눈
    f.set('skin', cx - 1, top + 6, S)                  # 귀
    f.rect('hair', cx - 3, top, cx + 3, top, O)
    f.rect('hair', cx - 4, top + 1, cx + 4, top + 2, O)
    f.rect('hair', cx - 3, top + 1, cx + 3, top + 3, B)
    f.rect('hair', cx - 2, top + 1, cx, top + 1, L)
    for y in range(top + 3, top + (13 if kind == 1 else 8)):   # 뒷머리
        f.set('hair', cx - 4, y, O)
        f.set('hair', cx - 3, y, S if kind == 1 else B)
        if kind == 1:
            f.set('hair', cx - 2, y, B)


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
            frames.append(f)
    return frames


def layer_image(frames, layer):
    img = [[(0, 0, 0, 0)] * 160 for _ in range(96)]
    for i, f in enumerate(frames):
        ox, oy = (i % 5) * 32, (i // 5) * 32
        for l in LAYERS:
            if layer != 'shape' and l != layer:
                continue
            for (x, y), v in f.px[l].items():
                img[oy + y][ox + x] = (255, 255, 255, 255) if layer == 'shape' else (v, v, v, 255)
    return img


LOOKS = [((236, 196, 160), (92, 62, 44), (168, 84, 70), (62, 80, 112), (70, 52, 44)),
         ((200, 150, 110), (40, 36, 36), (196, 160, 82), (78, 74, 70), (52, 50, 56)),
         ((150, 104, 74), (60, 40, 30), (120, 100, 150), (70, 90, 80), (90, 66, 50)),
         ((240, 210, 180), (180, 140, 80), (90, 130, 150), (110, 90, 70), (60, 56, 60))]

if __name__ == '__main__':
    out = os.path.join(ROOT, 'Assets', 'Sprites', 'Characters', 'People')
    os.makedirs(out, exist_ok=True)
    sheets = []
    for kind in (0, 1):
        frames = sheet(kind)
        sheets.append(frames)
        for l in LAYERS + ['shape']:
            write(os.path.join(out, 'Person%d_%s.png' % (kind, l)), 160, 96, layer_image(frames, l))
    rac_path = os.path.join(ROOT, 'Assets', 'Sprites', 'Characters', '_Pose_Racoon_idle.png')
    rows = 4
    canvas = [[(72, 98, 58, 255)] * (16 * 32) for _ in range(rows * 32)]
    for r in range(rows):
        frames, look = sheets[r % 2], LOOKS[r]
        for i, f in enumerate(frames):
            for li, l in enumerate(LAYERS):
                for (x, y), v in f.px[l].items():
                    c = look[li]
                    canvas[r * 32 + y][i * 32 + x] = tuple(int(c[k] * v / 255) for k in range(3)) + (255,)
        if rac_path:
            w, h, rac = read(rac_path)
            for y in range(32):
                for x in range(32):
                    if rac[y][x][3] > 0:
                        canvas[r * 32 + y][15 * 32 + x] = rac[y][x]
    write(os.path.join(os.path.dirname(__file__), 'people_preview.png'), 16 * 32 * 3, rows * 32 * 3, scale(canvas, 3))
    print('ok')
