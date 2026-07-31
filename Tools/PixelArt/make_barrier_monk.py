# -*- coding: utf-8 -*-
"""Generate the barrier monk enemy sheets (stationary support monster).

Temple-ruins construct faction: a kneeling stone monk statue come alive.
Iron gray stone + rust accents + warm gold ward light so players instantly
read "this one buffs shields". Fully front-facing symmetric; it never moves.

idle sheet: 4 frames (chanting sway — the statue bobs while the prayer
beads and chant-mouth pulse gold) at 24x24.
fire sheet: 4 frames for the CAST moment (ward dome flares bright gold,
radiates outward in dissolving fragments, fades, settles). Played when it
grants block, per the shared EnemySpriteVisual convention.

Usage: python make_barrier_monk.py <out_dir>
"""
import zlib, struct, os, sys

PALETTE = {
    '.': None,
    'O': (26, 28, 44),       # outline (project standard)
    'G': (96, 100, 112),     # iron gray body
    'H': (134, 140, 152),    # gray highlight (hood rim, prayer hands)
    'g': (62, 66, 80),       # dark gray shade / robe folds
    'R': (168, 92, 46),      # rust
    'r': (118, 60, 34),      # dark rust
    'C': (38, 40, 52),       # face recess under the hood
    'E': (255, 176, 60),     # amber glow (eyes, ward runes)
    'Y': (255, 232, 160),    # gold core (ward flash)
    'B': (247, 190, 88),     # prayer-bead gold
    'd': (150, 92, 40),      # glow dimmed
}

BASE = [
    "........................",
    "........................",
    "..........OOOO..........",
    "........OHHHGGgO........",
    ".......OGHHHGGGgO.......",
    ".......OgCCCCCCgO.......",
    ".......OgCECCECgO.......",
    ".......OGgCBBCgGO.......",
    "......ORggggggggRO......",
    "..E..ORrGGGGGGGGRrO..E..",
    "....ORrGgBGGGGBgGRrO....",
    "....OGgGBgGHHGgBGgGO....",
    ".E..OGgGGBHHHHBGGgGO..E.",
    "....OGgGGgHHHHgGGgGO....",
    "...OGHGgGGgBBgGGGGRgO...",
    ".E.OGgGGGgGGGGgGGGRgO.E.",
    "..OGHGGGGGGggGGGGGGRgO..",
    "..OGgGRrGGGGGGGGrRGgGO..",
    "..OggGGgGGggggGGgGGggO..",
    "...OggggggggggggggggO...",
    "....OOOOOOOOOOOOOOOO....",
    "........................",
    ".........dEEEEd.........",
    "........................",
]

W = H = 24
assert len(BASE) == H, len(BASE)
assert all(len(r) == W for r in BASE), [len(r) for r in BASE]

# Ward dome overlays ('*' marks a ward pixel; drawn only over empty pixels).
DOME_IN = [
    ".........******.........",
    "......***......***......",
    "....**............**....",
    "...*................*...",
    "..*..................*..",
    ".*....................*.",
    ".*....................*.",
    ".*....................*.",
    ".*....................*.",
    "*......................*",
    "*......................*",
    "*......................*",
    "*......................*",
    "*......................*",
    "*......................*",
    "*......................*",
    "*......................*",
    "........................",
    "........................",
    "........................",
    "........................",
    "........................",
    "........................",
    "........................",
]

DOME_OUT = [
    "........**....**........",
    ".....**..........**.....",
    "...**..............**...",
    "..*..................*..",
    ".*....................*.",
    "*......................*",
    "*......................*",
    "........................",
    "*......................*",
    "*......................*",
    "........................",
    "*......................*",
    "*......................*",
    "........................",
    "*......................*",
    "*......................*",
    "........................",
    "........................",
    "........................",
    "........................",
    "........................",
    "........................",
    "........................",
    "........................",
]

for ov in (DOME_IN, DOME_OUT):
    assert len(ov) == H and all(len(r) == W for r in ov)


def overlay(grid, dome, ch):
    """Draw the ward dome with the given glow char over empty pixels."""
    return [''.join(ch if b == '.' and o == '*' else b
                    for b, o in zip(brow, orow))
            for brow, orow in zip(grid, dome)]


def bob(grid):
    """The floating statue drifts up one pixel."""
    return grid[1:] + ['.' * W]


def beads_bright(grid):
    """Chant pulse: beads and mouth glow core-bright."""
    return [r.replace('B', 'Y') for r in grid]


def beads_dim(grid):
    """Chant lull: beads and mouth fade to embers."""
    return [r.replace('B', 'd') for r in grid]


def flare_all(grid):
    """Cast moment: beads, eyes and ward runes all blaze gold."""
    return [r.replace('B', 'Y').replace('E', 'Y') for r in grid]


IDLE_FRAMES = [
    BASE,
    bob(beads_bright(BASE)),
    BASE,
    beads_dim(BASE),
]

FIRE_FRAMES = [
    overlay(flare_all(BASE), DOME_IN, 'Y'),        # ward flash
    overlay(beads_bright(BASE), DOME_OUT, 'E'),    # dome radiates outward
    overlay(BASE, DOME_OUT, 'd'),                  # fragments fade
    BASE,                                          # settle
]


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


write_sheet('barrier_monk_idle_sheet.png', IDLE_FRAMES)
write_sheet('barrier_monk_fire_sheet.png', FIRE_FRAMES)
write_preview('preview_barrier_monk.png', IDLE_FRAMES)
write_preview('preview_barrier_monk_fire.png', FIRE_FRAMES)
print('done')
