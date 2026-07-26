# -*- coding: utf-8 -*-
"""Generate the temple stone door slab (20x120 px = 1x6 units, PPU 20).

The slab is 2 units taller than the 4-unit doorway on purpose: the extra unit at
each end tucks behind the wall tilemap (door sorts below walls), so a small
alignment error can never show a gap between door and wall."""
import zlib, struct, os, sys

O = (26, 28, 44)        # outline
G = (150, 150, 165)     # stone highlight
g = (112, 112, 128)     # stone mid
d = (78, 78, 94)        # stone dark
c = (48, 48, 62)        # seam
s = (170, 145, 100)     # gold emblem
S = (132, 112, 80)      # gold dark

W, H = 20, 120
SEAMS = (16, 32, 48, 72, 88, 104)      # horizontal block seams
EMBLEM_CX, EMBLEM_CY, EMBLEM_R = 9.5, 59.5, 5.5


def color_at(x, y):
    if x == 0 or x == W - 1 or y == 0 or y == H - 1:
        return O

    # 중앙 다이아몬드 문양
    dist = abs(x - EMBLEM_CX) + abs(y - EMBLEM_CY)
    if dist <= EMBLEM_R:
        return S if dist > EMBLEM_R - 1.5 else s

    if y in SEAMS:
        return c
    if y - 1 in SEAMS or y == 1:
        return G          # 각 블록 윗면 하이라이트
    if y + 1 in SEAMS or y == H - 2:
        return d          # 각 블록 아랫면 음영

    # 마모 파임 몇 개 (결정적 의사난수)
    if (x * 31 + y * 17) % 53 == 0:
        return d
    return g


def write_png(path, w, h):
    raw = b''
    for y in range(h):
        raw += b'\x00'
        for x in range(w):
            raw += bytes(color_at(x, y)) + b'\xff'

    def chunk(tag, data):
        payload = tag + data
        return struct.pack('>I', len(data)) + payload + struct.pack('>I', zlib.crc32(payload))

    png = (b'\x89PNG\r\n\x1a\n'
           + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0))
           + chunk(b'IDAT', zlib.compress(raw, 9))
           + chunk(b'IEND', b''))
    with open(path, 'wb') as f:
        f.write(png)


out_dir = sys.argv[1]
os.makedirs(out_dir, exist_ok=True)
write_png(os.path.join(out_dir, 'temple_door.png'), W, H)
print('done')
