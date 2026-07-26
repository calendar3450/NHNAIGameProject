# -*- coding: utf-8 -*-
"""Generate crumbling stone temple wall tiles (20x20 each, 6-tile strip 120x20).

Tiles: wall_full, wall_cracked, wall_mossy, wall_broken, wall_pillar, wall_doorless.
Mortar lines are fixed at y=6 and y=13 so bricks continue across adjacent tiles.
Usage: python make_temple_walls.py <out_dir>
"""
import zlib, struct, os, sys

PALETTE = {
    '.': None,               # transparent
    'O': (26, 28, 44),       # outline / deepest dark
    'G': (150, 150, 165),    # stone highlight
    'g': (112, 112, 128),    # stone mid
    'd': (78, 78, 94),       # stone shadow
    'c': (48, 48, 62),       # mortar / crack / deep seam
    'm': (100, 125, 64),     # moss (olive)
    'n': (66, 86, 47),       # moss dark
    's': (170, 145, 100),    # sand / dust highlight
}

# Brick layout shared by every tile:
#   course A rows 0-5  (vertical joint x=9)
#   mortar   row 6
#   course B rows 7-12 (vertical joints x=4, x=14)
#   mortar   row 13
#   course C rows 14-18 (vertical joint x=9), row 19 = ground seam

WALL_FULL = [
    "GGGGGGGGGcGGGGGGGGGG",
    "gggggggggcgggggggggg",
    "gggggggggcggggggGggg",
    "gggggggggcgggggggggg",
    "ggdggggggcggggggdggg",
    "dddddddddcdddddddddd",
    "cccccccccccccccccccc",
    "GGGGcGGGGGGGGGcGGGGG",
    "ggggcgggggggggcggggg",
    "ggGgcgggggggggcggggg",
    "ggggcggggdggggcggggg",
    "ggggcgggggggggcggggg",
    "ddddcdddddddddcddddd",
    "cccccccccccccccccccc",
    "GGGGGGGGGcGGGGGGGGGG",
    "gggggggggcgggggggggg",
    "ggggGggggcggggggdggg",
    "gggggggggcgggggggggg",
    "dddddddddcdddddddddd",
    "cccccccccccccccccccc",
]

WALL_CRACKED = [
    "GGGcGGGGGcGGGcGGGGGG",
    "ggggcggggcgggOgggggg",
    "gggggggggcggcgggGggg",
    "gggggggggcggOggggggg",
    "ggdggggggcgggcggdggg",
    "dddddddddcdddcdddddd",
    "cccccccccccccccccccc",
    "GGGGcGGGGGGGcGcGGGGG",
    "ggggcggggggOggcggggg",
    "ggGgcggggggcggcggggg",
    "ggggcggggdggOgcggggg",
    "ggggcgggggggcgcggggg",
    "ddddcddddddddccddddd",
    "cccccccccccccccccccc",
    "GGGGGGGGGcGcGGGGGGGG",
    "gggggggggcOggggggggg",
    "ggggGggggccgggggdggg",
    "gggggggggcgcgggggggg",
    "dddddddddcdcdddddddd",
    "cccccccccccccccccccc",
]

WALL_MOSSY = [
    "GGGGGGGGGcGGGGGGGGGG",
    "gggggggggcgggggggggg",
    "gggggggggcggggggGggg",
    "gggggggggcgggggggggg",
    "ggdggggggcggggggdggg",
    "dddmmddddcdddddddddd",
    "ccmmmmcccccccccccccc",
    "GGGnnGGGGGGGGGcGGGGG",
    "gggmcgggggggggcggggg",
    "ggGgcgggggggggcggggg",
    "ggggcggggdggggcggmmg",
    "ggggcgggggggggcggnmg",
    "ddddcdddddddddcddddd",
    "ccccccccccccmmmmcccc",
    "GGGGGGGGGcGGGnnGGGGG",
    "mmgggggggcgggngggggg",
    "mmmmGggggcggggggdggg",
    "mnmnmggggcggggggmmmg",
    "nnnnnndddcdddddnnndd",
    "cnnncccccccccccccccc",
]

WALL_BROKEN = [
    "....................",
    "....................",
    "....GsGG............",
    "....gggg....GGsG....",
    "GGsGgggg....gggg....",
    "dddddddd....ddddGsGG",
    "ccccccccGGsGcccccccc",
    "GGGGcGGGcGGGGGcGGGGG",
    "ggggcgggOgggggcggggg",
    "ggGgcgggggggggcggggg",
    "ggggcggggdggggcggggg",
    "ggggcgggggggggcggggg",
    "ddddcdddddddddcddddd",
    "cccccccccccccccccccc",
    "GGGGGGGGGcGGGGGcGGGG",
    "gggggggggcggggcggggg",
    "ggggGggggcggggcgdggg",
    "gggggggggcgggggggggg",
    "dddddddddcdddddddddd",
    "cccccccccccccccccccc",
]

WALL_PILLAR = [
    "...OOOOOOOOOOOOOO...",
    "...OGGGGGGGGGGGGO...",
    "...OGggggggggggdO...",
    "...OddddddddddddO...",
    "...OOOOOOOOOOOOOO...",
    ".....OGggggggdO.....",
    ".....OdccccccdO.....",
    ".....OGggggggdO.....",
    ".....OGgggcggdO.....",
    ".....OGggggggdO.....",
    ".....OGggcgggdO.....",
    ".....OGggggggdO.....",
    ".....OGggggggdO.....",
    ".....OdccccccdO.....",
    ".....OGggggggdO.....",
    ".....OGnggggmdO.....",
    "...OOOOOOOOOOOOOO...",
    "...OGgggggggggmdO...",
    "...OddddddddddddO...",
    "...OOOOOOOOOOOOOO...",
]

WALL_DOORLESS = [
    "GGGGGGGGGcGGGGGGGGGG",
    "gggggggggcgcgggggggg",
    "gggggggcOOcOcggggggg",
    "gggggggcOOOOcggggggg",
    "gggggggGOOOOdggggggg",
    "dddddddGOOOOdddddddd",
    "ccccccOOOOOOOOcccccc",
    "GGGGcGOOOOOOOOcGGGGG",
    "ggggcGOOOOOOOOcggggg",
    "ggGgcgOOOOOOOOcggggg",
    "ggggcGOOOOOOOOcggggg",
    "ggggcgOOOOOOOOdggggg",
    "ddddcdOOOOOOOOcddddd",
    "cccccccOOOOOOccccccc",
    "GGGGGGGOOOOOOcGGGGGG",
    "gggggggOOOOOOdgggggg",
    "ggggGggOOOOOOdgggggg",
    "gggggsgOOOOOOdgsgggg",
    "dddddsdOOOOOOcdsdddd",
    "cccccccOOOOOOccccccc",
]

TILES = [
    ('wall_full', WALL_FULL),
    ('wall_cracked', WALL_CRACKED),
    ('wall_mossy', WALL_MOSSY),
    ('wall_broken', WALL_BROKEN),
    ('wall_pillar', WALL_PILLAR),
    ('wall_doorless', WALL_DOORLESS),
]

W = H = 20
for name, g in TILES:
    assert len(g) == H, (name, len(g))
    for i, r in enumerate(g):
        assert len(r) == W, (name, i, len(r))
        assert all(ch in PALETTE for ch in r), (name, i, r)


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

# --- sheet: horizontal strip 120x20 ---
sheet = []
for y in range(H):
    row = []
    for _, g in TILES:
        row.extend(PALETTE[ch] for ch in g[y])
    sheet.append(row)
write_png(os.path.join(out_dir, 'temple_wall_sheet.png'), sheet, W * len(TILES), H)

# --- per-tile 12x previews ---
K = 12
for name, g in TILES:
    write_png(os.path.join(out_dir, 'preview_' + name + '.png'),
              upscale(to_pixels(g), K), W * K, H * K)

# --- all tiles side by side with gaps ---
gap = 6
pw = (W * K + gap) * len(TILES) - gap
preview = [[None] * pw for _ in range(H * K)]
for i, (_, g) in enumerate(TILES):
    up = upscale(to_pixels(g), K)
    x0 = i * (W * K + gap)
    for y in range(H * K):
        for x in range(W * K):
            preview[y][x0 + x] = up[y][x]
write_png(os.path.join(out_dir, 'preview_all.png'), preview, pw, H * K)

# --- seam check: tiles butted together with no gap ---
SEAM = ['wall_full', 'wall_cracked', 'wall_mossy', 'wall_full', 'wall_broken', 'wall_full']
tile_map = dict(TILES)
seam = []
for y in range(H):
    row = []
    for name in SEAM:
        row.extend(PALETTE[ch] for ch in tile_map[name][y])
    seam.append(row)
write_png(os.path.join(out_dir, 'preview_seam.png'),
          upscale(seam, 8), W * len(SEAM) * 8, H * 8)

print('done')
