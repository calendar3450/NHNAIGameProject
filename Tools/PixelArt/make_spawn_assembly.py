# -*- coding: utf-8 -*-
"""Generate the enemy spawn assembly sprites (room-entry summon effect).

32x32 frames: temple rubble rises from the cracked floor and stacks into a
rough stone figure, gold rune seams ignite, then the assembly flashes as the
enemy takes its place. Frames are emitted as separate single-sprite PNGs so
the Resources copies need no sheet-slicing meta.
Usage: python3 make_spawn_assembly.py <out_dir>
"""
import zlib, struct, os, sys

PALETTE = {
    '.': None,
    'O': (26, 28, 44),       # outline (project standard)
    'd': (72, 76, 92),       # dark stone shade
    's': (108, 114, 130),    # stone body
    'S': (150, 157, 172),    # stone highlight
    'h': (192, 198, 210),    # bright edge
    'm': (96, 130, 84),      # moss accent
    'G': (255, 200, 82),     # gold rune seam
    'Y': (255, 238, 168),    # bright glow
    'u': (170, 164, 150),    # dust mote
}

W = H = 32
GROUND_Y = 27   # 돌이 내려앉는 바닥 기준선 (row index)

# 최종 조립 형태: 바닥 3덩이 + 몸통 2덩이 + 머리 1덩이 + 틈 메움 2덩이.
# (final_x, final_y, w, h, start_x) — 시작은 바닥에 흩어진 상태(밑변을 GROUND_Y에 붙임).
STONES = [
    (8,  23, 6, 4, 1),      # base-left
    (13, 22, 7, 5, 24),     # base-center
    (19, 23, 5, 4, 12),     # base-right
    (10, 17, 6, 5, 5),      # mid-left
    (15, 16, 7, 6, 19),     # mid-right
    (12, 10, 8, 6, 9),      # head
    (9,  20, 4, 3, 27),     # filler-left
    (18, 19, 5, 3, 3),      # filler-right
]

# 흩어진 돌 위에 이끼가 앉아 있던 흔적 — 돌 인덱스: (dx, dy) 오프셋
MOSS = {0: [(1, 0), (2, 0)], 2: [(3, 0)], 5: [(1, 0), (5, 1)]}

# 조립 완료 시 골드 룬 시임이 지나는 틈 위치 (프레임 4~5)
RUNE_SEAMS = [
    (12, 22), (13, 22), (18, 22), (19, 22),      # 바닥층 이음매
    (11, 16), (14, 16), (17, 15), (20, 16),      # 몸통 이음매
    (13, 9), (15, 9), (17, 9), (14, 13), (16, 13),  # 머리 둘레
]

# 프레임별 조립 진행도 t와 부양 오프셋(음수 = 위로 떠 있음)
FRAMES = [
    (0.0, 0),    # 1: 바닥 균열 + 흩어진 돌
    (0.4, -2),   # 2: 돌이 떠오르며 모임
    (0.75, -1),  # 3: 거의 쌓임 — 틈새로 첫 빛
    (1.0, 0),    # 4: 조립 완료 + 룬 시임 점화
    (1.0, 0),    # 5: 완성 섬광 (적 등장 직전)
]


def smoothstep(t):
    return t * t * (3.0 - 2.0 * t)


def blank():
    return [['.'] * W for _ in range(H)]


def put(grid, x, y, ch):
    if 0 <= x < W and 0 <= y < H:
        grid[y][x] = ch


def stamp_stone(grid, x, y, w, h):
    # 1px 윤곽 → 몸통 → 상단/좌측 하이라이트 → 하단 셰이드
    for yy in range(y - 1, y + h + 1):
        for xx in range(x - 1, x + w + 1):
            edge = yy in (y - 1, y + h) or xx in (x - 1, x + w)
            if edge:
                put(grid, xx, yy, 'O')
    for yy in range(y, y + h):
        for xx in range(x, x + w):
            put(grid, xx, yy, 's')
    for xx in range(x, x + w):
        put(grid, xx, y, 'S')
    for yy in range(y, y + h):
        put(grid, x, yy, 'S')
    for xx in range(x + 1, x + w):
        put(grid, xx, y + h - 1, 'd')


def stone_pos(index, t, hover):
    fx, fy, w, h, sx = STONES[index]
    start_y = GROUND_Y - h
    e = smoothstep(t)
    x = round(sx + (fx - sx) * e)
    y = round(start_y + (fy - start_y) * e) + (hover if 0.0 < t < 1.0 else 0)
    return x, y, w, h


def compose(frame_index):
    t, hover = FRAMES[frame_index]
    grid = blank()

    # 바닥 균열 — 소환이 시작된 자리 표시 (모든 프레임 공통)
    for xx, ch in ((10, 'O'), (13, 'd'), (16, 'O'), (19, 'd'), (22, 'O')):
        put(grid, xx, GROUND_Y + 1, ch)
    for xx in (12, 15, 18, 21):
        put(grid, xx, GROUND_Y + 2, 'd')

    # 돌덩이 — 아래층(그림 뒤)부터 머리(그림 앞) 순서로 겹쳐 찍는다
    for index in range(len(STONES)):
        x, y, w, h = stone_pos(index, t, hover)
        stamp_stone(grid, x, y, w, h)
        for dx, dy in MOSS.get(index, ()):
            put(grid, x + dx, y + dy, 'm')

    # 떠오르는 동안의 먼지 입자 (결정적 배치)
    if 0.0 < t < 1.0:
        for i, (dx, dy) in enumerate(((4, 2), (26, 4), (7, 8), (24, 10), (15, 3))):
            put(grid, dx, GROUND_Y - dy - frame_index, 'u' if i % 2 == 0 else 'S')

    # 틈새 빛 → 룬 시임 점화
    if frame_index == 2:
        for x, y in RUNE_SEAMS[:4]:
            put(grid, x, y, 'G')
    elif frame_index >= 3:
        for x, y in RUNE_SEAMS:
            put(grid, x, y, 'G' if frame_index == 3 else 'Y')

    # 5프레임: 완성 섬광 — 사방 스파크
    if frame_index == 4:
        for x, y in ((16, 4), (5, 12), (27, 12), (7, 24), (25, 24), (16, 7)):
            put(grid, x, y, 'Y')
        for x, y in ((11, 6), (21, 6), (4, 18), (28, 18)):
            put(grid, x, y, 'G')

    return [''.join(row) for row in grid]


def write_png(path, pixels, w, h):
    raw = b''.join(b'\x00' + b''.join(
        bytes(px) + b'\xff' if px else b'\x00\x00\x00\x00'
        for px in row) for row in pixels)

    def chunk(tag, data):
        c = tag + data
        return struct.pack('>I', len(data)) + c + struct.pack('>I', zlib.crc32(c))

    png = (b'\x89PNG\r\n\x1a\n'
           + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0))
           + chunk(b'IDAT', zlib.compress(raw, 9))
           + chunk(b'IEND', b''))
    with open(path, 'wb') as f:
        f.write(png)


def to_pixels(grid):
    return [[PALETTE[ch] for ch in row] for row in grid]


def upscale(pixels, k):
    return [[px for px in row for _ in range(k)] for row in pixels for _ in range(k)]


out_dir = sys.argv[1]
os.makedirs(out_dir, exist_ok=True)

GRIDS = [compose(i) for i in range(len(FRAMES))]
for i, grid in enumerate(GRIDS, start=1):
    write_png(os.path.join(out_dir, f'spawn_build_{i}.png'), to_pixels(grid), W, H)

# 프리뷰: 5프레임 가로 스트립 (10배 확대, 4px 간격)
k, gap = 10, 4
pw = (W * k + gap) * len(GRIDS) - gap
preview = [[None] * pw for _ in range(H * k)]
for i, frame in enumerate(GRIDS):
    up = upscale(to_pixels(frame), k)
    x0 = i * (W * k + gap)
    for y in range(H * k):
        for x in range(W * k):
            preview[y][x0 + x] = up[y][x]
write_png(os.path.join(out_dir, 'preview_spawn_assembly.png'), preview, pw, H * k)
print('done')
