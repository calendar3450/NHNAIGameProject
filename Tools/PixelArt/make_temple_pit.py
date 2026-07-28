# -*- coding: utf-8 -*-
"""Generate the temple pit (void) tile sheet for hazard floors.

Two 20x20 variants (one full tilemap cell at 20 PPU, same as the floor/wall
sheets — 16px tiles would leave 0.2-unit seams showing the floor through as
grid lines) of a collapsed-floor void: near-black depth with sparse cool
speckles (variant 0) and a small rubble cluster catching faint light
(variant 1). Variants are placed randomly per cell by TempleTilemapSceneSetup,
so both stay edge-free and tile seamlessly into one hole per patch.

Usage: python3 make_temple_pit.py <sheet_out_dir> [<preview_out_dir>]
"""
import random, zlib, struct, os, sys

PALETTE = {
    'K': (10, 10, 16),       # void base
    'S': (18, 20, 30),       # cool speckle
    'R': (28, 26, 24),       # rubble catching faint light
}

W = H = 20


def make_variant(seed, rubble):
    rng = random.Random(seed)
    grid = [['K'] * W for _ in range(H)]

    # sparse cool speckles — faint depth texture
    for _ in range(14):
        grid[rng.randrange(H)][rng.randrange(W)] = 'S'

    if rubble:
        # a small rubble cluster off-center
        cx, cy = rng.randrange(5, 15), rng.randrange(5, 15)
        for dx, dy in ((0, 0), (1, 0), (0, 1), (-1, 0)):
            grid[cy + dy][cx + dx] = 'R'

    return [''.join(row) for row in grid]


FRAMES = [make_variant(20260728, rubble=False), make_variant(20260729, rubble=True)]
assert all(len(f) == H and all(len(r) == W for r in f) for f in FRAMES)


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


write_sheet('temple_pit_sheet.png', FRAMES)
if preview_dir:
    os.makedirs(preview_dir, exist_ok=True)
    write_preview('preview_temple_pit.png', FRAMES)
print('done')
