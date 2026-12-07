#!/usr/bin/env python3
"""Generate Assets/AppIcon.ico (rounded gradient tile with a white V) using only the stdlib.

Run from the repository root:  python3 scripts/make-icon.py
"""
from __future__ import annotations

import math
import os
import struct
import zlib

SIZES = [16, 24, 32, 48, 64, 128, 256]
OUT = os.path.join(os.path.dirname(__file__), "..", "src", "NvVibranceGamma.App", "Assets", "AppIcon.ico")


def lerp(a: float, b: float, t: float) -> float:
    return a + (b - a) * t


def mix(c1, c2, t):
    return tuple(int(round(lerp(a, b, t))) for a, b in zip(c1, c2))


def gradient(t: float):
    # cyan -> indigo -> violet
    if t < 0.5:
        return mix((34, 211, 238), (99, 102, 241), t / 0.5)
    return mix((99, 102, 241), (168, 85, 247), (t - 0.5) / 0.5)


def rounded_rect_sdf(x: float, y: float, cx: float, cy: float, half: float, radius: float) -> float:
    dx = abs(x - cx) - (half - radius)
    dy = abs(y - cy) - (half - radius)
    ax, ay = max(dx, 0.0), max(dy, 0.0)
    return math.hypot(ax, ay) + min(max(dx, dy), 0.0) - radius


def segment_distance(px: float, py: float, ax: float, ay: float, bx: float, by: float) -> float:
    vx, vy = bx - ax, by - ay
    wx, wy = px - ax, py - ay
    length_sq = vx * vx + vy * vy
    t = 0.0 if length_sq == 0 else max(0.0, min(1.0, (wx * vx + wy * vy) / length_sq))
    return math.hypot(px - (ax + t * vx), py - (ay + t * vy))


def sample(u: float, v: float):
    """Return (r, g, b, coverage) for a point in the unit square."""
    margin = 0.045
    half = 0.5 - margin
    radius = 0.235

    if rounded_rect_sdf(u, v, 0.5, 0.5, half, radius) > 0.0:
        return (0, 0, 0, 0.0)

    t = max(0.0, min(1.0, (u * 0.5 + (1.0 - v) * 0.5)))
    r, g, b = gradient(t)

    # Soft vertical shading for depth.
    shade = 0.88 + 0.12 * (1.0 - v)
    r, g, b = (min(255, int(r * shade)), min(255, int(g * shade)), min(255, int(b * shade)))

    # White chevron "V": two round-capped strokes.
    stroke = 0.085
    d1 = segment_distance(u, v, 0.30, 0.28, 0.50, 0.72)
    d2 = segment_distance(u, v, 0.50, 0.72, 0.70, 0.28)
    d = min(d1, d2)

    if d < stroke:
        alpha = 1.0
        edge = min(1.0, (stroke - d) / 0.012) if stroke - d < 0.012 else 1.0
        white = mix((r, g, b), (255, 255, 255), edge)
        r, g, b = white
        return (r, g, b, alpha)
    if d < stroke + 0.012:
        edge = (stroke + 0.012 - d) / 0.012
        white = mix((r, g, b), (255, 255, 255), edge)
        return (white[0], white[1], white[2], 1.0)

    return (r, g, b, 1.0)


def render(size: int):
    ss = 4 if size <= 64 else 3
    rows = []
    for y in range(size):
        row = []
        for x in range(size):
            r = g = b = 0
            a = 0.0
            for sy in range(ss):
                for sx in range(ss):
                    u = (x + (sx + 0.5) / ss) / size
                    v = (y + (sy + 0.5) / ss) / size
                    cr, cg, cb, cov = sample(u, v)
                    r += cr * cov
                    g += cg * cov
                    b += cb * cov
                    a += cov
            total = ss * ss
            if a <= 0:
                row.append((0, 0, 0, 0))
            else:
                # Convert premultiplied accumulation back to straight alpha.
                row.append((int(r / a), int(g / a), int(b / a), int(a / total * 255 + 0.5)))
        rows.append(row)
    return rows


def bgra_bytes(rows):
    # DIB rows are bottom-up.
    out = bytearray()
    for row in reversed(rows):
        for r, g, b, a in row:
            out += bytes((b, g, r, a))
    return bytes(out)


def and_mask_bytes(size: int):
    stride = ((size + 31) // 32) * 4
    return bytes(stride * size)


def dib_image(size: int, rows):
    header = struct.pack(
        "<IiiHHIIiiII",
        40, size, size * 2, 1, 32, 0, len(bgra_bytes(rows)), 0, 0, 0, 0
    )
    return header + bgra_bytes(rows) + and_mask_bytes(size)


def png_image(size: int, rows):
    raw = bytearray()
    for row in rows:
        raw.append(0)
        for r, g, b, a in row:
            raw += bytes((r, g, b, a))

    def chunk(tag: bytes, data: bytes):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    ihdr = struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b"")


def main():
    images = []
    for size in SIZES:
        rows = render(size)
        data = png_image(size, rows) if size >= 128 else dib_image(size, rows)
        images.append((size, data))

    header = struct.pack("<HHH", 0, 1, len(images))
    entries = bytearray()
    offset = len(header) + 16 * len(images)
    blobs = bytearray()
    for size, data in images:
        width = 0 if size >= 256 else size
        entries += struct.pack("<BBBBHHII", width, width, 0, 0, 1, 32, len(data), offset)
        blobs += data
        offset += len(data)

    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "wb") as handle:
        handle.write(header + entries + blobs)
    print(f"Wrote {os.path.abspath(OUT)} ({os.path.getsize(OUT)} bytes, sizes {SIZES})")


if __name__ == "__main__":
    main()
