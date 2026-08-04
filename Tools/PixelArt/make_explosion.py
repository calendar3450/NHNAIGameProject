# -*- coding: utf-8 -*-
"""Generate explosion burst frames (24x24, 5 frames, one-shot).

유탄 폭발 연출: 밝은 코어 → 화염구 팽창 → 링 분해 → 연기 소산.
가장자리는 각도별 반경 지터로 들쭉하게 만들어 픽셀 폭발 느낌을 낸다.
"""
import math
import os
import struct
import sys
import zlib

WHITE = (255, 255, 255)
YELLOW = (255, 205, 60)
ORANGE = (255, 120, 40)
RED = (177, 62, 83)
DARK_RED = (115, 41, 48)
SMOKE = (52, 58, 68)

SIZE = 24
CENTER = (SIZE - 1) / 2.0


def jitter(x, y, seed, amount):
    """결정적 반경 지터 — 프레임 재생성 시에도 동일한 모양을 유지한다."""
    h = (x * 374761393 + y * 668265263 + seed * 2246822519) & 0xFFFFFFFF
    h = (h ^ (h >> 13)) * 1274126177 & 0xFFFFFFFF
    return ((h >> 16) % 1000) / 1000.0 * amount


def build_frame(bands, seed, speckle=None):
    """bands: [(outer_radius, color), ...] 안쪽부터 바깥쪽 순."""
    grid = [[None] * SIZE for _ in range(SIZE)]
    for y in range(SIZE):
        for x in range(SIZE):
            dist = math.hypot(x - CENTER, y - CENTER)
            dist -= jitter(x, y, seed, 1.6)
            for outer, color in bands:
                if dist <= outer:
                    grid[y][x] = color
                    break
    if speckle:
        radius, color, count = speckle
        for i in range(count):
            angle = i * (2.0 * math.pi / count) + jitter(i, seed, 7, 1.0)
            r = radius + jitter(i, seed, 11, 2.0) - 1.0
            px = int(CENTER + math.cos(angle) * r)
            py = int(CENTER + math.sin(angle) * r)
            if 0 <= px < SIZE and 0 <= py < SIZE:
                grid[py][px] = color
    return grid


FRAMES = [
    build_frame([(2.2, WHITE), (3.6, YELLOW)], seed=1),
    build_frame([(3.0, WHITE), (5.4, YELLOW), (7.0, ORANGE)], seed=2),
    build_frame([(2.4, YELLOW), (5.8, ORANGE), (8.6, RED)], seed=3,
                speckle=(9.5, ORANGE, 10)),
    build_frame([(3.2, None), (6.4, ORANGE), (8.2, DARK_RED), (9.6, SMOKE)], seed=4,
                speckle=(10.5, DARK_RED, 12)),
    build_frame([(5.0, None), (7.6, SMOKE), (8.4, None), (10.2, SMOKE)], seed=5,
                speckle=(9.0, SMOKE, 14)),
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


out_dir = sys.argv[1]
os.makedirs(out_dir, exist_ok=True)
for i, frame in enumerate(FRAMES):
    write_png(os.path.join(out_dir, f'explosion_burst_{i}.png'), frame, SIZE, SIZE)

k, gap = 8, 4
pw = (SIZE * k + gap) * len(FRAMES) - gap
preview = [[None] * pw for _ in range(SIZE * k)]
for i, frame in enumerate(FRAMES):
    x0 = i * (SIZE * k + gap)
    for y in range(SIZE * k):
        for x in range(SIZE * k):
            preview[y][x0 + x] = frame[y // k][x // k]
write_png(os.path.join(out_dir, 'preview_explosion.png'), preview, pw, SIZE * k)
print('done')
