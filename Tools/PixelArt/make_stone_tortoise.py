# -*- coding: utf-8 -*-
"""Generate the stone tortoise tanker enemy sheets (ripple ring-shot tanker).

석조 현무 — 신전 폐허의 녹슨 석상 진영(철회색 + 녹 + 호박빛 눈) 소속의
고체력 탱커. 등껍질 중앙에 파문(波紋) 룬이 새겨져 있고, 공격 시 룬에서
물결처럼 퍼지는 충격파가 껍질 표면을 타고 바깥으로 번진다.
악센트: 짙은 이끼 초록 + 물빛 청록 글로우 (동심원 탄막 테마).

Front-facing symmetric silhouette: one sheet covers every move direction
(runtime flipX only mirrors rust/moss).

idle sheet: 4 frames (base, glyph soft pulse, breath dip + bright pulse,
breath dip + eye dim) at 28x28.
fire sheet: 4 frames (glyph blaze + inner ripple, mid ripple, rim wash,
settle) — the shockwave ring expands across the shell like a water ripple.
"""
import zlib, struct, os, sys

PALETTE = {
    '.': None,
    'O': (26, 28, 44),       # outline (project standard)
    'G': (96, 100, 112),     # iron gray body
    'H': (134, 140, 152),    # gray highlight
    'g': (62, 66, 80),       # dark gray shade / carving
    'R': (168, 92, 46),      # rust
    'r': (118, 60, 34),      # dark rust
    'M': (74, 112, 66),      # deep moss green (accent)
    'C': (40, 52, 72),       # glyph ring recess (물빛 음각) — glows when firing
    'c': (40, 52, 72),       # glyph center dot — pulses while idle
    's': (62, 66, 80),       # shell rim stone — washes blue as the wave exits
    'E': (255, 176, 60),     # amber eye glow
    'Y': (255, 232, 160),    # eye core
    'd': (150, 92, 40),      # eye dimmed
    'B': (58, 150, 190),     # water-blue glow (ripple accent)
    'W': (120, 215, 230),    # cyan glow (ripple wave)
    'U': (214, 246, 250),    # glow core (glyph blaze)
}

W = H = 28

# 돔형 등껍질(이끼 얼룩 + 녹 얼룩 + 룬에서 방사되는 갑판 이음새)
# + 테두리 스커트 + 정면 머리(눈썹/눈/뺨) + 발톱 달린 뭉툭한 다리
BASE = [
    "............................",
    "............................",
    "..........OOOOOOOO..........",
    "........OGHHHHHHHHGO........",
    "......OGHHGGGGGGGGHHGO......",
    ".....OGHGGGGGGGGGGGGHGO.....",
    "....OGHGGgGGGGGGGGgGGHGO....",
    "...OGGMGGGgGGGGGGgGGGMGGO...",
    "..OGMMGGGGGGGGGGGGGGGGMMGO..",
    "..OGGGGGGGGGGGGGGGGGGGRrGO..",
    ".OGGGGGGGGGGGGGGGGGGGGGRrGO.",
    ".OGHHGGGGGGGGGGGGGGGGGGGGGO.",
    ".OGMGGGGGGGGGGGGGGGGGGGGMGO.",
    ".OGMMGGGGGGGGGGGGGGGGGGMMGO.",
    ".OgGGGGGGGgGGGGGGgGGGGGGGgO.",
    "..OgGGGGGgGGGGGGGGgGGGGGgO..",
    ".OssRssssssssssssssssssRssO.",
    ".OOOOOOOOOOOOOOOOOOOOOOOOOO.",
    "..OGGGGO.OGHHHHHHGO.OGGGGO..",
    "..OGgGGO.OGggGGggGO.OGGgGO..",
    "..OGgGGO.OGEYGGYEGO.OGGgGO..",
    ".OGGGGGO.OMGGggGGMO.OGGGGGO.",
    ".OGgGgGO.OGGggggGGO.OGgGgGO.",
    ".OOOOOOO..OgGGGGgO..OOOOOOO.",
    "...........OOOOOO...........",
    "............................",
    "............................",
    "............................",
]

assert len(BASE) == H, len(BASE)
assert all(len(r) == W for r in BASE), [len(r) for r in BASE]


def stamp(grid, top, left, pattern):
    """Place a small pattern onto a copy of grid ('.' in pattern is transparent)."""
    out = list(grid)
    for dy, prow in enumerate(pattern):
        row = list(out[top + dy])
        for dx, ch in enumerate(prow):
            if ch != '.':
                row[left + dx] = ch
        out[top + dy] = ''.join(row)
    return out


# 파문 룬 — 등껍질 중앙, 동심원 탄막을 예고하는 물결 무늬
GLYPH = [
    "..CC..",
    ".C..C.",
    "C.cc.C",
    "C.cc.C",
    ".C..C.",
    "..CC..",
]

# 발사 충격파 링 — 룬에서 시작해 껍질 표면을 타고 바깥으로 번진다
RING_IN = [
    "...WWWW...",
    "..W....W..",
    ".W......W.",
    "W........W",
    "W........W",
    ".W......W.",
    "..W....W..",
    "...WWWW...",
]

RING_MID = [
    ".....WWWWWW.....",
    "...WW......WW...",
    "..W..........W..",
    ".W............W.",
    "W..............W",
    "W..............W",
    "W..............W",
    "W..............W",
    ".W............W.",
    "..W..........W..",
    "...WW......WW...",
    ".....WWWWWW.....",
]

BASE = stamp(BASE, 8, 11, GLYPH)


def down(grid):
    """Sink 1px — slow tanker breathing (bottom rows are empty air)."""
    return ['.' * W] + grid[:-1]


def pulse_soft(grid):
    """Glyph center dot glows faint water-blue."""
    return [r.replace('c', 'B') for r in grid]


def pulse_bright(grid):
    """Glyph center dot glows bright cyan."""
    return [r.replace('c', 'W') for r in grid]


def dim(grid):
    """Amber eyes fade to embers."""
    return [r.replace('Y', 'E').replace('E', 'd') for r in grid]


def fire_burst(grid):
    """Shot moment: the whole glyph blazes and eyes flash."""
    return [r.replace('c', 'U').replace('C', 'W').replace('E', 'Y') for r in grid]


def fire_hot(grid):
    """Wave travelling: glyph still glowing water-blue."""
    return [r.replace('c', 'W').replace('C', 'B') for r in grid]


def fire_cooling(grid):
    """Wave exits: the shell rim washes blue, glyph cools."""
    return [r.replace('c', 'B').replace('s', 'B') for r in grid]


IDLE_FRAMES = [
    BASE,
    pulse_soft(BASE),
    down(pulse_bright(BASE)),
    down(dim(pulse_soft(BASE))),
]

FIRE_FRAMES = [
    stamp(fire_burst(BASE), 7, 9, RING_IN),
    stamp(fire_hot(BASE), 5, 6, RING_MID),
    fire_cooling(BASE),
    BASE,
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
        upx = upscale(to_pixels(f), k)
        x0 = i * (W * k + gap)
        for y in range(H * k):
            for x in range(W * k):
                preview[y][x0 + x] = upx[y][x]
    write_png(os.path.join(out_dir, name), preview, pw, H * k)


write_sheet('stone_tortoise_idle_sheet.png', IDLE_FRAMES)
write_sheet('stone_tortoise_fire_sheet.png', FIRE_FRAMES)
write_preview('preview_stone_tortoise.png', IDLE_FRAMES)
write_preview('preview_stone_tortoise_fire.png', FIRE_FRAMES)
print('done')
