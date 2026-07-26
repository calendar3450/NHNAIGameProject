# -*- coding: utf-8 -*-
"""Generate crumbling stone temple floor tiles (20x20 each, 6-tile strip).

Shared joint skeleton (all six tiles):
  - horizontal mortar rows: y=0, y=6, y=13 (y=0 wraps against y=19 of the
    tile above, giving a single 1px joint line every 20px)
  - vertical joints per course, offset like real flagstone:
      course A (rows 1-5):   x=7,  x=15
      course B (rows 7-12):  x=3,  x=12
      course C (rows 14-19): x=8,  x=17
  Slabs wrap across the left/right tile border so horizontal tiling is
  seamless (no vertical joint sits on the border).
"""
import zlib, struct, os, sys

PALETTE = {
    '.': None,               # transparent (unused on floor tiles)
    'O': (26, 28, 44),       # deepest dark (crack cores only)
    'G': (108, 108, 128),    # stone highlight (very sparing)
    'g': (80, 80, 99),       # stone mid
    'd': (56, 56, 73),       # stone dark (base floor colour)
    'c': (34, 34, 48),       # mortar / crack / deep seam
    'm': (52, 72, 58),       # moss (dark teal — kept apart from the soldier's olive)
    'n': (40, 54, 46),       # moss dark
    's': (132, 112, 80),     # sand / dust
}

FLAGSTONE = [
    "cccccccccccccccccccc",
    "ggggdddcggggdddcggdg",
    "dddddddcgddddddcgddd",
    "dddcdddcddGddddcdddd",
    "dddddgdcdddddddcddcd",
    "dddddddcddddddgcdddd",
    "cccccccccccccccccccc",
    "ggdcgggggdddcgggddgg",
    "dddcgddddddddcgddddd",
    "dddcdddcddddcddddGdd",
    "dddcddddgdddcddddddd",
    "dddcddddddddcddcdddd",
    "dddcdddddddgcddddddd",
    "cccccccccccccccccccc",
    "gggddggdcggggddddcgg",
    "ddddddddcgdddddddcgd",
    "ddddGdddcddddcdddcdd",
    "ddddddddcddddddddcdd",
    "ddddddcdcddddddddcdd",
    "dgddddddcddddddgdcdd",
]

CRACKED = [
    "cccccccccccccccccccc",
    "ggggdddccggcdddcggdg",
    "dddddddcgdcddddcgddd",
    "dddcdddcddcOdddcdddd",
    "dddddgdcdcdddddcddcd",
    "dddddddcdcddddgcdddd",
    "cccccccccccccccccccc",
    "ggdcgggggdddcccgddgg",
    "dddcgdddddddccdddddd",
    "dddcdddcddddcddddddd",
    "dddcddddgdddcddddddd",
    "dddcddddddddcddcdddd",
    "dddcdddddddgcddddddd",
    "cccccccccccccccccccc",
    "gggdcggdcgggcddddcgg",
    "dddcddddcgddcddddcgd",
    "dddcddddcdddcddddcdd",
    "ddOdddddcddddcdddcdd",
    "ddcdddcdcdddddcddcdd",
    "dcddddddcddddddcccdd",
]

MOSSY = [
    "ccnnccccccnnnccccncc",
    "ggmmdddcggmmdddcgmdg",
    "dddndddcgdmddddcgddd",
    "dddcdddndddddddndddd",
    "dddddgdcdddddddcddnd",
    "dddddmmcddddddmcdddd",
    "cnnccccnnnnccccccnnc",
    "ggdcgggmmmddcgggdmgg",
    "dddcgdddmdddcgdddddd",
    "dddndddcddddcddddmdd",
    "dddcddddgdddnddddddd",
    "dddcddddddddcmdcdddd",
    "ddmcdddddddgcddddddd",
    "ccccnnccccccnncccccc",
    "gggdmggdcggggmdddcgg",
    "ddddmdddngdddddddcgd",
    "ddddddddcddddcdddndd",
    "ddddddddcmdddddddcdd",
    "ddddddcdcddddddddcdd",
    "dgmdddddcdmmdddgdndd",
]

RUBBLE = [
    "cccccdccccccccdccccc",
    "ggcgdddcggggcddcggdg",
    "dddddcdcgdOcdddcgddd",
    "dddcdgdcddccdddcdddd",
    "dddddgdcdgdddcdcddcd",
    "dcgddddcddddddgcdddd",
    "ccccccccdcccccccdccc",
    "ggdcggcggdcdcgggddgg",
    "dddcgdOdddddcgddcddd",
    "dddcdddcdggdcddddOdd",
    "dddcddddgccdcddcgccd",
    "dddcdccdddddcddcdcOd",
    "dOdcddddcddgcddddcdd",
    "cccdcccccccdcccccccc",
    "gggddggdcgcggddcdcgg",
    "ddddcgddcgdddOdddcgd",
    "ddddgdddcdcddcdddcdd",
    "ddddddcdcdddgcdddcdd",
    "dddgddcdcddddddcdcdd",
    "dgdddddccddcdddgdcdd",
]

SAND = [
    "ccssssccccsssssccccc",
    "ggsssddcgggsssdcggdg",
    "dddsdddcgdddsddcgddd",
    "dddcdddcdddddddssddd",
    "dddddgdcdddddddssssd",
    "dddddddcdddddddssddd",
    "ccccccsscccccccssssc",
    "ggdcgggggdddcggsssgg",
    "dddcgddddddddcgdssdd",
    "ddssdddcddddcddddddd",
    "dsssssddgdddcddddddd",
    "dssssdddddddcddcdddd",
    "ddsssddddddgcddddddd",
    "ccsscccccccccccccccc",
    "gggddggdcggggddddcgg",
    "ddddddddcgdddddddcgd",
    "ddddddddcddddcdddcdd",
    "ddddddddssdddddddcdd",
    "ddddddcdsssddddddcdd",
    "dgddddddssdddddgdcdd",
]

CARVED = [
    "cccccccccccccccccccc",
    "ggggdddcggggdddcggdg",
    "dddddddcgddddddcgddd",
    "dddcdddcdddddddcdddd",
    "dddddgdcdddddddcddcd",
    "dddddddcddddddgcdddd",
    "cccccccccccccccccccc",
    "ggdcgggggdddcgggddgg",
    "dddcgdccdcddcgdddddd",
    "dddcdcdggdcdcddddddd",
    "dddcdcdggdcdcddddddd",
    "dddcddccccddcddcdddd",
    "dddcdddddddgcddddddd",
    "cccccccccccccccccccc",
    "gggddggdcggggddddcgg",
    "ddddddddcgdddddddcgd",
    "ddddddddcddddcdddcdd",
    "ddddddddcddddddddcdd",
    "ddddddcdcddddddddcdd",
    "dgddddddcddddddgdcdd",
]

TILES = [
    ('floor_flagstone', FLAGSTONE),
    ('floor_cracked', CRACKED),
    ('floor_mossy', MOSSY),
    ('floor_rubble', RUBBLE),
    ('floor_sand', SAND),
    ('floor_carved', CARVED),
]

W = H = 20
for name, g in TILES:
    assert len(g) == H, (name, len(g))
    assert all(len(r) == W for r in g), (name, [len(r) for r in g])
    assert all(ch in PALETTE and ch != '.' for r in g for ch in r), name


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

# --- sheet (horizontal strip 120x20) ---
sheet = []
for y in range(H):
    row = []
    for _, g in TILES:
        row.extend(PALETTE[ch] for ch in g[y])
    sheet.append(row)
write_png(os.path.join(out_dir, 'temple_floor_sheet.png'), sheet, W * len(TILES), H)

# --- per-tile 12x previews ---
K = 12
for name, g in TILES:
    write_png(os.path.join(out_dir, 'preview_' + name + '.png'),
              upscale(to_pixels(g), K), W * K, H * K)

# --- 3x3 seamless tiling preview (flagstone) ---
def tiled_preview(grids, k):
    """grids: 3x3 nested list of tile grids."""
    big = []
    for gy in range(3):
        for y in range(H):
            row = []
            for gx in range(3):
                row.extend(PALETTE[ch] for ch in grids[gy][gx][y])
            big.append(row)
    return upscale(big, k)

flag9 = [[FLAGSTONE] * 3 for _ in range(3)]
write_png(os.path.join(out_dir, 'preview_tiling_flagstone_3x3.png'),
          tiled_preview(flag9, 6), W * 3 * 6, H * 3 * 6)

# --- 3x3 mixed preview (all variants blended) ---
mixed = [
    [FLAGSTONE, MOSSY, CRACKED],
    [SAND, CARVED, FLAGSTONE],
    [CRACKED, RUBBLE, MOSSY],
]
write_png(os.path.join(out_dir, 'preview_tiling_mixed_3x3.png'),
          tiled_preview(mixed, 6), W * 3 * 6, H * 3 * 6)

print('done')
