# -*- coding: utf-8 -*-
"""Generate the chill censer enemy sheets (slow-debuff monster).

Rusted bronze incense censer floating on ceiling chains, leaking freezing
white-cyan mist that slows the player. Front-facing symmetric; the cold
cyan window glow is the debuff read (iron gray + rust faction body,
outline (26,28,44) project standard). Bottom rows stay empty so the
shadow blob reads as a floating gap.

idle sheet: 4 frames (bob + mist curling) at 24x24.
fire sheet: 4 frames (lid lifts, frost burst puffs -> spreads -> thins -> settle).

Usage: python3 make_chill_censer.py <sheet_out_dir> [<preview_out_dir>]
"""
import zlib, struct, os, sys

PALETTE = {
    '.': None,
    'O': (26, 28, 44),       # outline (project standard)
    'G': (96, 100, 112),     # iron gray body
    'H': (134, 140, 152),    # gray highlight
    'g': (62, 66, 80),       # dark gray shade
    'R': (168, 92, 46),      # rust
    'r': (118, 60, 34),      # dark rust
    'C': (108, 198, 224),    # icy cyan glow
    'I': (178, 232, 246),    # pale ice
    'W': (236, 252, 255),    # ice white
    'c': (60, 132, 160),     # deep cyan mist
}

# Rows 0-7: hanging link chains running outside the lid to rim ears (r7),
# 5-8: domed lid with a cold glow seam, 9-16: pot with icy windows (11-13),
# 17-19: outlined bottom + finial, 20-23: floating gap.
BASE = [
    ".....O............O.....",
    "....OHO..........OHO....",
    ".....O............O.....",
    "....OHO..........OHO....",
    ".....O............O.....",
    ".....O...OOOOOO...O.....",
    ".....O..OGHHGRrO..O.....",
    "....OgO.OgCWWCgO.OgO....",
    "....OgGGGGGGGGGGGGgO....",
    "...OGHHGGGGGGGGGGRRrO...",
    "..OGHGGGGGGGGGGGGGGRrO..",
    "..OGgCCgGgCCCCgGgCCgRO..",
    "..OGgCWgGgCWWCgGgWCgRO..",
    "..OGgcCgGgcCCcgGgCcgRO..",
    "...OGgGRGGGGGGGGRGgGO...",
    "....OgGRRGGGGGGRrGgO....",
    ".....OggggggggggggO.....",
    "......OOOOOOOOOOOO......",
    "..........OggO..........",
    "...........OO...........",
    "........................",
    "........................",
    "........................",
    "........................",
]

W = H = 24
assert len(BASE) == H, len(BASE)
assert all(len(r) == W for r in BASE), [len(r) for r in BASE]


def stamp(grid, pts):
    """Overlay mist pixels (x, y, ch) onto empty air only."""
    rows = [list(r) for r in grid]
    for x, y, ch in pts:
        if 0 <= x < W and 0 <= y < H and rows[y][x] == '.':
            rows[y][x] = ch
    return [''.join(r) for r in rows]


def dip(grid):
    """Hover bob: the whole censer sinks 1px (bottom rows are empty air)."""
    return ['.' * W] + grid[:-1]


def lift_lid(grid):
    """Chains + lid + rim rise 1px, opening a gap over the pot mouth."""
    return grid[1:9] + ['.' * W] + grid[9:]


# Mist wisps curling out of the lid seam (mirrored pairs + a center trail).
MIST_A = [(3, 7, 'c'), (2, 6, 'C'), (2, 5, 'I'), (3, 4, 'I'),
          (20, 7, 'c'), (21, 6, 'C'), (21, 5, 'I'), (20, 4, 'I'),
          (11, 4, 'c'), (12, 3, 'I'), (11, 2, 'W')]
MIST_B = [(2, 7, 'c'), (3, 6, 'C'), (3, 5, 'W'), (2, 3, 'I'),
          (21, 7, 'c'), (20, 6, 'C'), (20, 5, 'W'), (21, 3, 'I'),
          (12, 4, 'c'), (11, 3, 'C'), (12, 2, 'I'), (11, 1, 'W')]
MIST_C = [(3, 7, 'C'), (2, 5, 'c'), (3, 3, 'I'),
          (20, 7, 'C'), (21, 5, 'c'), (20, 3, 'I'),
          (10, 4, 'I'), (13, 4, 'c'), (12, 1, 'c'), (11, 0, 'I')]
MIST_D = [(2, 7, 'I'), (3, 5, 'C'), (2, 2, 'W'),
          (21, 7, 'I'), (20, 5, 'C'), (21, 2, 'W'),
          (11, 4, 'W'), (12, 2, 'C'), (13, 0, 'I'), (10, 1, 'c')]

IDLE_FRAMES = [
    stamp(BASE, MIST_A),
    stamp(dip(BASE), MIST_B),
    stamp(BASE, MIST_C),
    stamp(BASE, MIST_D),
]


def freeze_windows(grid, table):
    """Step the icy glow chars through a translation table."""
    return [''.join(table.get(ch, ch) for ch in row) for row in grid]


# Fire frame 1: lid lifted, frost erupts from the open mouth, windows white out.
_burst = lift_lid(freeze_windows(BASE, {'C': 'W', 'c': 'C', 'I': 'W'}))
_burst = _burst[:8] + ["....cIWWWWWWWWWWWWIc...."] + _burst[9:]
FIRE_1 = stamp(_burst, [(3, 8, 'C'), (2, 7, 'I'), (20, 8, 'C'), (21, 7, 'I'),
                        (7, 5, 'I'), (16, 5, 'I'),
                        (11, 3, 'W'), (12, 3, 'W'), (10, 2, 'I'), (13, 2, 'I')])

# Fire frame 2: lid still up, the cold cloud spreads wide and starts to sink.
_spread = lift_lid(freeze_windows(BASE, {'C': 'I', 'c': 'C'}))
_spread = _spread[:8] + [".....c..IWWCCWWI..c....."] + _spread[9:]
FIRE_2 = stamp(_spread, [(1, 8, 'c'), (22, 8, 'c'), (0, 7, 'c'), (23, 7, 'c'),
                         (2, 6, 'C'), (21, 6, 'C'), (1, 4, 'I'), (22, 4, 'I'),
                         (10, 2, 'C'), (13, 2, 'C'), (11, 1, 'I'), (12, 1, 'I')])

# Fire frame 3: lid settles back, mist thinning to cold trails.
FIRE_3 = stamp(BASE, [(3, 8, 'c'), (20, 8, 'c'), (2, 6, 'C'), (21, 6, 'C'),
                      (3, 4, 'I'), (20, 4, 'I'), (11, 3, 'c'), (12, 2, 'I')])

# Fire frame 4: back to the resting idle pose.
FIRE_FRAMES = [FIRE_1, FIRE_2, FIRE_3, IDLE_FRAMES[0]]

for f in IDLE_FRAMES + FIRE_FRAMES:
    assert len(f) == H and all(len(r) == W for r in f)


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
preview_dir = sys.argv[2] if len(sys.argv) > 2 else out_dir
os.makedirs(out_dir, exist_ok=True)


def write_sheet(name, frames):
    sheet = []
    for y in range(H):
        row = []
        for f in frames:
            row.extend(PALETTE[ch] for ch in f[y])
        sheet.append(row)
    write_png(os.path.join(out_dir, name), sheet, W * len(frames), H)


def write_preview(name, frames):
    k, gap = 10, 4
    pw = (W * k + gap) * len(frames) - gap
    preview = [[None] * pw for _ in range(H * k)]
    for i, f in enumerate(frames):
        up = upscale(to_pixels(f), k)
        x0 = i * (W * k + gap)
        for y in range(H * k):
            for x in range(W * k):
                preview[y][x0 + x] = up[y][x]
    write_png(os.path.join(preview_dir, name), preview, pw, H * k)


write_sheet('chill_censer_idle_sheet.png', IDLE_FRAMES)
write_sheet('chill_censer_fire_sheet.png', FIRE_FRAMES)
os.makedirs(preview_dir, exist_ok=True)
write_preview('preview_chill_censer.png', IDLE_FRAMES)
write_preview('preview_chill_censer_fire.png', FIRE_FRAMES)
print('done')
