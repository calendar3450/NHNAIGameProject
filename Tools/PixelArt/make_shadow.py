# -*- coding: utf-8 -*-
"""Generate a soft semi-transparent shadow blob (16x6) for characters."""
import zlib, struct, os, sys

W, H = 16, 6
CX, CY = (W - 1) / 2, (H - 1) / 2
COLOR = (26, 28, 44)

# 타원 두 겹: 안쪽 진하게, 가장자리 옅게
INNER_A, OUTER_A = 120, 60


def alpha_at(x, y):
    dx = (x - CX) / (W / 2)
    dy = (y - CY) / (H / 2)
    r = dx * dx + dy * dy
    if r <= 0.45:
        return INNER_A
    if r <= 1.0:
        return OUTER_A
    return 0


def write_png(path, w, h):
    raw = b''
    for y in range(h):
        raw += b'\x00'
        for x in range(w):
            raw += bytes(COLOR) + bytes([alpha_at(x, y)])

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
write_png(os.path.join(out_dir, 'shadow_blob.png'), W, H)
print('done')
