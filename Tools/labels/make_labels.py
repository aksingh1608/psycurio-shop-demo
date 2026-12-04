"""Generate the fictional product label textures in Assets/Art/Labels/.

All brands here are invented for the demo (Bergquell, Zitronella, Hafergold).
Run from the repository root:  python3 Tools/labels/make_labels.py
Needs Pillow and a Noto Sans or DejaVu Sans font (default on most Linux systems).

Layouts:
  water_*.png  1024x384  wrap-around band for the bottle; the design repeats twice,
                         centred at u = 0.5 (the side facing the shopper) and u = 0
  can_*.png    1024x512  wrap-around label for the can, repeated the same way
  box_*.png     512x768  cereal box front; the outer 4 % is a solid border that the
                         box mesh samples for its sides
"""
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFont

OUT = os.path.join("Assets", "Art", "Labels")
FONT_DIRS = ["/usr/share/fonts/truetype/noto", "/usr/share/fonts/truetype/dejavu"]


def font(weight, size):
    names = {"black": ["NotoSans-Black.ttf", "DejaVuSans-Bold.ttf"],
             "bold": ["NotoSans-Bold.ttf", "DejaVuSans-Bold.ttf"],
             "regular": ["NotoSans-Regular.ttf", "DejaVuSans.ttf"]}[weight]
    for d in FONT_DIRS:
        for n in names:
            p = os.path.join(d, n)
            if os.path.exists(p):
                return ImageFont.truetype(p, size)
    sys.exit("No Noto Sans or DejaVu Sans font found")


def centred(draw, cx, y, text, f, fill):
    w = draw.textlength(text, font=f)
    draw.text((cx - w / 2, y), text, font=f, fill=fill)


def wrap_twice(half):
    w, h = half.size
    im = Image.new("RGB", (w * 2, h))
    for x in (-w // 2, w // 2, 3 * w // 2):  # copies centred at u = 0.5 (front) and u = 0 (back)
        im.paste(half, (x, 0))
    return im


def water(name, base, accent, kind):
    w, h = 512, 384
    im = Image.new("RGB", (w, h), base)
    d = ImageDraw.Draw(im)
    # Mountain silhouette behind the brand
    pts = [(0, h)]
    for x in range(0, w + 1, 32):
        pts.append((x, h * 0.66 - 44 * abs(math.sin(x / 61.0)) - 24 * abs(math.sin(x / 29.0))))
    pts.append((w, h))
    d.polygon(pts, fill=accent)
    d.rectangle([0, 0, w, 16], fill=accent)
    d.rectangle([0, h - 16, w, h], fill=accent)
    centred(d, w / 2, 80, "Bergquell", font("black", 62), (255, 255, 255))
    centred(d, w / 2, 200, "Mineralwasser", font("bold", 38), (255, 255, 255))
    centred(d, w / 2, 262, f"{kind} · 1,0 l", font("bold", 36), (235, 240, 245))
    wrap_twice(im).save(os.path.join(OUT, name), optimize=True)


def can(name, base, accent, flavour):
    w, h = 512, 512
    im = Image.new("RGB", (w, h), base)
    d = ImageDraw.Draw(im)
    # Fruit slices
    for cx, cy, r in [(110, 420, 55), (430, 95, 45), (60, 90, 35), (440, 430, 50)]:
        d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=accent)
        d.ellipse([cx - r * 0.8, cy - r * 0.8, cx + r * 0.8, cy + r * 0.8], fill=base)
        for k in range(6):
            a = k * math.pi / 3
            d.line([cx, cy, cx + r * 0.8 * math.cos(a), cy + r * 0.8 * math.sin(a)], fill=accent, width=5)
    d.rectangle([0, 0, w, 22], fill=(30, 110, 50))
    d.rectangle([0, h - 22, w, h], fill=(30, 110, 50))
    centred(d, w / 2, 180, "Zitronella", font("black", 56), (25, 95, 45))
    centred(d, w / 2, 280, flavour, font("bold", 52), (25, 95, 45))
    centred(d, w / 2, 350, "0,33 l", font("bold", 32), (25, 95, 45))
    wrap_twice(im).save(os.path.join(OUT, name), optimize=True)


def box(name, base, band, variety):
    w, h = 512, 768
    im = Image.new("RGB", (w, h), base)
    d = ImageDraw.Draw(im)
    m = int(w * 0.04)
    d.rectangle([m, m, w - m, h - m], fill=(250, 244, 226))
    d.rectangle([m, m, w - m, 230], fill=band)
    centred(d, w / 2, 70, "Hafergold", font("black", 74), (255, 236, 160))
    centred(d, w / 2, 165, variety, font("bold", 40), (255, 255, 255))
    # Bowl with oats
    cx, cy = w / 2, 470
    d.ellipse([cx - 150, cy - 60, cx + 150, cy + 30], fill=(230, 190, 110))
    for k in range(40):
        ox = (k * 37) % 260 - 130
        oy = (k * 23) % 50 - 45
        d.ellipse([cx + ox - 12, cy + oy - 7, cx + ox + 12, cy + oy + 7], fill=(205, 160, 85))
    d.chord([cx - 170, cy - 120, cx + 170, cy + 140], 0, 180, fill=band)
    centred(d, w / 2, 640, "Vollkorn · 500 g", font("bold", 34), band)
    im.save(os.path.join(OUT, name), optimize=True)


def main():
    os.makedirs(OUT, exist_ok=True)
    water("water_still.png", (40, 110, 190), (20, 70, 140), "still")
    water("water_medium.png", (60, 150, 90), (30, 105, 60), "medium")
    water("water_classic.png", (195, 55, 50), (140, 30, 30), "classic")
    can("can_lemon.png", (250, 222, 60), (120, 180, 40), "Limonade")
    can("can_orange.png", (250, 160, 40), (230, 100, 20), "Orange")
    can("can_grapefruit.png", (245, 140, 150), (210, 80, 90), "Grapefruit")
    box("box_oats.png", (190, 120, 30), (180, 105, 20), "Haferflocken")
    box("box_muesli.png", (150, 40, 40), (160, 45, 40), "Früchte-Müsli")
    box("box_choco.png", (90, 55, 30), (95, 60, 35), "Schoko-Hafer")
    print("Labels written to", OUT)


if __name__ == "__main__":
    main()
