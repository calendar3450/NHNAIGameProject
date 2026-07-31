# -*- coding: utf-8 -*-
"""Generate the cursed acolyte enemy sheets (mobile pistol trash mob).

A small hooded acolyte corrupted by the temple's curse, clutching an old
iron pistol at its right side. Front-facing, roughly symmetric silhouette;
runtime mirrors with flipX for horizontal movement. Temple-ruins faction
palette: dark robe, iron gray + rust accents, amber eyes under the hood.

idle sheet: 4 frames (base, eye flare + hem sway, base, eye dim + hem sway) at 24x24.
fire sheet: 4 frames (muzzle flash, recoil, recover, settle).

Usage: python Tools/PixelArt/make_cursed_acolyte.py <out_dir>
"""
import zlib, struct, os, sys

PALETTE = {
    '.': None,
    'O': (26, 28, 44),       # outline (project standard)
    'D': (58, 52, 72),       # dark robe
    'd': (40, 36, 52),       # robe shade
    'L': (86, 80, 104),      # robe highlight
    'C': (34, 30, 44),       # hood shadow (void under the hood)
    'G': (96, 100, 112),     # iron gray (pistol, hand)
    'H': (134, 140, 152),    # gray highlight
    'g': (62, 66, 80),       # dark gray shade
    'R': (168, 92, 46),      # rust
    'r': (118, 60, 34),      # dark rust
    'E': (255, 176, 60),     # amber eye glow
    'Y': (255, 232, 160),    # eye / flash core
    'm': (150, 92, 40),      # eye dimmed
}

BASE = [
    "........................",
    "........................",
    "........................",
    "..........OOOO..........",
    ".........OLDDdO.........",
    "........OLDDDDdO........",
    ".......OLDDDDDDdO.......",
    ".......OLDDDDDDdO.......",
    ".......ODCCCCCCdO.......",
    ".......ODEECCEEdO.......",
    ".......ODCCCCCCdO.......",
    "........OdCCCCdO........",
    "......OLDDDDDDDDdOOOOOO.",
    ".....OLDDDDDDDDDgGHHHHO.",
    ".....OLDDDDDDDDDDgGGGGO.",
    ".....ODDDDDRRDDDDdOOOOO.",
    "....OLDDDDDDDDDDDDdO....",
    "....ODDDDDrRRrDDDDdO....",
    "....ODDDDDDrrDDDDDdO....",
    "...OLDDDDDDDDDDDDDDdO...",
    "...OLDDDdDDDDDDdDDDdO...",
    "...OLDDDdDDDDDDdDDDdO...",
    "...OddddddddddddddddO...",
    "...OOOOOOOOOOOOOOOOOO...",
]

W = H = 24
assert len(BASE) == H, len(BASE)
assert all(len(r) == W for r in BASE), [len(r) for r in BASE]

# Hem fold pattern shifted one step: the robe sways while the acolyte shuffles.
SWAY_HEM = "...OLDDDDdDDDDdDDDDdO..."
assert len(SWAY_HEM) == W


def flare(grid):
    """Amber eyes burn brighter under the hood."""
    return [r.replace('E', 'Y') for r in grid]


def dim(grid):
    """Eyes fade to smoldering embers."""
    return [r.replace('E', 'm') for r in grid]


def sway(grid):
    """Robe sway: hem folds shift one pixel sideways."""
    out = list(grid)
    out[20] = SWAY_HEM
    out[21] = SWAY_HEM
    return out


def override(grid, rows):
    """Copy the grid, replacing the given {index: row} entries."""
    out = list(grid)
    for i, row in rows.items():
        assert len(row) == W, (i, len(row))
        out[i] = row
    return out


# Fire frame 0 — muzzle flash: pistol spits an amber/white star, eyes blaze.
BURST = override(flare(BASE), {
    12: "......OLDDDDDDDDdOOOOOOE",
    13: ".....OLDDDDDDDDDgGHHHHYY",
    14: ".....OLDDDDDDDDDDgGGGHYE",
    15: ".....ODDDDDRRDDDDdOOOOOE",
})

# Fire frame 1 — recoil: the pistol kicks back one pixel into the sleeve.
RECOIL = override(BASE, {
    12: "......OLDDDDDDDDdOOOOO..",
    13: ".....OLDDDDDDDDgGHHHHO..",
    14: ".....OLDDDDDDDDDgGGGGO..",
    15: ".....ODDDDDRRDDDDdOOOO..",
    16: "....OLDDDDDDDDDDDDdO....",
})

# Fire frame 2 — recover: gun re-extended, eyes still cooling down.
RECOVER = dim(BASE)

IDLE_FRAMES = [BASE, sway(flare(BASE)), BASE, sway(dim(BASE))]
FIRE_FRAMES = [BURST, RECOIL, RECOVER, BASE]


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


write_sheet('cursed_acolyte_idle_sheet.png', IDLE_FRAMES)
write_sheet('cursed_acolyte_fire_sheet.png', FIRE_FRAMES)
write_preview('preview_cursed_acolyte.png', IDLE_FRAMES)
write_preview('preview_cursed_acolyte_fire.png', FIRE_FRAMES)
print('done')
