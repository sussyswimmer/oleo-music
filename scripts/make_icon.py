#!/usr/bin/env python3
"""Draws Cadence's app icon and writes every macOS size into the asset catalog,
plus the Windows version's .ico.

Requires Pillow (pip install pillow). Run from anywhere:
    python3 scripts/make_icon.py
"""
import io
import struct
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
ICONSET = ROOT / "Cadence/Assets.xcassets/AppIcon.appiconset"
WINDOWS_ICON = ROOT / "windows/Cadence/Assets/Cadence.ico"
WINDOWS_SIZES = [16, 20, 24, 32, 40, 48, 64, 256]

# Drawn at 4x and scaled down, so edges stay smooth.
SCALE = 4
CANVAS = 1024 * SCALE
# Apple's macOS icon grid: an 824 pt body centered on a 1024 pt canvas.
BODY = 824 * SCALE
INSET = (CANVAS - BODY) // 2
RADIUS = 185 * SCALE

TOP_LEFT = (0x2B, 0x1B, 0x6B)
BOTTOM_RIGHT = (0xFF, 0x5C, 0x8A)


def gradient(size):
    """A diagonal gradient from TOP_LEFT to BOTTOM_RIGHT."""
    small = Image.new("RGB", (64, 64))
    for y in range(64):
        for x in range(64):
            t = (x + y) / 126
            small.putpixel((x, y), tuple(round(a + (b - a) * t) for a, b in zip(TOP_LEFT, BOTTOM_RIGHT)))
    return small.resize((size, size), Image.Resampling.BICUBIC)


def draw_icon():
    icon = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    body_box = (INSET, INSET, INSET + BODY, INSET + BODY)

    # Soft shadow under the body, inside the canvas margin.
    shadow = Image.new("L", (CANVAS, CANVAS), 0)
    ImageDraw.Draw(shadow).rounded_rectangle(
        (body_box[0], body_box[1] + 12 * SCALE, body_box[2], body_box[3] + 12 * SCALE), RADIUS, fill=90
    )
    shadow = shadow.filter(ImageFilter.GaussianBlur(18 * SCALE))
    icon.paste((0, 0, 0, 255), (0, 0), shadow)

    body_mask = Image.new("L", (CANVAS, CANVAS), 0)
    ImageDraw.Draw(body_mask).rounded_rectangle(body_box, RADIUS, fill=255)
    body = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    body.paste(gradient(BODY), (INSET, INSET))

    draw = ImageDraw.Draw(body)
    unit = BODY / 824

    # The notch, hanging from the top edge, with an album-art chip inside it.
    notch_w, notch_h = 360 * unit, 112 * unit
    notch_left = INSET + (BODY - notch_w) / 2
    draw.rounded_rectangle(
        (notch_left, INSET - 60 * unit, notch_left + notch_w, INSET + notch_h), 48 * unit, fill=(8, 8, 12, 255)
    )
    chip = 64 * unit
    chip_left = notch_left + 30 * unit
    chip_top = INSET + (notch_h - chip) / 2
    chip_fill = Image.new("RGBA", (round(chip), round(chip)))
    chip_draw = ImageDraw.Draw(chip_fill)
    for row in range(round(chip)):
        t = row / chip
        chip_draw.line([(0, row), (round(chip), row)], fill=(255, round(196 - 90 * t), round(64 + 40 * t), 255))
    chip_mask = Image.new("L", chip_fill.size, 0)
    ImageDraw.Draw(chip_mask).rounded_rectangle((0, 0, *chip_fill.size), 14 * unit, fill=255)
    body.paste(chip_fill, (round(chip_left), round(chip_top)), chip_mask)

    # Equalizer bars below the notch.
    heights = [180, 300, 230, 340, 200]
    bar_w, gap = 62 * unit, 34 * unit
    total = len(heights) * bar_w + (len(heights) - 1) * gap
    left = INSET + (BODY - total) / 2
    baseline = INSET + 640 * unit
    for i, h in enumerate(heights):
        x = left + i * (bar_w + gap)
        draw.rounded_rectangle((x, baseline - h * unit, x + bar_w, baseline), bar_w / 2, fill=(255, 255, 255, 240))

    icon.paste(body, (0, 0), body_mask)
    return icon.resize((1024, 1024), Image.Resampling.LANCZOS)


def write_ico(image, path, sizes):
    """Writes an .ico the classic way: uncompressed 32-bit bitmaps for the small sizes, which
    every part of Windows reads, and PNG only for 256 px, where Windows expects it."""
    frames = []
    for size in sizes:
        frame = image.resize((size, size), Image.Resampling.LANCZOS).convert("RGBA")
        if size >= 256:
            png = io.BytesIO()
            frame.save(png, format="PNG", optimize=True)
            frames.append((size, png.getvalue()))
            continue
        # BITMAPINFOHEADER with the height doubled for the AND mask, then BGRA rows bottom-up.
        header = struct.pack("<IiiHHIIiiII", 40, size, size * 2, 1, 32, 0, 0, 0, 0, 0, 0)
        pixels = bytearray()
        mask = bytearray()
        mask_row_bytes = ((size + 31) // 32) * 4
        for y in reversed(range(size)):
            row_mask = bytearray(mask_row_bytes)
            for x in range(size):
                r, g, b, a = frame.getpixel((x, y))
                pixels += bytes((b, g, r, a))
                if a == 0:
                    row_mask[x // 8] |= 0x80 >> (x % 8)
            mask += row_mask
        frames.append((size, header + bytes(pixels) + bytes(mask)))

    offset = 6 + 16 * len(frames)
    directory = struct.pack("<HHH", 0, 1, len(frames))
    for size, data in frames:
        dimension = 0 if size >= 256 else size
        directory += struct.pack("<BBBBHHII", dimension, dimension, 0, 0, 1, 32, len(data), offset)
        offset += len(data)
    path.write_bytes(directory + b"".join(data for _, data in frames))


def main():
    master = draw_icon()
    for points in (16, 32, 128, 256, 512):
        for scale in (1, 2):
            pixels = points * scale
            name = f"icon_{points}x{points}{'@2x' if scale == 2 else ''}.png"
            master.resize((pixels, pixels), Image.Resampling.LANCZOS).save(ICONSET / name, optimize=True)
            print("wrote", name)

    # Windows icons fill their square, so drop the macOS margin around the body.
    margin = (1024 - 824) // 2 - 8
    windows = master.crop((margin, margin, 1024 - margin, 1024 - margin)).resize((256, 256), Image.Resampling.LANCZOS)
    WINDOWS_ICON.parent.mkdir(parents=True, exist_ok=True)
    write_ico(windows, WINDOWS_ICON, WINDOWS_SIZES)
    print("wrote", WINDOWS_ICON.relative_to(ROOT))


if __name__ == "__main__":
    main()
