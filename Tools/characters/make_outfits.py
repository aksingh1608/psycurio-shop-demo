"""Generate recoloured outfit textures for the waiting queue customers.

Reads the character atlas Assets/Characters/Ch02_1001_Diffuse.png (Mixamo) and writes
Assets/ExposureLab/Art/Characters/customer_outfit_<n>.png at 1024x1024. Only the clothing is changed:
the sweater, the denim shorts and the shoes are found by atlas region plus colour, and get a
new hue, saturation and brightness. Skin, face, eyes and the sweater print stay as they are.
Run from the repository root:  python3 Tools/characters/make_outfits.py   (needs Pillow, numpy)
"""
import colorsys
import os

import numpy as np
from PIL import Image

SRC = os.path.join("Assets", "Characters", "Ch02_1001_Diffuse.png")
OUT = os.path.join("Assets", "ExposureLab", "Art", "Characters")
SIZE = 1024

# (hue 0..1 or None to keep, saturation factor, value factor) for sweater, shorts, shoes
OUTFITS = [
    {"sweater": (0.60, 0.75, 0.72), "shorts": (0.11, 0.35, 1.25), "shoes": (None, 0.0, 1.05)},
    {"sweater": (0.37, 0.65, 0.62), "shorts": (None, 0.15, 0.55), "shoes": (0.0, 0.85, 0.75)},
    {"sweater": (0.97, 0.80, 0.62), "shorts": (None, 1.0, 1.0), "shoes": (0.58, 0.7, 0.55)},
]


def hsv(arr):
    rgb = arr.astype(np.float32) / 255.0
    mx, mn = rgb.max(axis=2), rgb.min(axis=2)
    v = mx
    s = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    d = np.maximum(mx - mn, 1e-6)
    h = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) / 6.0
    return h, s, v


def to_rgb(h, s, v):
    i = np.floor(h * 6).astype(int) % 6
    f = h * 6 - np.floor(h * 6)
    p, q, t = v * (1 - s), v * (1 - f * s), v * (1 - (1 - f) * s)
    choices = [(v, t, p), (q, v, p), (p, v, t), (p, q, v), (t, p, v), (v, p, q)]
    out = np.zeros(h.shape + (3,), np.float32)
    for k, (a, b, c) in enumerate(choices):
        m = i == k
        out[m] = np.stack([a[m], b[m], c[m]], axis=1)
    return (np.clip(out, 0, 1) * 255).astype(np.uint8)


def masks(h, s, v):
    ys, xs = np.mgrid[0:SIZE, 0:SIZE] / SIZE  # y from the top of the image
    sweater = (ys > 0.62) & (xs < 0.88) & (h > 0.04) & (h < 0.12) & (s > 0.35)
    shorts = (ys > 0.40) & (ys < 0.72) & (xs < 0.72) & (h > 0.50) & (h < 0.70) & (s > 0.12)
    shoes = (ys > 0.46) & (ys < 0.74) & (xs > 0.64) & (h > 0.09) & (h < 0.18) & (s > 0.45)
    return {"sweater": sweater, "shorts": shorts, "shoes": shoes}


def main():
    os.makedirs(OUT, exist_ok=True)
    base = np.array(Image.open(SRC).convert("RGB").resize((SIZE, SIZE), Image.LANCZOS))
    h, s, v = hsv(base)
    regions = masks(h, s, v)
    for n, outfit in enumerate(OUTFITS, start=1):
        nh, ns, nv = h.copy(), s.copy(), v.copy()
        for part, (hue, sf, vf) in outfit.items():
            m = regions[part]
            if hue is not None:
                nh[m] = hue
            ns[m] = np.clip(s[m] * sf, 0, 1)
            nv[m] = np.clip(v[m] * vf, 0, 1)
        img = base.copy()
        changed = np.zeros((SIZE, SIZE), bool)
        for m in regions.values():
            changed |= m
        img[changed] = to_rgb(nh, ns, nv)[changed]
        Image.fromarray(img).save(os.path.join(OUT, f"customer_outfit_{n}.png"), optimize=True)
    print("Outfits written to", OUT)


if __name__ == "__main__":
    main()
