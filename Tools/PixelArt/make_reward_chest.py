# -*- coding: utf-8 -*-
"""Generate the reward chest sprites (room-clear reward pickup).

32x32 sprites: closed wooden chest with gold straps and a gold lock
plate, plus a 3-frame opening animation (lid lifts, treasure glints,
sparkles) played when the player walks up to the chest. Frames are
emitted as separate single-sprite PNGs so the Resources copies need no
sheet-slicing meta. Usage: python3 make_reward_chest.py <out_dir>
"""
import zlib, struct, os, sys

PALETTE = {
    '.': None,
    'O': (26, 28, 44),       # outline (project standard)
    'w': (105, 62, 36),      # dark wood shade
    'W': (146, 92, 52),      # wood body
    'L': (186, 128, 74),     # wood highlight
    'G': (255, 200, 82),     # gold strap / plate
    'g': (184, 132, 42),     # dark gold
    'Y': (255, 238, 168),    # gold highlight
    'K': (58, 38, 24),       # keyhole recess
}

CHEST = [
    "........OOOOOOOOOOOOOOOO........",
    "......OOLLLLLLLLLLLLLLLLOO......",
    ".....OLLWWWWWWWWWWWWWWWWLLO.....",
    "....OLWWWWWWWWWWWWWWWWWWWWLO....",
    "....OLWYGWWWWWWWWWWWWWWGGWLO....",
    "....OLWGGWWWWWWWWWWWWWWGGWLO....",
    "....OGYYGGGGGGGGGGGGGGGGGGGO....",
    "....OgggggggggGGGGgggggggggO....",
    "....OwWYGWWWWWGYYGWWWWWGGWwO....",
    "....OwWGGWWWWWGKKGWWWWWGGWwO....",
    "....OwWGGWWWWWGKKGWWWWWGGWwO....",
    "....OwWGGWWWWWGGGGWWWWWGGWwO....",
    "....OwWGGWWwWWWWWWWWwWWGGWwO....",
    "....OwWGGWWWWWWWWWWWWWWGGWwO....",
    "....OwwGGwwwwwwwwwwwwwwGGwwO....",
    "....OggggggggggggggggggggggO....",
    "....OOOOOOOOOOOOOOOOOOOOOOOO....",
]

# 몸통(테두리 띠 포함, CHEST[6:])은 모든 프레임에서 동일하고 뚜껑 6줄만 갈아 끼운다.
BODY = CHEST[6:]

# 1프레임: 뚜껑이 살짝 들려 내부 어둠이 한 줄 보인다.
LID_OPEN_1 = [
    "................................",
    "........OOOOOOOOOOOOOOOO........",
    "......OOLLLLLLLLLLLLLLLLOO......",
    "....OLLWWWWWWWWWWWWWWWWWWLLO....",
    "....OOOOOOOOOOOOOOOOOOOOOOOO....",
    "....OKKKKKKKKKKKKKKKKKKKKKKO....",
]

# 2프레임: 뚜껑이 뒤로 넘어가며 내부의 금붙이가 어른거린다.
LID_OPEN_2 = [
    "........OOOOOOOOOOOOOOOO........",
    "......OOLLLLLLLLLLLLLLLLOO......",
    "....OOOOOOOOOOOOOOOOOOOOOOOO....",
    "................................",
    "....OKKKKKKKKKKKKKKKKKKKKKKO....",
    "....OKKGYYGKKKGYGKKKGYYGKKKO....",
]

# 3프레임: 완전 개방 — 뚜껑 안쪽이 보이고 보물빛이 반짝인다.
LID_OPEN_3 = [
    "......Y.....Y......Y.....Y......",
    "........OOOOOOOOOOOOOOOO........",
    "......OOwwwwwwwwwwwwwwwwOO......",
    "....OOOOOOOOOOOOOOOOOOOOOOOO....",
    "....OKGGYYGGKKGYYGKKGGYYGGKO....",
    "....OKKGYYGKKKGYGKKKGYYGKKKO....",
]

W = H = 32
PAD_TOP = 9


def compose(lid_rows):
    grid = (['.' * W] * PAD_TOP
            + lid_rows + BODY
            + ['.' * W] * (H - PAD_TOP - len(lid_rows) - len(BODY)))
    assert len(grid) == H, len(grid)
    assert all(len(r) == W for r in grid), [len(r) for r in grid]
    return grid


GRID = compose(CHEST[:6])
OPEN_GRIDS = [compose(lid) for lid in (LID_OPEN_1, LID_OPEN_2, LID_OPEN_3)]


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

write_png(os.path.join(out_dir, 'reward_chest.png'), to_pixels(GRID), W, H)
for i, grid in enumerate(OPEN_GRIDS, start=1):
    write_png(os.path.join(out_dir, f'reward_chest_open_{i}.png'),
              to_pixels(grid), W, H)

# 프리뷰: 닫힘 + 개봉 3프레임 가로 스트립 (10배 확대, 4px 간격)
k, gap = 10, 4
frames = [GRID] + OPEN_GRIDS
pw = (W * k + gap) * len(frames) - gap
preview = [[None] * pw for _ in range(H * k)]
for i, frame in enumerate(frames):
    up = upscale(to_pixels(frame), k)
    x0 = i * (W * k + gap)
    for y in range(H * k):
        for x in range(W * k):
            preview[y][x0 + x] = up[y][x]
write_png(os.path.join(out_dir, 'preview_reward_chest.png'), preview, pw, H * k)
print('done')
