# -*- coding: utf-8 -*-
"""Generate weapon sprites: pistol, AK-47, flamethrower,
sniper, shotgun, grenade launcher (24x12 each)."""
import zlib, struct, os, sys

PALETTE = {
    '.': None,
    'O': (26, 28, 44),       # outline
    'K': (52, 58, 68),       # gunmetal
    'k': (86, 108, 134),     # gunmetal light
    'M': (86, 108, 134),     # muzzle tip
    'N': (171, 108, 58),     # wood
    'n': (94, 57, 30),       # wood dark
    'R': (177, 62, 83),      # tank red
    'r': (115, 41, 48),      # tank red dark
    'S': (255, 205, 117),    # hand skin
    'W': (255, 255, 255),    # flash core white
    'F': (255, 120, 40),     # pilot flame orange
    'f': (255, 205, 60),     # pilot flame yellow
}

PISTOL = [
    "........................",
    "........................",
    "........................",
    ".OOOOOOOO...............",
    ".OKkkkkKKM..............",
    "..OSSO..................",
    "..OSO...................",
    "..OO....................",
    "........................",
    "........................",
    "........................",
    "........................",
]

AK47 = [
    "........................",
    "...................O....",
    ".OOOOOOOOOOOOOOOO.O.....",
    "OnNNNOKKKKKKKKNNNNKKKKKM",
    "OnnNNOKKKKKKKKNNNNO.....",
    ".OOOOOOOOOOOOOOOOO......",
    "........OSO.ONNNO.......",
    "........OSO..ONNNO......",
    ".........O....ONNNO.....",
    "...............OOOO.....",
    "........................",
    "........................",
]

FLAMER = [
    "........................",
    "........................",
    "..OOOOOOOOOOOOOOOO......",
    ".OKkkkkkkkkkkkkkkKO.....",
    ".OKKKKKKKKKKKKKKKKKOFf..",
    ".OOOOOOOOOOOOOOOOOO.....",
    "..K.OSO.ORrO.OSO........",
    "..K.OSO.ORrO.OKO........",
    "..KK.OO.ORrO..OO........",
    "....KKKKOOOO............",
    "........................",
    "........................",
]

SNIPER = [
    "........................",
    "........OOOOO...........",
    "........OkKkO...........",
    ".OOOOOOOOOOOOOOOOOOOOOO.",
    "OnNNNOKKKKKKKKKkkkkkkkkM",
    "OnnNNOKKKKKKKKKOOOOOOOO.",
    ".OOOOOO.OSO.OKO.........",
    "........OSO.OKO.........",
    ".........O...O..........",
    "........................",
    "........................",
    "........................",
]

SHOTGUN = [
    "........................",
    "........................",
    ".OOOOOOOOOOOOOOOOOOOO...",
    "OnNNNOKKKKKKKKKKKKKKKM..",
    "OnnNNOkkkkkkkkkkkkkkkM..",
    ".OOOOOOOOOOOOOOOOOOOO...",
    "....OSO...ONNnO.........",
    "....OSO...ONNnO.........",
    ".....O.....OOO..........",
    "........................",
    "........................",
    "........................",
]

GRENADE_LAUNCHER = [
    "........................",
    "........................",
    "..OOOOOOOOOOOOOOOOO.....",
    ".OOKKKKKKKKKKKKKKKOOO...",
    ".OKRRRRRROKKKKKKkkkOM...",
    ".OKRrrrrROKKKKKKkkkOM...",
    ".OOOOOOOOOOOOOOOOOOO....",
    "....OSO.....OSO.........",
    "....OSO.....OKO.........",
    ".....O.......O..........",
    "........................",
    "........................",
]

FLASH_FRAMES = [
    [
        "............",
        "............",
        "............",
        "............",
        ".....f......",
        "....fWf.....",
        ".....f......",
        "............",
        "............",
        "............",
        "............",
        "............",
    ],
    [
        "............",
        ".....F......",
        ".....f......",
        "....fWf.....",
        "..FfWWWfF...",
        "....fWf.....",
        ".....f......",
        ".....F......",
        "............",
        "............",
        "............",
        "............",
    ],
    [
        "............",
        "............",
        "...F...F....",
        "............",
        ".F....f...F.",
        "............",
        "...F....F...",
        "............",
        "............",
        "............",
        "............",
        "............",
    ],
]
for i, g in enumerate(FLASH_FRAMES):
    assert len(g) == 12 and all(len(r) == 12 for r in g), ('FLASH', i)

W, H = 24, 12
for name, g in (('PISTOL', PISTOL), ('AK47', AK47), ('FLAMER', FLAMER),
                ('SNIPER', SNIPER), ('SHOTGUN', SHOTGUN),
                ('GRENADE_LAUNCHER', GRENADE_LAUNCHER)):
    assert len(g) == H, (name, len(g))
    assert all(len(r) == W for r in g), (name, [len(r) for r in g])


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

WEAPONS = [('pistol', PISTOL), ('ak47', AK47), ('flamethrower', FLAMER),
           ('sniper', SNIPER), ('shotgun', SHOTGUN),
           ('grenade_launcher', GRENADE_LAUNCHER)]
for name, grid in WEAPONS:
    write_png(os.path.join(out_dir, name + '.png'), to_pixels(grid), W, H)

flash_sheet = []
for y in range(12):
    row = []
    for f in FLASH_FRAMES:
        row.extend(PALETTE[ch] for ch in f[y])
    flash_sheet.append(row)
write_png(os.path.join(out_dir, 'muzzle_flash_sheet.png'), flash_sheet, 36, 12)

k, gap = 12, 8
pw = (W * k + gap) * len(WEAPONS) - gap
preview = [[None] * pw for _ in range(H * k)]
for i, (name, grid) in enumerate(WEAPONS):
    up = upscale(to_pixels(grid), k)
    x0 = i * (W * k + gap)
    for y in range(H * k):
        for x in range(W * k):
            preview[y][x0 + x] = up[y][x]
write_png(os.path.join(out_dir, 'preview_weapons.png'), preview, pw, H * k)
print('done')
