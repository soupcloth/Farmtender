# 바닥 픽셀아트(잔디, 아스팔트, 꾸밈) 생성기. 표준 파이썬만 쓴다.
# 실행: python Tools/PixelArt/ground_tiles.py  → Assets/Sprites/Environment/Grass, Road에 PNG를 덮어쓰고 미리보기(preview.png)를 만든다.
# 색(GP, AP)과 밀도를 바꾼 뒤 다시 돌리고, Unity에서 Setup Test Scene을 다시 실행한다. (.meta는 그대로 두면 된다)
import random, math, os, sys
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
from pngio import read, write, scale
N = 64  # 이어지는(감싸는) 바탕 크기 = 4x4 타일

def noise(seed, cells):
    # 감싸는 값 노이즈 (부드러운 큰 얼룩)
    r = random.Random(seed); g = [[r.random() for _ in range(cells)] for _ in range(cells)]
    def at(x, y):
        fx, fy = x * cells / N, y * cells / N; x0, y0 = int(fx), int(fy); tx, ty = fx - x0, fy - y0
        tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty)
        a = g[y0 % cells][x0 % cells]; b = g[y0 % cells][(x0 + 1) % cells]
        c = g[(y0 + 1) % cells][x0 % cells]; d = g[(y0 + 1) % cells][(x0 + 1) % cells]
        return (a * (1 - tx) + b * tx) * (1 - ty) + (c * (1 - tx) + d * tx) * ty
    return at

# 두 색으로 나누되 경계는 바둑판 점으로 섞는다 (픽셀아트 디더링, 띠 모양 윤곽이 생기지 않게)
def two(v, th, x, y, lo, hi):
    if abs(v - th) < 0.025: return hi if (x + y) % 2 == 0 else lo
    return lo if v < th else hi

# ── 잔디: 캐릭터처럼 채도를 낮춘 올리브 초록. 빛은 왼쪽 위 ──
GP = [(44, 62, 41), (55, 77, 47), (67, 92, 54), (81, 107, 60), (99, 124, 69), (121, 143, 82)]
def grass(seed):
    r = random.Random(seed); big = noise(seed, 4); mid = noise(seed + 1, 8)
    t = [[0] * N for _ in range(N)]
    for y in range(N):
        for x in range(N):
            v = big(x, y) * 0.65 + mid(x, y) * 0.35
            t[y][x] = two(v, 0.55, x, y, 2, 3)
    # 옅은 결: 한두 칸짜리 짧은 잎 (밝은 끝 + 한 칸 아래 어두운 밑동)
    for _ in range(int(N * N * 0.035)):
        x, y = r.randrange(N), r.randrange(N); tone = t[y][x]
        t[y][x] = min(5, tone + 1); t[(y + 1) % N][x] = max(0, tone - 1)
    # 풀 포기: 잎 2~3가닥, 가운데가 높고 끝이 밝다. 잎마다 밑동 그림자
    for _ in range(int(N * N * 0.008)):
        cx, cy = r.randrange(N), r.randrange(N); tone = t[cy][cx]
        for b, h in r.choice([[(-1, 2), (0, 3), (1, 2)], [(-1, 2), (1, 3)], [(0, 2), (1, 3), (2, 2)]]):
            for k in range(h): t[(cy - k) % N][(cx + b) % N] = min(5, tone + (2 if k == h - 1 else 1))
            t[(cy + 1) % N][(cx + b) % N] = max(0, tone - 1)
    return [[GP[v] for v in row] for row in t]

# ── 아스팔트: 푸른빛이 도는 짙은 회색, 잔돌 알갱이와 옅은 얼룩 ──
AP = [(46, 48, 53), (54, 56, 62), (61, 63, 69), (69, 71, 77), (80, 82, 87), (95, 96, 100)]
def asphalt(seed):
    r = random.Random(seed); big = noise(seed, 3); mid = noise(seed + 1, 8)
    t = [[0] * N for _ in range(N)]
    for y in range(N):
        for x in range(N):
            v = big(x, y) * 0.55 + mid(x, y) * 0.45
            t[y][x] = two(v, 0.42, x, y, 1, 2)
    for _ in range(int(N * N * 0.09)):               # 잔돌: 밝은 점 + 오른쪽 아래 그림자
        x, y = r.randrange(N), r.randrange(N)
        t[y][x] = min(5, t[y][x] + r.choice((1, 2, 2)))
        if r.random() < 0.5: t[(y + 1) % N][(x + 1) % N] = max(0, t[(y + 1) % N][(x + 1) % N] - 1)
    for _ in range(int(N * N * 0.05)):               # 어두운 틈
        x, y = r.randrange(N), r.randrange(N); t[y][x] = 0
    return [[AP[v] for v in row] for row in t]

K = N // 16
def cut(img):
    return [[[row[c * 16:(c + 1) * 16] for row in img[rr * 16:(rr + 1) * 16]] for c in range(K)] for rr in range(K)]

# ── 꾸밈(투명 바탕): 풀 포기, 꽃, 아스팔트 균열·땜질 ──
T = (0, 0, 0, 0)
def blank(): return [[T] * 16 for _ in range(16)]
def put(img, x, y, c): 
    if 0 <= x < 16 and 0 <= y < 16: img[y][x] = c + (255,)
def tuft(img, x, y, wide):
    for b, h in ([(-2, 2), (0, 4), (2, 3)] if wide else [(-1, 3), (1, 2)]):
        for k in range(h): put(img, x + b, y - k, GP[4] if k == h - 1 else GP[3])
        put(img, x + b, y - h + 1, GP[5] if h >= 3 else GP[4])
    for b in range(-3 if wide else -2, 4 if wide else 3): put(img, x + b, y + 1, GP[0])
def flower(img, x, y, petal, shade):
    put(img, x, y + 1, GP[3]); put(img, x, y + 2, GP[3]); put(img, x - 1, y + 3, GP[0]); put(img, x, y + 3, GP[0]); put(img, x + 1, y + 3, GP[0])
    put(img, x - 1, y, petal); put(img, x + 1, y, shade); put(img, x, y - 1, petal); put(img, x, y + 1, shade); put(img, x, y, (214, 178, 84))
def crack(img, pts):
    for x, y in pts: put(img, x, y, AP[0])
    for x, y in pts:
        if (x + 1, y) not in pts: put(img, x + 1, y, AP[3]) if img[y][min(15, x + 1)] == T else None
details = {}
d = blank(); tuft(d, 7, 10, True); details['GrassDetail_00'] = d
d = blank(); tuft(d, 5, 8, False); tuft(d, 11, 13, False); details['GrassDetail_01'] = d
d = blank(); tuft(d, 8, 11, False); details['GrassDetail_02'] = d
d = blank(); flower(d, 7, 7, (222, 218, 205), (176, 172, 162)); details['GrassDetail_03'] = d
d = blank(); flower(d, 9, 8, (196, 150, 160), (150, 108, 120)); tuft(d, 4, 12, False); details['GrassDetail_04'] = d
d = blank(); crack(d, [(3, 4), (4, 5), (5, 5), (6, 6), (7, 7), (7, 8), (8, 9), (9, 9), (10, 10)]); details['RoadDetail_00'] = d
d = blank(); crack(d, [(11, 3), (10, 4), (10, 5), (9, 6), (8, 6), (8, 7), (7, 8), (6, 8), (6, 9), (8, 8), (9, 8)]); details['RoadDetail_01'] = d
d = blank()
for y in range(5, 11):                              # 땜질한 자리: 조금 더 짙은 네모
    for x in range(4, 12): put(d, x, y, AP[1] if (x + y) % 5 else AP[0])
for x in range(4, 12): put(d, x, 4, AP[3])
details['RoadDetail_02'] = d

# ── 도로 페인트 (횡단보도, 정지선, 주차선): 순수 흰색이 아닌 누런 회백색, 군데군데 벗겨져 아스팔트가 보인다 ──
# 32x32 이어지는 그림. 게임에서는 선 크기만큼 반복해서 깐다 (SpriteRenderer Tiled)
def road_paint(seed):
    r = random.Random(seed); n = noise(seed, 4)
    PAINT = [(206, 200, 186), (220, 214, 200), (230, 225, 212)]
    img = [[(0, 0, 0, 0)] * 32 for _ in range(32)]
    for y in range(32):
        for x in range(32):
            v = n(x * 2, y * 2)
            img[y][x] = PAINT[1 if v < 0.62 else 2 if v < 0.75 else 0] + (255,)
    for _ in range(14):                                  # 벗겨진 자리: 1~3픽셀 덩어리 (투명)
        x, y = r.randrange(32), r.randrange(32)
        for dx, dy in [(0, 0)] + [(r.choice((-1, 0, 1)), r.choice((-1, 0, 1))) for _ in range(r.randint(0, 2))]:
            img[(y + dy) % 32][(x + dx) % 32] = (0, 0, 0, 0)
    for _ in range(20):                                  # 때 묻은 점
        x, y = r.randrange(32), r.randrange(32)
        if img[y][x][3]: img[y][x] = PAINT[0] + (255,)
    return img

if __name__ == '__main__':
    env = os.path.join(ROOT, 'Assets', 'Sprites', 'Environment')
    G = grass(7); A = asphalt(11)
    for name, img in (('Grass', G), ('Asphalt', A)):
        tiles = cut(img)
        for rr in range(K):
            for c in range(K):
                write(os.path.join(env, 'Grass' if name == 'Grass' else 'Road', '%s_%02d.png' % (name, rr * K + c)), 16, 16, [[p + (255,) for p in row] for row in tiles[rr][c]])
    write(os.path.join(env, 'Road', 'RoadPaint.png'), 32, 32, road_paint(21))
    for name, img in details.items(): write(os.path.join(env, 'Grass' if name.startswith('Grass') else 'Road', name + '.png'), 16, 16, img)

    # 미리보기: 잔디 위에 도로, 꾸밈 몇 개, 너구리 (4배)
    W, Hh = 15, 9
    canvas = [[(0, 0, 0, 255)] * (W * 16) for _ in range(Hh * 16)]
    for ty in range(Hh):
        for tx in range(W):
            road = 6 <= tx <= 10
            src = A if road else G
            for y in range(16):
                for x in range(16):
                    canvas[ty * 16 + y][tx * 16 + x] = src[(ty * 16 + y) % N][(tx * 16 + x) % N] + (255,)
    def overlay(img, ox, oy):
        for y, row in enumerate(img):
            for x, p in enumerate(row):
                if p[3] > 0 and 0 <= oy + y < len(canvas) and 0 <= ox + x < len(canvas[0]): canvas[oy + y][ox + x] = p[:3] + (255,)
    for name, (tx, ty) in [('GrassDetail_00', (1, 1)), ('GrassDetail_03', (3, 2)), ('GrassDetail_01', (2, 6)), ('GrassDetail_04', (12, 3)), ('GrassDetail_02', (13, 7)), ('RoadDetail_00', (7, 2)), ('RoadDetail_02', (9, 6)), ('RoadDetail_01', (8, 4))]:
        overlay(details[name], tx * 16, ty * 16)
    w, h, rac = read(os.path.join(ROOT, 'Assets', 'Sprites', 'Characters', '_Pose_Racoon_idle.png'))
    overlay(rac, 3 * 16, 3 * 16); overlay(rac, 11 * 16, 5 * 16)
    write(os.path.join(os.path.dirname(__file__), 'preview.png'), W * 16 * 4, Hh * 16 * 4, scale(canvas, 4))
    print('ok')
