# -*- coding: utf-8 -*-
"""Generate the flame wisp enemy sheets (wandering multi-pattern monster).

Spirit of the temple's sacred flame: spectral teal fire with a white-hot core
and two dark eyes. Fully front-facing; runtime flipX only mirrors the eyes.
Hover bob is baked into the frames (body dips 1px, watcher-core convention).
Bottom rows stay empty so the shadow blob reads as a floating gap.

idle sheet: 4 frames (base, dip, base, flicker) at 16x16.
fire sheet: 4 frames (flare, hot, cooling, settle) — the flame whites out.

Usage: python3 make_flame_wisp.py <sheet_out_dir> [<preview_out_dir>]
"""
import zlib, struct, os, sys

PALETTE = {
    '.': None,
    'O': (26, 28, 44),       # outline (project standard)
    'T': (60, 168, 150),     # spectral teal flame
    'B': (140, 226, 200),    # bright flame
    'W': (232, 255, 244),    # white-hot core
    't': (34, 104, 94),      # dark teal base
    'e': (20, 44, 40),       # eye
}

BASE = [
    "................",
    "......OO........",
    ".....OTtO.......",
    "....OTTTtO......",
    "....OBTTTtO.....",
    "...OTBBTTTtO....",
    "..OTBWWBTTtO....",
    "..OTWWWWBTtO....",
    ".OTBWWWWBTTtO...",
    ".OTBWeWWeBTtO...",
    ".OtTBWWWWBTtO...",
    "..OtTBBBBTtO....",
    "...OttTTttO.....",
    "....OOOOOO......",
    "................",
    "................",
]

W = H = 16
assert len(BASE) == H, len(BASE)
assert all(len(r) == W for r in BASE), [len(r) for r in BASE]


def dip(grid):
    """Hover bob: the whole body sinks 1px (bottom rows are empty air)."""
    return ['.' * W] + grid[:-1]


def flicker(grid):
    """The flame breathes out: core and highlights step down one shade."""
    return [r.replace('W', 'B').replace('B', 'T') for r in grid]


def fire_flare(grid):
    """Shot moment: the whole flame whites out."""
    return [r.replace('T', 'B').replace('B', 'W') for r in grid]


def fire_hot(grid):
    """Right after the shot: still burning bright."""
    return [r.replace('T', 'B') for r in grid]


def fire_cooling(grid):
    """Settling back down: highlights fade first."""
    return [r.replace('B', 'T') for r in grid]


IDLE_FRAMES = [BASE, dip(BASE), BASE, flicker(BASE)]
FIRE_FRAMES = [fire_flare(BASE), fire_hot(BASE), fire_cooling(BASE), BASE]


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
preview_dir = sys.argv[2] if len(sys.argv) > 2 else None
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


write_sheet('flame_wisp_idle_sheet.png', IDLE_FRAMES)
write_sheet('flame_wisp_fire_sheet.png', FIRE_FRAMES)
if preview_dir:
    os.makedirs(preview_dir, exist_ok=True)
    write_preview('preview_flame_wisp.png', IDLE_FRAMES)
    write_preview('preview_flame_wisp_fire.png', FIRE_FRAMES)
print('done')
