# -*- coding: utf-8 -*-
"""Generate grenade shell projectile frames (16x16, 4-frame spin).

유탄발사기 투사체 외형: 둥근 포탄(건메탈)에 붉은 띠가 프레임마다 회전해
빙글빙글 도는 느낌을 낸다. flame_spray_*와 같은 16x16 / PPU 20 규격.
"""
import math
import os
import struct
import sys
import zlib

PALETTE = {
    'O': (26, 28, 44),       # outline
    'K': (52, 58, 68),       # gunmetal
    'k': (86, 108, 134),     # gunmetal light (highlight)
    'R': (177, 62, 83),      # band red
    'r': (115, 41, 48),      # band red dark
    'f': (255, 205, 60),     # fuse spark yellow
}

SIZE = 16
CENTER = (SIZE - 1) / 2.0
RADIUS = 4.6


def build_frame(band_angle_deg):
    grid = [[None] * SIZE for _ in range(SIZE)]
    band = math.radians(band_angle_deg)
    band_dir = (math.cos(band), math.sin(band))
    for y in range(SIZE):
        for x in range(SIZE):
            dx, dy = x - CENTER, y - CENTER
            dist = math.hypot(dx, dy)
            if dist > RADIUS + 0.6:
                continue
            if dist > RADIUS - 0.4:
                grid[y][x] = PALETTE['O']
                continue
            # 띠: 회전축에 수직인 좁은 영역
            along = dx * band_dir[0] + dy * band_dir[1]
            if abs(along) < 1.0:
                grid[y][x] = PALETTE['R'] if dy < 0 else PALETTE['r']
            else:
                grid[y][x] = PALETTE['K']
    # 좌상단 고정 하이라이트 (광원)
    hx, hy = int(CENTER - 2), int(CENTER - 2)
    for px, py in ((hx, hy), (hx + 1, hy)):
        if grid[py][px] == PALETTE['K']:
            grid[py][px] = PALETTE['k']
    # 뒤쪽(왼쪽) 신관 불꽃 한 점 — 진행 방향 +X 기준
    sx, sy = int(CENTER - RADIUS) - 1, int(CENTER)
    grid[sy][sx] = PALETTE['f']
    return grid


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


out_dir = sys.argv[1]
os.makedirs(out_dir, exist_ok=True)
for i, angle in enumerate((0, 45, 90, 135)):
    write_png(os.path.join(out_dir, f'grenade_shell_{i}.png'),
              build_frame(angle), SIZE, SIZE)

# 미리보기 (4프레임 가로 나열, 8배 확대)
k, gap = 8, 4
pw = (SIZE * k + gap) * 4 - gap
preview = [[None] * pw for _ in range(SIZE * k)]
for i, angle in enumerate((0, 45, 90, 135)):
    frame = build_frame(angle)
    x0 = i * (SIZE * k + gap)
    for y in range(SIZE * k):
        for x in range(SIZE * k):
            preview[y][x0 + x] = frame[y // k][x // k]
write_png(os.path.join(out_dir, 'preview_grenade_shell.png'), preview, pw, SIZE * k)
print('done')
