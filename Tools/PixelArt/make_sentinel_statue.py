# -*- coding: utf-8 -*-
"""Generate the sentinel statue enemy sheets (stationary multi-pattern monster).

Temple-guardian faction: weathered stone + moss + the same amber glyph glow as
the rusted constructs. Fully front-facing; a grounded statue never flips.
The glyph eye slit pulses while idle and blazes when the rotating cross fires.

idle sheet: 4 frames (base, glow dim, base, glow bright) at 16x16.
fire sheet: 4 frames (burst, hot, cooling, settle) — the whole slit ignites.

Usage: python3 make_sentinel_statue.py <sheet_out_dir> [<preview_out_dir>]
"""
import zlib, struct, os, sys

PALETTE = {
    '.': None,
    'O': (26, 28, 44),       # outline (project standard)
    'S': (126, 120, 104),    # weathered stone
    'H': (158, 150, 130),    # stone highlight
    's': (88, 84, 72),       # stone shade
    'm': (94, 124, 70),      # moss
    'M': (64, 92, 50),       # moss dark
    'C': (38, 40, 52),       # glyph-slit recess
    'E': (255, 176, 60),     # glyph glow
    'Y': (255, 232, 160),    # glyph core
    'd': (150, 92, 40),      # glow dimmed
}

BASE = [
    "................",
    ".....OOOOOO.....",
    "....OHHSSSsO....",
    "....OSSSSSsO....",
    "...OsCCCCCCsO...",
    "...OsCEYYECsO...",
    "...OsCCCCCCsO...",
    "....OSSSSSsO....",
    "....OSHSSssO....",
    "....OSSSSSsO....",
    "...OmSSSSSsMO...",
    "...OSSSHSSSsO...",
    "..OmSSSSSSSsMO..",
    ".OsSSSSSSSSSssO.",
    ".OOOOOOOOOOOOOO.",
    "................",
]

W = H = 16
assert len(BASE) == H, len(BASE)
assert all(len(r) == W for r in BASE), [len(r) for r in BASE]


def dim(grid):
    """Glyph fades to embers."""
    return [r.replace('Y', 'E').replace('E', 'd') for r in grid]


def bright(grid):
    """Glyph pulse: the whole slit glow turns core-bright."""
    return [r.replace('E', 'Y') for r in grid]


def fire_burst(grid):
    """Shot moment: the whole glyph slit blazes."""
    return [r.replace('E', 'Y').replace('C', 'E') for r in grid]


def fire_hot(grid):
    """Right after the shot: the slit recess still glowing."""
    return [r.replace('C', 'E') for r in grid]


def fire_cooling(grid):
    """The recess cools down to dimmed embers."""
    return [r.replace('C', 'd') for r in grid]


IDLE_FRAMES = [BASE, dim(BASE), BASE, bright(BASE)]
FIRE_FRAMES = [fire_burst(BASE), fire_hot(BASE), fire_cooling(BASE), BASE]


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


write_sheet('sentinel_statue_idle_sheet.png', IDLE_FRAMES)
write_sheet('sentinel_statue_fire_sheet.png', FIRE_FRAMES)
if preview_dir:
    os.makedirs(preview_dir, exist_ok=True)
    write_preview('preview_sentinel_statue.png', IDLE_FRAMES)
    write_preview('preview_sentinel_statue_fire.png', FIRE_FRAMES)
print('done')
