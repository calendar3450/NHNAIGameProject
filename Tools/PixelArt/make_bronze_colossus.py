# -*- coding: utf-8 -*-
"""Generate the bronze colossus enemy sheets (high-HP tanker).

Temple-ruins construct faction: bronze + verdigris statue body on a gray
stone plinth, amber charge core in the chest. Front view only — the
colossus barely moves; everything is told through the core glow.

idle sheet: 4 frames (base, core pulse, base, glow dim) at 28x28.
fire sheet: 4 frames (charge, burst, cooling, settle) — the chest core
overloads first, then every crack/groove/plinth fissure blazes at once
and the verdigris flashes bright teal (Ezreal-ult style charged volley).
"""
import zlib, struct, os, sys

PALETTE = {
    '.': None,
    'O': (26, 28, 44),       # outline (project standard)
    'B': (150, 108, 60),     # bronze body
    'N': (196, 152, 96),     # bronze highlight
    'b': (104, 72, 44),      # dark bronze shade
    'V': (60, 140, 122),     # verdigris (teal-green patina)
    'v': (40, 96, 88),       # dark verdigris
    't': (128, 214, 196),    # verdigris flash (burst only)
    'G': (96, 100, 112),     # plinth stone gray
    'H': (134, 140, 152),    # stone highlight
    'g': (62, 66, 80),       # dark stone / carving shade
    'R': (168, 92, 46),      # rust
    'r': (118, 60, 34),      # dark rust
    'C': (38, 40, 52),       # crack / recess — glows when firing
    'E': (255, 176, 60),     # amber glow
    'Y': (255, 232, 160),    # glow core
    'd': (150, 92, 40),      # glow dimmed / warming crack
}

W = H = 28

# 넓은 투구 머리(가로 눈빛 슬릿) + 떡 벌어진 어깨(청록 녹 패치) + 가슴 충전 코어 +
# 몸통과 틈으로 분리되어 늘어진 기둥 팔과 주먹, 세로 홈을 새긴 조각상 하반신,
# 회색 석재 받침대 위에 선다 — 받침대 균열도 발사 순간 함께 타오른다
BASE = [
    "............................",
    "..........OOOOOOOO..........",
    ".........OBNNBBBBbO.........",
    ".........OBBBBBBBbO.........",
    ".........OCEEYYEECO.........",
    ".........ObbBBBBbbO.........",
    ".OOOOOOOOOOOOOOOOOOOOOOOOOO.",
    "OBNNBBBVVBBBBBBBBBBVVBBBRRrO",
    "OBNBBBVvBBBBBBBBBBBBvVBBBRrO",
    "OBBBbOOObBBBBBBBBBBbOOObBBrO",
    "OBBBbO.OBbgCCCCCCgbBO.ObBRrO",
    "OBNBbO.OCbCEYYYYECbCO.OBBRrO",
    "ObBVbO.OBbCEYYYYECbBO.OVBrrO",
    "OBBBbO.OBbCEEYYEECbBO.OBBbrO",
    "OBbBbO.OBbgCCCCCCgbBO.ObBRrO",
    "OBBVbO.OBVvBBBBBBvVBO.OBVrrO",
    "ObBBbO.OgBBBbCCbBBBgO.OBbBrO",
    "ONBBBbOOgbBBBBBBBBbgOObBBBrO",
    "OBBNBbOOgbCBBBBBBCbgOOBBRbrO",
    "ONBbBBOOgbCBBBBRrCbgOObNBBrO",
    ".OOOOO.OgbbCBBBBCbbgO.OOOOO.",
    ".......OgbbCBBBBCbbgO.......",
    "..OOOOOOOOOOOOOOOOOOOOOOOO..",
    ".OgGGHGGGGGGGGGGGGGGGGRrGgO.",
    ".OgGGGGCGGGGGGGGGGCGGGGRrgO.",
    ".OggggggggggggggggggggggggO.",
    "..OOOOOOOOOOOOOOOOOOOOOOOO..",
    "............................",
]

assert len(BASE) == H, len(BASE)
assert all(len(r) == W for r in BASE), [len(r) for r in BASE]


def pulse(grid):
    """Core swells brighter for a beat."""
    return [r.replace('E', 'Y') for r in grid]


def dim(grid):
    """Glow sinks to embers."""
    return [r.replace('Y', 'E').replace('E', 'd') for r in grid]


def fire_charge(grid):
    """Charge-up: the core overloads white-hot, every crack warms to ember."""
    return [r.replace('E', 'Y').replace('C', 'd') for r in grid]


def fire_burst(grid):
    """Unleash: cracks, leg grooves and plinth fissures blaze; verdigris flashes teal."""
    return [r.replace('E', 'Y').replace('C', 'E')
             .replace('V', 't').replace('v', 't') for r in grid]


def fire_cooling(grid):
    """Cracks cool down to dark rust embers, core back to normal."""
    return [r.replace('C', 'r') for r in grid]


IDLE_FRAMES = [BASE, pulse(BASE), BASE, dim(BASE)]
FIRE_FRAMES = [fire_charge(BASE), fire_burst(BASE), fire_cooling(BASE), BASE]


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


write_sheet('bronze_colossus_idle_sheet.png', IDLE_FRAMES)
write_sheet('bronze_colossus_fire_sheet.png', FIRE_FRAMES)
write_preview('preview_bronze_colossus.png', IDLE_FRAMES)
write_preview('preview_bronze_colossus_fire.png', FIRE_FRAMES)
print('done')
