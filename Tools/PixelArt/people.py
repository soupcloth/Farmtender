# 사람 행인 픽셀아트: 32x32 칸, 16 PPU, 발은 맨 아래에서 2px 위(줄 29). 빛은 왼쪽 위.
# 층(피부, 머리, 상의, 하의, 신발)마다 회색조로 그려 게임에서 색을 곱해 칠한다. 모양(shape)은 전체 실루엣 (전조등 빛 받기용).
# 그림 한 장 = 가로 5칸(대기, 걷기 1~4) x 세로 3줄(정면, 뒷모습, 옆-오른쪽) = 160x96
# 라쿤 그림과 같은 결: 부위마다 선을 두르지 않고 음영으로만 나누며, 외곽선은 전체 실루엣 가장자리에만 1px로 넣는다.
# 외곽선도 층의 색을 곱해 칠하므로 부위 색의 짙은 색(셔츠는 짙은 빨강, 신발은 짙은 갈색)이 된다.
# 실행: python Tools/PixelArt/people.py  → Assets/Sprites/Characters/People에 PNG를 덮어쓰고 미리보기(people_preview.png)를 만든다.
import os, sys
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
from pngio import write, read, scale
LAYERS = ['skin', 'hair', 'top', 'bottom', 'shoes']
O, D, S, B, L = 58, 118, 166, 212, 244   # 외곽선, 짙은 그림자, 그림자, 바탕, 밝은 면 (회색 값)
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

    def filled(self, x, y):
        return any((x, y) in self.px[l] for l in LAYERS)

    def rect(self, layer, x0, y0, x1, y1, v):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.set(layer, x, y, v)

    def part(self, layer, x0, y0, x1, y1, lit=True, round_top=False, round_bottom=False):
        # 선 없이 음영만: 바탕 + 오른쪽·아래 그림자 + 왼쪽 밝은 면 (빛이 왼쪽 위).
        # 맨 바깥 칸은 나중에 외곽선이 되므로 음영은 한 칸 안쪽에 넣는다
        self.rect(layer, x0, y0, x1, y1, B if lit else S)
        w, h = x1 - x0, y1 - y0
        if w >= 3:
            for y in range(y0, y1 + 1):
                self.set(layer, x1 - 1, y, S if lit else D)
            if lit:
                for y in range(y0, y1):
                    self.set(layer, x0 + 1, y, L)
        if h >= 3:
            for x in range(x0, x1 + 1):
                self.set(layer, x, y1 - 1, S if lit else D)
        if round_top:
            self.clear(x0, y0)
            self.clear(x1, y0)
        if round_bottom:
            self.clear(x0, y1)
            self.clear(x1, y1)

    def outline(self):
        # 실루엣 가장자리(위아래좌우 중 빈 칸에 닿은 픽셀)만 외곽선 값으로. 부위끼리 맞닿은 곳에는 선이 생기지 않는다
        edge = []
        for l in LAYERS:
            for (x, y) in self.px[l]:
                if not all(self.filled(x + dx, y + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                    edge.append((l, x, y))
        for l, x, y in edge:
            self.px[l][(x, y)] = O


LEG = {0: (0, 0), 1: (1, -1), 2: (0, 0), 3: (-1, 1), 4: (0, 0)}
SWING = {0: 0, 1: -1, 2: 0, 3: 1, 4: 0}


def head_shape(f, layer, x0, x1, top, v):
    # 둥근 머리: 맨 윗줄과 맨 아랫줄은 양쪽을 한 칸씩 깎는다
    f.rect(layer, x0 + 2, top, x1 - 2, top, v)
    f.rect(layer, x0 + 1, top + 1, x1 - 1, top + 1, v)
    f.rect(layer, x0, top + 2, x1, top + 8, v)
    f.rect(layer, x0 + 1, top + 9, x1 - 1, top + 9, v)


def front(f, kind, back, step, bob):
    # kind 0 = 보통(짧은 머리), 1 = 마른(긴 머리)
    top = 2 - kind - bob
    cx = 16
    tw = 4                            # 몸통 반폭 (어깨 폭 = 다리 두 개 폭)
    lw = 4 if kind == 0 else 3        # 다리 폭
    waist = top + 18
    ll, rl = LEG[step]
    # 다리와 신발 (두 다리는 붙여 그리고 가운데를 짙게 해 나눈다)
    for side, extra in ((-1, ll), (1, rl)):
        x0 = cx - lw if side < 0 else cx
        x1 = x0 + lw - 1
        sy = FOOT + min(0, extra)
        f.part('bottom', x0, waist + 2, x1, sy - 2 + max(0, extra), side < 0)
        f.part('shoes', x0 - (1 if side < 0 else 0), sy - 2, x1 + (1 if side > 0 else 0), sy, side < 0, round_top=True)
        seam = x1 if side < 0 else x0
        for y in range(waist + 2, sy - 2):
            f.set('bottom', seam, y, D)
    f.part('bottom', cx - tw, waist, cx + tw - 1, waist + 2)
    # 몸통 (어깨는 둥글게)
    f.part('top', cx - tw, top + 10, cx + tw - 1, waist, round_top=True)
    for x in range(cx - tw, cx + tw):   # 밑단 그림자
        f.set('top', x, waist, S)
    # 팔: 몸통에 붙이고 몸통 쪽 줄을 짙게 해 나눈다 (다리와 반대로 흔든다)
    for side, d in ((-1, SWING[step]), (1, -SWING[step])):
        ax = cx - tw - 3 if side < 0 else cx + tw
        f.part('top', ax, top + 11, ax + 2, top + 17 + d, side < 0, round_top=True)
        inner = ax + 2 if side < 0 else ax
        for y in range(top + 12, top + 17 + d):
            f.set('top', inner, y, D)
        f.part('skin', ax, top + 18 + d, ax + 2, top + 20 + d, side < 0, round_bottom=True)
    # 머리
    head_shape(f, 'skin', cx - 5, cx + 4, top, B)
    for y in range(top + 3, top + 9):
        f.set('skin', cx + 3, y, S)
    f.rect('skin', cx - 3, top + 8, cx + 2, top + 8, S)   # 턱 그림자
    if back:
        head_shape(f, 'hair', cx - 5, cx + 4, top, B)
        if kind == 0:
            f.rect('skin', cx - 3, top + 9, cx + 2, top + 9, S)   # 짧은 머리라 목덜미가 보인다
        else:
            f.rect('hair', cx - 5, top + 9, cx + 4, top + 13, B)
            f.rect('hair', cx - 4, top + 13, cx + 3, top + 13, S)
        for y in range(top + 2, top + (13 if kind == 1 else 8)):
            f.set('hair', cx + 3, y, S)
        f.rect('hair', cx - 3, top + 1, cx - 1, top + 1, L)   # 윤기
        f.set('hair', cx - 4, top + 2, L)
        return
    # 앞머리와 옆머리
    f.rect('hair', cx - 3, top, cx + 2, top, B)
    f.rect('hair', cx - 4, top + 1, cx + 3, top + 1, B)
    f.rect('hair', cx - 5, top + 2, cx + 4, top + 3, B)
    f.rect('hair', cx - 2, top + 1, cx, top + 1, L)
    f.rect('hair', cx - 1, top + 3, cx + 4, top + 3, S)   # 가르마 아래 그림자
    side_end = top + (13 if kind == 1 else 5)
    for y in range(top + 4, side_end):
        f.set('hair', cx - 5, y, B)
        f.set('hair', cx + 4, y, S)
        if kind == 1:
            f.set('hair', cx - 6, y, B)
            f.set('hair', cx + 5, y, S)
    # 눈 (2px 높이로 또렷하게), 볼 밝은 면
    for x in (cx - 3, cx + 2):
        f.set('skin', x, top + 5, O)
        f.set('skin', x, top + 6, O)
    f.set('skin', cx - 4, top + 4, L)


SIDE_LEG = {0: (0, 0), 1: (2, -2), 2: (0, 0), 3: (-2, 2), 4: (0, 0)}


def side(f, kind, step, bob):
    top = 2 - kind - bob
    cx = 16
    waist = top + 18
    fwd, bwd = SIDE_LEG[step]
    for off, lit in ((bwd, False), (fwd, True)):   # 뒷다리 먼저 (앞다리가 가린다), 뒷다리는 어둡게
        x0 = cx - 2 + off
        f.part('bottom', x0, waist + 2, x0 + 3, FOOT - 2, lit)
        f.part('shoes', x0, FOOT - 2, x0 + 4, FOOT, lit, round_top=True)
    f.part('bottom', cx - 4, waist, cx + 3, waist + 2)
    f.part('top', cx - 4, top + 10, cx + 3, waist, round_top=True)
    for x in range(cx - 4, cx + 4):
        f.set('top', x, waist, S)
    # 앞쪽 팔: 몸통 위에 겹치므로 양옆 줄을 짙게 해 몸통과 나눈다
    arm = {0: 0, 1: -2, 2: 0, 3: 2, 4: 0}[step]
    ax = cx - 1 + arm // 2
    f.rect('top', ax, top + 11, ax + 2, top + 17, B)
    for y in range(top + 11, top + 18):
        f.set('top', ax, y, D)
        f.set('top', ax + 2, y, S)
    f.set('top', ax + 1, top + 11, L)
    f.part('skin', cx - 1 + arm, top + 18, cx + 1 + arm, top + 20, round_bottom=True)
    # 머리 (얼굴이 오른쪽)
    head_shape(f, 'skin', cx - 5, cx + 4, top, B)
    f.rect('skin', cx - 2, top + 8, cx + 3, top + 8, S)   # 턱 그림자
    f.set('skin', cx + 5, top + 5, B)                      # 코
    f.set('skin', cx + 5, top + 6, S)
    for y in (top + 5, top + 6):
        f.set('skin', cx + 2, y, O)                        # 눈
    f.set('skin', cx - 1, top + 5, S)                      # 귀
    f.set('skin', cx - 1, top + 6, S)
    # 머리카락: 정수리와 뒤통수
    f.rect('hair', cx - 3, top, cx + 2, top, B)
    f.rect('hair', cx - 4, top + 1, cx + 3, top + 1, B)
    f.rect('hair', cx - 5, top + 2, cx + 4, top + 3, B)
    f.rect('hair', cx - 2, top + 1, cx, top + 1, L)
    f.rect('hair', cx + 1, top + 3, cx + 4, top + 3, S)
    back_end = top + (13 if kind == 1 else 8)
    for y in range(top + 4, back_end):
        f.set('hair', cx - 5, y, B)
        f.set('hair', cx - 4, y, B)
        f.set('hair', cx - 3, y, S)
        if kind == 1:
            f.set('hair', cx - 6, y, B)
    if kind == 0:
        f.set('hair', cx - 2, top + 4, S)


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
    preview = os.path.join(os.path.dirname(__file__), 'people_preview.png')
    if '--preview' in sys.argv:   # 미리보기만: --preview <파일>
        out, preview = None, sys.argv[sys.argv.index('--preview') + 1]
    sheets = []
    for kind in (0, 1):
        frames = sheet(kind)
        sheets.append(frames)
        if out:
            os.makedirs(out, exist_ok=True)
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
    write(preview, 16 * 32 * 4, rows * 32 * 4, scale(canvas, 4))
    print('ok')
