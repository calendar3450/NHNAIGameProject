# -*- coding: utf-8 -*-
"""Generate the floating idol head boss sheets (Chase-pattern boss).

Apex of the rusted-construct faction: same iron gray + rust + amber glow
palette, plus a broken teal gem on the forehead as the boss accent.
Fully front-facing and symmetric to match the ring-shot bullet pattern;
one sheet covers every move direction (runtime flipX only mirrors rust).

Layers: HEAD (carved face: angry brow, gritted teeth, cheek crack) +
floating DEBRIS rocks that bob on a different beat than the head and
kick upward on the ring shot for recoil.

idle sheet: 4 frames (base, head dip, debris dip, glow dim) at 32x32.
fire sheet: 4 frames (burst+debris kick, hot, cooling, settle) —
eyes, mouth, and cheek crack blaze together; the gem flashes teal.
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
    'C': (38, 40, 52),       # recess (eyes, mouth, crack) — glows when firing
    'E': (255, 176, 60),     # amber glow
    'Y': (255, 232, 160),    # glow core
    'd': (150, 92, 40),      # glow dimmed
    'T': (36, 128, 122),     # forehead gem (boss accent)
    't': (94, 190, 178),     # gem highlight / flash
}

W = H = 32

# 왕관(중앙 총안이 한 단 높음, 오른쪽은 녹슬어 부서짐) + 조각된 얼굴 + 좁아지는 턱
HEAD = [
    ".............OOOOOO.............",
    "....OOOO.....OGGGGO.....OOOO....",
    "....OGGO.....OGHHGO.....OrrO....",
    "...OOOOOOOOOOOOOOOOOOOOOOOOOO...",
    "...OGHHGGGGGGGGGGGGGGGGGGRRrO...",
    "...OGGGGGGGGGGgTTgGGGGGGGGGRrO..",
    "...OGGGGGGGGGGgTtTTgGGGGGGGGrO..",
    "...OGGGGGGGGGGGgTTgGGGGGGGGGGO..",
    "...OGGgggggGGGGGGGGGGgggggGGGO..",
    "...OGGGCCCCCCgGGGGgCCCCCCGGGGO..",
    "...OGGGCEYYECGGGGGGCEYYECGGGGO..",
    "...OGGGCEYYECGGGGGGCEYYECGGGGO..",
    "...OGGGCCCCCCGGGGGGCCCCCCGGGGO..",
    "...OGGgGGGGGGGgGGgGGGGCGGGRrO...",
    "...OGGgGGGGGGGgGGgGGGGGCGGGrO...",
    "...OGGgGGGGGGgGGGGgGGGGCGGGGO...",
    "...OGGGGGGGGGgggggggGGGGGGGGO...",
    "...OGgGGGGGGGGGGGGGGGGGGGGgGO...",
    "...OGGGGgCCgCCgCCgCCgCCgGGGGO...",
    "...OGGGGgCCgCCgCCgCCgCCgGGGGO...",
    "...OGgGGGGGGGGGGGGGGGRRGgGGGO...",
    "....OgGGGGGGGGGGGGGGGGGGGGgO....",
    ".....OGGGGGGGGGGGGGRRGGGGGO.....",
    "......OgGGGGGGGGGGGGRrGGGO......",
    ".......OggGGgGGGGGGgGGggO.......",
    "........OggggggggggggggO........",
    ".........OOOOOOOOOOOOOO.........",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
]

assert len(HEAD) == H, len(HEAD)
assert all(len(r) == W for r in HEAD), [len(r) for r in HEAD]


def blank():
    return ['.' * W] * H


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


# 떠다니는 깨진 돌 조각 — 본체와 다른 박자로 둥실거린다
ROCK_SMALL = [
    ".O.",
    "OGO",
    ".O.",
]
ROCK_TALL = [
    ".O.",
    "OGO",
    "OrO",
    ".O.",
]

DEBRIS_L = stamp(stamp(blank(), 1, 0, ROCK_SMALL), 21, 0, ROCK_TALL)
DEBRIS_R = stamp(stamp(blank(), 1, 29, ROCK_SMALL), 20, 29, ROCK_TALL)


def merge(*grids):
    """Overlay grids; later non-empty pixels win (no overlaps by design)."""
    out = []
    for y in range(H):
        row = list('.' * W)
        for g in grids:
            for x, ch in enumerate(g[y]):
                if ch != '.':
                    row[x] = ch
        out.append(''.join(row))
    return out


def down(grid):
    """Sink 1px (bottom rows are empty air)."""
    return ['.' * W] + grid[:-1]


def up(grid):
    """Rise 1px (top rows are empty air for the debris)."""
    return grid[1:] + ['.' * W]


def dim(grid):
    """Glow fades to embers."""
    return [r.replace('Y', 'E').replace('E', 'd') for r in grid]


def fire_burst(grid):
    """Ring-shot moment: eyes, mouth, and crack blaze; the gem flashes teal."""
    return [r.replace('E', 'Y').replace('C', 'E').replace('T', 't') for r in grid]


def fire_hot(grid):
    """Right after the shot: the recesses still glowing."""
    return [r.replace('C', 'E') for r in grid]


def fire_cooling(grid):
    """The recesses cool down to dark rust embers."""
    return [r.replace('C', 'r') for r in grid]


# idle: 머리는 f1에서, 잔해는 f2~f3에서 가라앉는다 — 서로 다른 박자의 부유감
IDLE_FRAMES = [
    merge(HEAD, DEBRIS_L, DEBRIS_R),
    merge(down(HEAD), DEBRIS_L, DEBRIS_R),
    merge(HEAD, down(DEBRIS_L), down(DEBRIS_R)),
    merge(dim(HEAD), down(DEBRIS_L), down(DEBRIS_R)),
]

# fire: 발사 순간 잔해가 1px 튀어오르며 반동을 표현한다
FIRE_FRAMES = [
    merge(fire_burst(HEAD), up(DEBRIS_L), up(DEBRIS_R)),
    merge(fire_hot(HEAD), up(DEBRIS_L), up(DEBRIS_R)),
    merge(fire_cooling(HEAD), DEBRIS_L, DEBRIS_R),
    merge(HEAD, DEBRIS_L, DEBRIS_R),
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


write_sheet('boss_idol_idle_sheet.png', IDLE_FRAMES)
write_sheet('boss_idol_fire_sheet.png', FIRE_FRAMES)
write_preview('preview_boss_idol.png', IDLE_FRAMES)
write_preview('preview_boss_idol_fire.png', FIRE_FRAMES)
print('done')
