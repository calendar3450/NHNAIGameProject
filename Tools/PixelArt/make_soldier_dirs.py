# -*- coding: utf-8 -*-
"""Generate 5-direction soldier idle + dash sheets (front/back/side/front-diag/back-diag).

Left-facing variants come from runtime flipX; the gun is a separate rotating layer.
Idle sheet: 4 frames (base, head-bob, base, blink) at 20x20.
Dash sheet: 2 frames (lunge-stretch with speed lines, airborne tuck) at 20x20.
"""
import zlib, struct, os, sys

PALETTE = {
    '.': None,
    'O': (16, 18, 28),       # outline (dark navy)
    'E': (86, 98, 124),      # armor gunmetal
    'h': (132, 146, 174),    # helmet/armor highlight
    'e': (54, 62, 82),       # armor shadow
    'S': (68, 78, 100),      # faceplate / gloves
    'w': (120, 214, 255),    # visor glow (blinks off)
    'V': (33, 38, 52),       # tactical vest (near-black)
    'B': (24, 28, 38),       # boots
    'L': (110, 200, 235),    # dash speed line (cyan)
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
    ".....OSwwwwSO.......",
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
    ".....OSSSwwwO.......",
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
    ".....OSSwwwwO.......",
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

# 대시 다리 — 앞으로 내지른 런지(stretch)와 공중에 모은 턱(tuck). 발밑 피벗 유지.
DASH_LEGS_STRETCH = [
    "......OEEEEO........",
    ".....Oe....eO.......",
    "....Oe......eO......",
    "....OO......OO......",
    "...OBBO.....OBBO....",
    "....OO.......OO.....",
]

DASH_LEGS_TUCK = [
    "......OEEEEO........",
    "......Oe..eO........",
    ".....OeO..OeO.......",
    ".....OBBO.OBBO......",
    "......OO...OO.......",
    "....................",
]

DIRECTIONS = [
    ('front', FRONT),
    ('back', BACK),
    ('side', SIDE),
    ('front_diag', FRONT_DIAG),
    ('back_diag', BACK_DIAG),
]

# 좌우 대시에서만 몸을 1px 기울이고 잔상 라인을 그린다 (flipX가 왼쪽을 커버).
LATERAL = {'side', 'front_diag', 'back_diag'}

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


def shift_right(row):
    return ('.' + row)[:W]


def drop_1px(rows):
    """Torso-only head dip (rows are the 14 torso rows, not a full grid)."""
    return ["." * W] + rows[0:8] + rows[9:]


def add_trail(grid):
    """Speed-line pixels behind the body (left side; flipX mirrors them)."""
    g = [list(r) for r in grid]
    for y in (6, 11):
        for x in (1, 2):
            if g[y][x] == '.':
                g[y][x] = 'L'
    return [''.join(r) for r in g]


def dash_frames(grid, lateral):
    torso = grid[0:14]
    if lateral:
        # 진행 방향으로 머리를 1px 기울여 돌진감을 준다.
        torso = [shift_right(r) if 1 <= i <= 8 else r for i, r in enumerate(torso)]
        stretch = add_trail(torso + DASH_LEGS_STRETCH)
        tuck = torso + DASH_LEGS_TUCK
    else:
        # 상하 대시는 기울일 축이 없으니 턱 프레임에서 웅크림(1px 딥)으로 대체.
        stretch = torso + DASH_LEGS_STRETCH
        tuck = drop_1px(torso) + DASH_LEGS_TUCK
    for f in (stretch, tuck):
        assert len(f) == H and all(len(r) == W for r in f)
    return [stretch, tuck]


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

def write_sheet(path, fs):
    sheet = []
    for y in range(H):
        row = []
        for f in fs:
            row.extend(PALETTE[ch] for ch in f[y])
        sheet.append(row)
    write_png(path, sheet, W * len(fs), H)


for name, grid in DIRECTIONS:
    write_sheet(os.path.join(out_dir, f'soldier_idle_{name}_sheet.png'), frames(grid))
    write_sheet(os.path.join(out_dir, f'soldier_dash_{name}_sheet.png'),
                dash_frames(grid, name in LATERAL))


def write_preview(path, grids):
    k, gap = 10, 4
    pw = (W * k + gap) * len(grids) - gap
    preview = [[None] * pw for _ in range(H * k)]
    for i, grid in enumerate(grids):
        up = upscale(to_pixels(grid), k)
        x0 = i * (W * k + gap)
        for y in range(H * k):
            for x in range(W * k):
                preview[y][x0 + x] = up[y][x]
    write_png(path, preview, pw, H * k)


write_preview(os.path.join(out_dir, 'preview_directions.png'),
              [g for _, g in DIRECTIONS])
write_preview(os.path.join(out_dir, 'preview_dash.png'),
              [f for name, g in DIRECTIONS for f in dash_frames(g, name in LATERAL)])
print('done')
