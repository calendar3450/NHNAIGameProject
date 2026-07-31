# -*- coding: utf-8 -*-
"""Generate the Gatling Warlord boss sheets (기관 군신상, second boss).

War-god apex of the rusted-construct faction: a hulking horned war-statue
on a stone pedestal, same iron gray + rust + amber glow palette as
boss_idol. Left arm is a triple-barrel gatling stack (muzzles face the
viewer's left; runtime flipX mirrors it), the chest carries the big amber
laser lens, and the boss accent is menacing VIOLET — seal runes on the
pauldrons/belt plus two floating rune shards that power the mode-seal
and homing magic.

Layers: PEDESTAL (static stone base) + TORSO (statue body incl. gatling)
+ RUNES (floating violet shards that bob on their own beat).

idle sheet: 4 frames (base, servo dip, barrel rotate + rune dip, glow dim)
fire sheet: 4 frames (spin-up muzzle blaze, sustained fire glow,
cooling barrels, settle) — lens, visor, grille and pedestal slits blaze
together while the seal runes flash violet.  32x32 per frame.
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
    'C': (38, 40, 52),       # recess (visor, grille, bores) — glows when firing
    'E': (255, 176, 60),     # amber glow
    'Y': (255, 232, 160),    # glow core / muzzle flash
    'd': (150, 92, 40),      # glow dimmed
    'V': (110, 48, 160),     # seal rune violet (boss accent)
    'v': (196, 120, 240),    # seal rune flash
}

W = H = 32

# 뿔 달린 투구 + 바이저 눈 + 가슴의 대형 레이저 렌즈 + 왼팔 3연장 개틀링.
# 어깨/허리에는 봉인 룬(보라)이 새겨져 있다. 좌우 거의 대칭(개틀링만 한쪽).
TORSO = [
    "...OO.........OOOO.........OO...",
    "...OGGO.......OGGO.......OGGO...",
    "....OGGO.....OGHHGO.....OGGO....",
    ".....OGrO..OOOOOOOOOO..OrGO.....",
    "......OGrOOGHHGGGGHHGOOrGO......",
    "..........OGgggGGgggGO..........",
    "..........OgCEECCEECgO..........",
    "..........OGgCgCCgCgGO..........",
    "..........OOOOOOOOOOOO..........",
    "..OOOOOOOOOOOOOOOOOOOOOOOOOOOO..",
    "..OGHHGGGOGGGGGGGGGGGGOGGGRRrO..",
    "..OGVvVGGOGggGGGGGGggGOGGVvVGO..",
    ".OOOOOOOOOOGGgGGGGgGGOOOOOOOOOO.",
    ".OOOOOOGgOOGgCCCCCCgGOOGHGGGGgO.",
    "OCCHHHGGgOOgCEEEEEECgOOGGGGRGgO.",
    "OCCGGGgGgOOgCEYYYYECgOOGGgVgGgO.",
    ".OOOOOOGgOOgCEYYYYECgOOGgVvVgGO.",
    "OCCHHHGGgOOgCEEEEEECgOOGGgVgRgO.",
    "OCCGGGgGgOOGgCCCCCCgGOOGgGGRGgO.",
    ".OOOOOOGgOOGGgGGGGgGGOOgGGGGGgO.",
    "OCCHHHGGgOOGgGGGGRRgGOOgCgCgCgO.",
    "OCCGGGgGgOOGGgggggGGGOOgGGGGGgO.",
    ".OOOOOOOOOOGgGGGGGGgGOOOOOOOOOO.",
    "..........OGVvVGGVvVGO..........",
    "..........OGgGGGGGGgGO..........",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
]

# 석재 받침대 — 보스가 딛고 선 신전 기단. 총안 홈(C)이 발사 시 함께 달아오른다.
PEDESTAL = [
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "......OOOOOOOOOOOOOOOOOOOO......",
    ".....OGHGGGGGGGGGGGGGGGGRrO.....",
    ".....OGgCCgCCgCCgCCgCCgGRrO.....",
    ".....OGgCCgCCgCCgCCgCCgGRrO.....",
    ".....OggggggggggggggggggggO.....",
    ".....OOOOOOOOOOOOOOOOOOOOOO.....",
    "................................",
]

for name, grid in (('TORSO', TORSO), ('PEDESTAL', PEDESTAL)):
    assert len(grid) == H, (name, len(grid))
    assert all(len(row) == W for row in grid), (name, [len(r) for r in grid])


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


# 개틀링 총열 블록(rows 14-21, x0-6) — 스탬프 교체로 회전/발사를 표현
BARRELS_A = [
    "OCCHHHG",
    "OCCGGGg",
    ".OOOOOO",
    "OCCHHHG",
    "OCCGGGg",
    ".OOOOOO",
    "OCCHHHG",
    "OCCGGGg",
]
BARRELS_B = [           # 하이라이트 줄이 아래로 밀린 회전 프레임
    "OCCGGGg",
    "OCCHHHG",
    ".OOOOOO",
    "OCCGGGg",
    "OCCHHHG",
    ".OOOOOO",
    "OCCGGGg",
    "OCCHHHG",
]
BARRELS_BLAZE = [       # 스핀업 순간: 총구 화염이 프레임 밖까지 뻗는다
    "YYYHHHG",
    "YYYHHGg",
    "EOOOOOO",
    "YYYHHHG",
    "YYYHHGg",
    "EOOOOOO",
    "YYYHHHG",
    "YYYHHGg",
]
BARRELS_SUSTAIN = [     # 지속 사격: 총구만 백열
    "EYYHHHG",
    "EYYGGGg",
    ".OOOOOO",
    "EYYHHHG",
    "EYYGGGg",
    ".OOOOOO",
    "EYYHHHG",
    "EYYGGGg",
]
BARRELS_COOL = [        # 냉각: 총구가 검붉게 달아오른 채 식는다
    "OrrRGGG",
    "OrrRGGg",
    ".OOOOOO",
    "OrrRGGG",
    "OrrRGGg",
    ".OOOOOO",
    "OrrRGGG",
    "OrrRGGg",
]

GATLING_TOP, GATLING_LEFT = 14, 0


def with_barrels(grid, pattern):
    return stamp(grid, GATLING_TOP, GATLING_LEFT, pattern)


# 떠다니는 봉인 룬 조각 — 뿔 옆에서 본체와 다른 박자로 둥실거린다
RUNE = [
    ".O.",
    "OVO",
    ".O.",
]

RUNES = stamp(stamp(blank(), 5, 1, RUNE), 6, 28, RUNE)


def merge(*grids):
    """Overlay grids; later non-empty pixels win."""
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
    """Sink 1px (servo dip / recoil brace; bottom rows are empty air)."""
    return ['.' * W] + grid[:-1]


def dim(grid):
    """Glow fades to embers (lens ring dims, the core keeps a faint glow)."""
    return [r.replace('E', 'd').replace('Y', 'E') for r in grid]


def rune_flare(grid):
    """Seal magic energized: violet runes flash bright."""
    return [r.replace('V', 'v') for r in grid]


def fire_burst(grid):
    """Firing moment: lens/visor/grille/slits blaze, seal runes flash."""
    return [r.replace('E', 'Y').replace('C', 'E').replace('V', 'v') for r in grid]


def fire_hot(grid):
    """Sustained fire: every recess still glowing."""
    return [r.replace('C', 'E') for r in grid]


def fire_cooling(grid):
    """Recesses cool down to dark rust embers."""
    return [r.replace('C', 'r') for r in grid]


# idle: 본체는 f2에서 가라앉고(서보 호흡) 룬은 f3~f4에서 가라앉는다.
# 총열 하이라이트는 f3~f4에서 밀려 천천히 도는 것처럼 보인다. f4는 렌즈 감광.
IDLE_FRAMES = [
    merge(PEDESTAL, TORSO, RUNES),
    merge(PEDESTAL, down(TORSO), RUNES),
    merge(PEDESTAL, with_barrels(TORSO, BARRELS_B), down(RUNES)),
    merge(PEDESTAL, dim(with_barrels(TORSO, BARRELS_B)), down(RUNES)),
]

# fire: f1~f2는 반동으로 본체가 내려앉은 채 총구 화염 + 전신 발광,
# f3에서 총열이 검붉게 식고 f4에서 원상 복귀.
FIRE_FRAMES = [
    merge(fire_burst(PEDESTAL),
          down(with_barrels(fire_burst(TORSO), BARRELS_BLAZE)),
          rune_flare(RUNES)),
    merge(fire_hot(PEDESTAL),
          down(with_barrels(fire_hot(TORSO), BARRELS_SUSTAIN)),
          rune_flare(RUNES)),
    merge(fire_cooling(PEDESTAL),
          with_barrels(fire_cooling(TORSO), BARRELS_COOL),
          RUNES),
    merge(PEDESTAL, TORSO, RUNES),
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


write_sheet('boss_warlord_idle_sheet.png', IDLE_FRAMES)
write_sheet('boss_warlord_fire_sheet.png', FIRE_FRAMES)
write_preview('preview_boss_warlord.png', IDLE_FRAMES)
write_preview('preview_boss_warlord_fire.png', FIRE_FRAMES)
print('done')
