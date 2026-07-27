# -*- coding: utf-8 -*-
"""Generate the floating watcher core enemy sheets (mobile basic monster).

Same rusted-construct faction as the golem turret: iron gray + rust + amber eye.
Fully front-facing so one sheet covers every move direction; runtime flipX only
mirrors the rust patches. Hover bob is baked into the frames (body dips 1px).

idle sheet: 4 frames (base, dip, base, glow dim) at 16x16.
fire sheet: 4 frames (burst, hot, cooling, settle) — eye slit blazes on shot.
"""
import zlib, struct, os, sys

PALETTE = {
    '.': None,
    'O': (26, 28, 44),       # outline (project standard)
    'G': (96, 100, 112),     # iron gray body
    'H': (134, 140, 152),    # gray highlight
    'g': (62, 66, 80),       # dark gray shade / fins
    'R': (168, 92, 46),      # rust
    'r': (118, 60, 34),      # dark rust
    'C': (38, 40, 52),       # eye-slit recess
    'E': (255, 176, 60),     # eye glow / antenna tip
    'Y': (255, 232, 160),    # eye core
    'd': (150, 92, 40),      # glow dimmed
}

BASE = [
    ".......E........",
    ".....OOOOOO.....",
    "....OGHHGGGO....",
    "...OGHGGGGGRO...",
    "...OGGGGGGGRO...",
    "..OgCCCCCCCCgO..",
    "OgOCEEEYYEEECOgO",
    "OgOgCCCCCCCCgOgO",
    "...OGGGGGGRRO...",
    "...OgGGGGGRrO...",
    "....OgGGGRrO....",
    ".....OggggO.....",
    "......OOOO......",
    "................",
    "................",
    "................",
]

W = H = 16
assert len(BASE) == H, len(BASE)
assert all(len(r) == W for r in BASE), [len(r) for r in BASE]


def dip(grid):
    """Hover bob: the whole body sinks 1px (bottom rows are empty air)."""
    return ['.' * W] + grid[:-1]


def dim(grid):
    """Glow fades to embers."""
    return [r.replace('Y', 'E').replace('E', 'd') for r in grid]


def fire_burst(grid):
    """Shot moment: the whole eye slit blazes."""
    return [r.replace('E', 'Y').replace('C', 'E') for r in grid]


def fire_hot(grid):
    """Right after the shot: the slit recess still glowing."""
    return [r.replace('C', 'E') for r in grid]


def fire_cooling(grid):
    """The recess cools down to dark rust embers."""
    return [r.replace('C', 'r') for r in grid]


IDLE_FRAMES = [BASE, dip(BASE), BASE, dim(BASE)]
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


write_sheet('watcher_core_idle_sheet.png', IDLE_FRAMES)
write_sheet('watcher_core_fire_sheet.png', FIRE_FRAMES)
write_preview('preview_watcher_core.png', IDLE_FRAMES)
write_preview('preview_watcher_core_fire.png', FIRE_FRAMES)
print('done')
