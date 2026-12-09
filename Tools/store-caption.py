#!/usr/bin/env python3
"""Store screenshot captions: puts a headline band over a raw render from Tools/store-shot.cs.

    python3 Tools/store-caption.py in.png out.png "Run your own Wild West railroad" [--top]

The band uses the game's own font (Barlow Condensed Bold, Assets/Resources/Fonts) in warm parchment on a
dark-to-clear gradient, so the scene still reads underneath. The output keeps the input's exact size, so App
Store (2868x1320, 2752x2064) and Google Play sizes go straight up. Captions are indexed by Apple since 2025:
keep each one short, concrete and in the words players search with (see store/january-update.md).
"""
import argparse
import os
import sys

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONT = os.path.join(ROOT, "Assets", "Resources", "Fonts", "BarlowCondensed-Bold.ttf")
INK = (246, 232, 200)      # parchment
SHADE = (24, 14, 6)        # dark walnut


def caption(src, dst, text, top=False):
    img = Image.open(src).convert("RGB")
    w, h = img.size
    band = int(h * 0.22)
    grad = Image.new("L", (1, band))
    for y in range(band):
        t = y / max(1, band - 1)
        grad.putpixel((0, y), int(215 * (1 - t) ** 1.6) if top else int(215 * t ** 1.6))
    grad = grad.resize((w, band))
    shade = Image.new("RGB", (w, band), SHADE)
    y0 = 0 if top else h - band
    img.paste(shade, (0, y0), grad)

    size = int(h * 0.085)
    font = ImageFont.truetype(FONT, size)
    draw = ImageDraw.Draw(img)
    while draw.textlength(text, font=font) > w * 0.86 and size > 20:
        size -= 2
        font = ImageFont.truetype(FONT, size)
    tw = draw.textlength(text, font=font)
    ty = int(band * 0.22) if top else h - int(band * 0.22) - size
    draw.text(((w - tw) / 2 + size * 0.04, ty + size * 0.05), text, font=font, fill=SHADE)
    draw.text(((w - tw) / 2, ty), text, font=font, fill=INK)
    img.save(dst)
    return img.size


if __name__ == "__main__":
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("src")
    ap.add_argument("dst")
    ap.add_argument("text")
    ap.add_argument("--top", action="store_true", help="band at the top instead of the bottom")
    a = ap.parse_args()
    if not os.path.exists(FONT):
        sys.exit("font missing: " + FONT)
    print("%dx%d" % caption(a.src, a.dst, a.text, a.top))
