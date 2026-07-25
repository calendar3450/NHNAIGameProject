# -*- coding: utf-8 -*-
"""Generate 5-direction soldier idle sheets (front/back/side/front-diag/back-diag).

Left-facing variants come from runtime flipX; the gun is a separate rotating layer.
Each sheet: 4 frames (base, head-bob, base, blink) at 20x20.
"""
import zlib, struct, os, sys

PALETTE = {
    '.': None,
    'O': (26, 28, 44),       # outline
    'E': (100, 125, 64),     # uniform olive
    'h': (128, 155, 86),     # helmet highlight
    'e': (66, 86, 47),       # dark olive
    'S': (255, 205, 117),    # skin
    'w': (26, 28, 44),       # eye (blinks)
    'V': (129, 108, 74),     # vest tan
    'B': (60, 42, 33),       # boots brown
}

LEGS = [
    "......OEEEEO........",
    "......Oe..eO........",
    "......Oe..eO........",
    "......OO..OO........",
    ".....OBBO.OBBO......",
    "......OO...OO.......",
]

FRONT = [
    "....................",
    "......OOOOOO........",
    ".....OhEEEEEO.......",
    "....OhEEEEEEEO......",
    "....OeeeeeeeeO......",
    ".....OSSSSSSO.......",
    ".....OSwSSwSO.......",
    ".....OSSSSSSO.......",
    "......OOOOOO........",
    ".....OEEEEEEO.......",
    "...OEOEEEEEEOEO.....",
    "...OEOEVVVVEOEO.....",
    "...OEOEEEEEEOEO.....",
    "...OOOeeeeeeOOO.....",
] + LEGS

BACK = [
    "....................",
    "......OOOOOO........",
    ".....OhEEEEEO.......",
    "....OhEEEEEEEO......",
    "....OEEEEEEEEO......",
    "....OeeeeeeeeO......",
    "......OSSSSO........",
    "......OeeeeO........",
    "......OOOOOO........",
    ".....OEEEEEEO.......",
    "...OEOEEEEEEOEO.....",
    "...OEOEeEEeEOEO.....",
    "...OEOEEEEEEOEO.....",
    "...OOOeeeeeeOOO.....",
] + LEGS

SIDE = [
    "....................",
    "......OOOOOO........",
    ".....OhEEEEEO.......",
    "....OhEEEEEEEO......",
    "....OeeeeeeeeeO.....",
    ".....OSSSSSSO.......",
    ".....OSSSSwSO.......",
    ".....OSSSSSSO.......",
    "......OOOOOO........",
    ".....OEEEEEEO.......",
    ".....OEEEEOEO.......",
    ".....OVVVVOEO.......",
    ".....OEEEEOEO.......",
    ".....OeeeeOSO.......",
] + LEGS

FRONT_DIAG = [
    "....................",
    "......OOOOOO........",
    ".....OhEEEEEO.......",
    "....OhEEEEEEEO......",
    "....OeeeeeeeeO......",
    ".....OSSSSSSO.......",
    ".....OSSwSSwO.......",
    ".....OSSSSSSO.......",
    "......OOOOOO........",
    ".....OEEEEEEO.......",
    "...OEOEEEEEEOEO.....",
    "...OEOEEVVVVOEO.....",
    "...OEOEEEEEEOEO.....",
    "...OOOeeeeeeOOO.....",
] + LEGS

BACK_DIAG = [
    "....................",
    "......OOOOOO........",
    ".....OhEEEEEO.......",
    "....OhEEEEEEEO......",
    "....OEEEEEEEEO......",
    "....OeeeeeeeeO......",
    ".......OSSSSO.......",
    ".......OeeeeO.......",
    "......OOOOOO........",
    ".....OEEEEEEO.......",
    "...OEOEEEEEEOEO.....",
    "...OEOEEeEEeOEO.....",
    "...OEOEEEEEEOEO.....",
    "...OOOeeeeeeOOO.....",
] + LEGS

DIRECTIONS = [
    ('front', FRONT),
    ('back', BACK),
    ('side', SIDE),
    ('front_diag', FRONT_DIAG),
    ('back_diag', BACK_DIAG),
]

W = H = 20
for name, g in DIRECTIONS:
    assert len(g) == H, (name, len(g))
    assert all(len(r) == W for r in g), (name, [len(r) for r in g])


def blink(grid):
    return [r.replace('w', 'S') for r in grid]


def head_bob(grid):
    """Head dips 1px; torso and legs stay fixed so the gun layer never drifts."""
    out = ["." * W] + grid[0:8] + grid[9:]
    assert len(out) == H
    return out


def frames(grid):
    return [grid, head_bob(grid), grid, blink(grid)]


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

for name, grid in DIRECTIONS:
    fs = frames(grid)
    sheet = []
    for y in range(H):
        row = []
        for f in fs:
            row.extend(PALETTE[ch] for ch in f[y])
        sheet.append(row)
    write_png(os.path.join(out_dir, f'soldier_idle_{name}_sheet.png'), sheet, W * len(fs), H)

k, gap = 10, 4
pw = (W * k + gap) * len(DIRECTIONS) - gap
preview = [[None] * pw for _ in range(H * k)]
for i, (name, grid) in enumerate(DIRECTIONS):
    up = upscale(to_pixels(grid), k)
    x0 = i * (W * k + gap)
    for y in range(H * k):
        for x in range(W * k):
            preview[y][x0 + x] = up[y][x]
write_png(os.path.join(out_dir, 'preview_directions.png'), preview, pw, H * k)
print('done')
