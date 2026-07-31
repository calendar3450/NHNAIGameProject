# -*- coding: utf-8 -*-
"""Generate the reward chest sprite (room-clear reward pickup).

Single static 32x32 sprite: closed wooden chest with gold straps and a
gold lock plate. The chest disappears the moment it is opened, so no
open-lid frames are needed. Usage: python3 make_reward_chest.py <out_dir>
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

W = H = 32
PAD_TOP = 9
GRID = (['.' * W] * PAD_TOP
        + CHEST
        + ['.' * W] * (H - PAD_TOP - len(CHEST)))
assert len(GRID) == H, len(GRID)
assert all(len(r) == W for r in GRID), [len(r) for r in GRID]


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
write_png(os.path.join(out_dir, 'preview_reward_chest.png'),
          upscale(to_pixels(GRID), 10), W * 10, H * 10)
print('done')
