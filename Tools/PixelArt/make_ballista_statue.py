# -*- coding: utf-8 -*-
"""Generate the ballista statue enemy sheets (stationary sniper turret).

Front view only: an ancient stone pedestal with a mounted heavy ballista
and a round RED targeting lens (red = laser aim-guide color language).
idle sheet: 4 frames (lens dim -> tracking -> base -> locked pulse) at 24x24.
fire sheet: 4 frames (bolt launch flash + string snap -> smoke -> re-cock -> settle).
"""
import zlib, struct, os, sys

PALETTE = {
    '.': None,
    'O': (26, 28, 44),       # outline (project standard)
    'G': (96, 100, 112),     # iron gray body / stone
    'H': (134, 140, 152),    # gray highlight
    'g': (62, 66, 80),       # dark gray shade
    'R': (168, 92, 46),      # rust (bow arms)
    'r': (118, 60, 34),      # dark rust
    'C': (38, 40, 52),       # recess / lens housing
    'E': (255, 176, 60),     # amber glow (bolt tip, glyph)
    'Y': (255, 232, 160),    # amber core
    'd': (150, 92, 40),      # dimmed amber
    'L': (222, 56, 48),      # red targeting lens
    'l': (255, 122, 96),     # lens hot core
    'D': (122, 30, 40),      # lens dimmed
    'X': (255, 220, 200),    # lens locked flash
    't': (208, 196, 156),    # ballista string / sinew
}

BASE = [
    "........................",
    "OO....................OO",
    "OrRO................ORrO",
    "OrRRROOO........OOORRRrO",
    "..OORRRROOOGGOOORRRROO..",
    "..ttOOROOOGEEGOOOROOtt..",
    "....tt...OGEEGO...tt....",
    "......tt.OGEEGO.tt......",
    "........tOGYYGOt........",
    "......OOOOOOOOOOOO......",
    "......OGGgCCCCgGGO......",
    "......OGgCLllLCgGO......",
    "......OGgCLLLLCgRO......",
    "......OGGgCCCCgRrO......",
    "......OgGGGGGGGGgO......",
    "....OOOOOOOOOOOOOOOO....",
    "....OGHGGgGGGGgGGRrO....",
    "....OGHGGgGEEGgGGRrO....",
    "...OGGHGGgGEEGgGGGRrO...",
    "...OGGHGGgGGGGgGRRGrO...",
    "..OGGGHGGGGGGGGGGRRGgO..",
    ".OGgGGGGGGRGGGGGGGGGGgO.",
    ".OggggggggggggggggggggO.",
    "..OOOOOOOOOOOOOOOOOOOO..",
]

W = H = 24
assert len(BASE) == H, len(BASE)
assert all(len(r) == W for r in BASE), [len(r) for r in BASE]


def rep(grid, table):
    """Apply character replacements to every row."""
    out = []
    for row in grid:
        for a, b in table.items():
            row = row.replace(a, b)
        out.append(row)
    return out


def patched(grid, patches):
    """Overlay (y, x, string) patches on a grid copy."""
    g = [list(r) for r in grid]
    for y, x, s in patches:
        for i, ch in enumerate(s):
            g[y][x + i] = ch
    return [''.join(r) for r in g]


# --- idle: the targeting lens scans, then locks ------------------------------

def idle_dim(grid):
    """Lens asleep, bolt glow banked down."""
    return rep(grid, {'l': 'D', 'L': 'D', 'Y': 'E'})


def idle_track(grid):
    """Lens core drifts sideways: tracking a target."""
    return patched(grid, [(11, 10, 'llLL'), (12, 10, 'LLLL')])


def idle_lock(grid):
    """Target locked: whole lens pulses hot."""
    return rep(grid, {'l': 'X', 'L': 'l'})


# --- fire: string snap, flash, smoke, re-cock --------------------------------

def fire_burst(grid):
    """Bolt leaves: muzzle flash up the rail, string snaps bright."""
    g = rep(grid, {'t': 'Y', 'l': 'X', 'L': 'l'})
    return patched(g, [
        (2, 11, 'EE'),
        (3, 11, 'YY'),
        (4, 11, 'YY'),
        (5, 11, 'YY'),
        (6, 11, 'YY'),
        (7, 10, 'YYYY'),
        (8, 10, 'EYYE'),
    ])


def fire_smoke(grid):
    """Rail empty, smoke curling off the stock, lens spent."""
    g = rep(grid, {'l': 'D', 'L': 'D'})
    return patched(g, [
        (5, 11, 'CC'),
        (6, 11, 'CC'),
        (7, 11, 'CC'),
        (8, 11, 'CC'),
        (0, 12, 'H'),
        (1, 11, 'H'),
        (2, 12, 'g'),
        (3, 11, 'H'),
    ])


def fire_recock(grid):
    """String drawn back, fresh bolt still cold on the rail."""
    g = rep(grid, {'l': 'D', 'L': 'D'})
    return patched(g, [(5, 11, 'dd'), (6, 11, 'dd'), (7, 11, 'dd'), (8, 11, 'dd')])


def fire_settle(grid):
    """Back to rest, lens ember only."""
    return rep(grid, {'l': 'L'})


IDLE_FRAMES = [idle_dim(BASE), idle_track(BASE), BASE, idle_lock(BASE)]
FIRE_FRAMES = [fire_burst(BASE), fire_smoke(BASE), fire_recock(BASE), fire_settle(BASE)]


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
    write_png(os.path.join(out_dir, name), preview, pw, H * k)


write_sheet('ballista_statue_idle_sheet.png', IDLE_FRAMES)
write_sheet('ballista_statue_fire_sheet.png', FIRE_FRAMES)
write_preview('preview_ballista_statue.png', IDLE_FRAMES)
write_preview('preview_ballista_statue_fire.png', FIRE_FRAMES)
print('done')
