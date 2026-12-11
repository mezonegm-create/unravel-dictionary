#!/usr/bin/env python3
"""Draws the original Unravel application icon (no third-party artwork).

Design: a glossy blue rounded tile (the classic electronic-dictionary frame colour), an open
white book, and a golden thread that unwinds from the book into a "U" — the word unravelled.
Small sizes (16-32 px) use a simplified drawing so the icon stays readable on the taskbar.

  python make_icon.py <output-dir>
Writes unravel-1024.png, unravel-256.png, unravel-64.png and unravel.ico (16-256 px).
"""
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFilter, ImageFont

S = 1024


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(len(a)))


def vertical_gradient(size, top, bottom):
    w, h = size
    g = Image.new("RGBA", size)
    d = ImageDraw.Draw(g)
    for y in range(h):
        d.line([(0, y), (w, y)], fill=lerp(top, bottom, y / max(1, h - 1)))
    return g


def rounded_mask(size, radius, inset=0):
    m = Image.new("L", size, 0)
    ImageDraw.Draw(m).rounded_rectangle([inset, inset, size[0] - 1 - inset, size[1] - 1 - inset], radius=radius, fill=255)
    return m


def tile(size=S, simple=False):
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    r = int(size * 0.22)
    # outer dark rim
    rim = vertical_gradient((size, size), (52, 110, 190, 255), (20, 60, 135, 255))
    img.paste(rim, (0, 0), rounded_mask((size, size), r))
    # inner glossy body
    inset = max(1, int(size * 0.035))
    body = vertical_gradient((size, size), (120, 180, 240, 255), (38, 104, 196, 255))
    img.paste(body, (0, 0), rounded_mask((size, size), r - inset, inset))
    if not simple:
        # top highlight (glass reflection)
        hl = Image.new("RGBA", (size, size), (0, 0, 0, 0))
        hd = ImageDraw.Draw(hl)
        hd.rounded_rectangle([inset * 2, inset * 2, size - inset * 2, int(size * 0.48)], radius=r - inset * 2, fill=(255, 255, 255, 70))
        hl = hl.filter(ImageFilter.GaussianBlur(size * 0.01))
        img.alpha_composite(hl)
    return img


def draw_book(d, size, simple):
    cx = size / 2
    top = size * (0.50 if not simple else 0.47)
    bottom = size * 0.80
    half = size * 0.34
    lw = max(1, int(size * (0.018 if not simple else 0.05)))
    page = (255, 255, 255, 255)
    shade = (214, 230, 250, 255)
    # left and right pages (slightly curved tops)
    for sign in (-1, 1):
        pts = []
        steps = 24
        for i in range(steps + 1):
            t = i / steps
            x = cx + sign * half * t
            y = top + math.sin(t * math.pi) * -size * 0.035 + t * size * 0.02
            pts.append((x, y))
        pts += [(cx + sign * half, bottom - size * 0.02), (cx, bottom)]
        d.polygon(pts, fill=page if sign < 0 else shade, outline=(25, 70, 140, 255), width=lw)
    d.line([(cx, top + size * 0.01), (cx, bottom)], fill=(25, 70, 140, 255), width=lw)
    if not simple:
        for k in range(3):
            y0 = top + size * (0.07 + k * 0.055)
            for sign in (-1, 1):
                d.line([(cx + sign * size * 0.05, y0), (cx + sign * size * 0.27, y0 + size * 0.015)],
                       fill=(120, 160, 215, 255), width=max(1, int(size * 0.012)))


def draw_thread(d, size, simple):
    gold = (255, 205, 40, 255)
    dark = (190, 130, 0, 255)
    w = int(size * (0.075 if not simple else 0.13))
    # "U" shape made of a thread, rising out of the book's spine
    cx = size / 2
    left, right = cx - size * 0.20, cx + size * 0.20
    top = size * 0.14
    base = size * 0.47
    pts = [(left, top)]
    steps = 40
    for i in range(steps + 1):
        a = math.pi * i / steps
        pts.append((cx - math.cos(a) * size * 0.20, base - size * 0.02 + math.sin(a) * size * 0.0 - (0 if i else 0)))
    # build the U: down left side, around the bottom arc, up the right side
    path = []
    for i in range(12):
        path.append((left, top + (base - top - size * 0.12) * i / 11))
    for i in range(steps + 1):
        a = math.pi * i / steps
        path.append((cx - math.cos(a) * size * 0.20, base - size * 0.12 + math.sin(a) * size * 0.14))
    for i in range(12):
        path.append((right, base - size * 0.12 - (base - top - size * 0.12) * i / 11))
    d.line(path, fill=dark, width=w + max(2, int(size * 0.02)), joint="curve")
    d.line(path, fill=gold, width=w, joint="curve")
    if not simple:
        # loose end of the thread curling away to the right
        tail = []
        for i in range(30):
            t = i / 29
            tail.append((right + size * 0.13 * t, top - size * 0.03 * math.sin(t * math.pi * 1.5)))
        d.line(tail, fill=dark, width=int(w * 0.6) + 4, joint="curve")
        d.line(tail, fill=gold, width=int(w * 0.6), joint="curve")
        r = w * 0.55
        for (x, y) in ((left, top), (right + size * 0.13, tail[-1][1])):
            d.ellipse([x - r, y - r, x + r, y + r], fill=gold, outline=dark, width=3)


def render(size, simple=False):
    big = max(size, 256) * 4 if simple else S
    img = tile(big, simple)
    d = ImageDraw.Draw(img)
    draw_book(d, big, simple)
    draw_thread(d, big, simple)
    return img.resize((size, size), Image.LANCZOS)


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    os.makedirs(out, exist_ok=True)
    full = render(1024)
    full.save(os.path.join(out, "unravel-1024.png"))
    full.resize((256, 256), Image.LANCZOS).save(os.path.join(out, "unravel-256.png"))
    render(64).save(os.path.join(out, "unravel-64.png"))
    sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]
    frames = [render(s, simple=s <= 32) for s in sizes]
    frames[-1].save(os.path.join(out, "unravel.ico"), format="ICO", sizes=[(s, s) for s in sizes],
                    append_images=frames[:-1])
    # small preview sheet for visual checking
    sheet = Image.new("RGBA", (sum(sizes) + 12 * len(sizes), 270), (240, 240, 240, 255))
    x = 6
    for s, f in zip(sizes, frames):
        sheet.alpha_composite(f, (x, 260 - s))
        x += s + 12
    sheet.save(os.path.join(out, "icon-sizes-preview.png"))


if __name__ == "__main__":
    main()
