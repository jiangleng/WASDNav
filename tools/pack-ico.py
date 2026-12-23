#!/usr/bin/env python3
"""Pack GDI+ rendered raw BGRA frames (.raw from tools/make-icon.ps1) into a
multi-resolution Windows .ico file.

Sizes <= 48 are stored as classic 32bpp DIB entries (bitmap + AND mask) for
maximum compatibility; larger sizes are stored as PNG-compressed entries.
"""
import struct
import sys
import zlib
from pathlib import Path


def png_from_bgra(raw: bytes, w: int, h: int) -> bytes:
    rows = bytearray()
    stride = w * 4
    for y in range(h):
        row = raw[y * stride:(y + 1) * stride]
        rgba = bytearray(stride)
        rgba[0::4] = row[2::4]  # R
        rgba[1::4] = row[1::4]  # G
        rgba[2::4] = row[0::4]  # B
        rgba[3::4] = row[3::4]  # A
        rows.append(0)  # filter: None
        rows += rgba

    def chunk(tag: bytes, data: bytes) -> bytes:
        return struct.pack('>I', len(data)) + tag + data + struct.pack('>I', zlib.crc32(tag + data) & 0xFFFFFFFF)

    ihdr = struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0)
    idat = zlib.compress(bytes(rows), 9)
    return b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', ihdr) + chunk(b'IDAT', idat) + chunk(b'IEND', b'')


def dib_from_bgra(raw: bytes, size: int) -> bytes:
    # BITMAPINFOHEADER: bottom-up, height doubled for XOR+AND mask
    header = struct.pack('<IiiHHIIiiII', 40, size, size * 2, 1, 32, 0, size * size * 4, 0, 0, 0, 0)
    xor = bytearray()
    stride = size * 4
    for y in range(size - 1, -1, -1):
        xor += raw[y * stride:(y + 1) * stride]

    # AND mask: 1bpp, rows padded to 4 bytes; bit set where alpha == 0
    mask_row = ((size + 31) // 32) * 4
    mask = bytearray(mask_row * size)
    for y in range(size):
        sy = size - 1 - y
        for x in range(size):
            if raw[(sy * size + x) * 4 + 3] == 0:
                mask[y * mask_row + (x // 8)] |= 0x80 >> (x % 8)
    return header + bytes(xor) + bytes(mask)


def build_ico(build_dir: Path, out_path: Path, sizes):
    images = []
    for s in sizes:
        raw = (build_dir / f'icon_{s}.raw').read_bytes()
        if len(raw) != s * s * 4:
            raise SystemExit(f'bad raw size for {s}: {len(raw)}')
        data = dib_from_bgra(raw, s) if s <= 48 else png_from_bgra(raw, s, s)
        images.append((s, data))

    count = len(images)
    header = struct.pack('<HHH', 0, 1, count)
    offset = 6 + 16 * count
    entries = b''
    blobs = b''
    for s, data in images:
        w = 0 if s >= 256 else s
        entries += struct.pack('<BBBBHHII', w, w, 0, 0, 1, 32, len(data), offset)
        blobs += data
        offset += len(data)
    out_path.write_bytes(header + entries + blobs)
    print(f'{out_path}: {out_path.stat().st_size} bytes, sizes {[s for s, _ in images]}')


if __name__ == '__main__':
    build_dir = Path(sys.argv[1]) if len(sys.argv) > 1 else Path('.icon-build')
    out = Path(sys.argv[2]) if len(sys.argv) > 2 else Path('WASDNav/Assets/WASDNav.ico')
    out.parent.mkdir(parents=True, exist_ok=True)
    build_ico(build_dir, out, [16, 20, 24, 32, 40, 48, 64, 128, 256])
