"""Recolour the CC0 Poly Haven apple (food_apple_01) into a fresh red apple.

The original albedo is orange with yellow streaks, which reads brown under the store lighting.
Reads Assets/Art/PolyHaven/food_apple_01/food_apple_01_diff_1k.jpg (keep a copy from Poly Haven
if it is no longer in the repository) and writes food_apple_01_red_diff_1k.jpg next to it.
Hues are pulled toward red while their spread is kept smaller, so the streaks stay visible as
slight variation in red; saturation goes up a little and the yellow streaks get a bit darker.
Only saturated skin pixels change, so the stem and the calyx keep their colour.
Run from the repository root:
  python3 Tools/products/make_red_apple.py [source.jpg]   (needs Pillow, numpy)
"""
import os
import sys

import numpy as np
from PIL import Image

FOLDER = os.path.join("Assets", "Art", "PolyHaven", "food_apple_01")
SRC = os.path.join(FOLDER, "food_apple_01_diff_1k.jpg")
OUT = os.path.join(FOLDER, "food_apple_01_red_diff_1k.jpg")

RED_HUE = 0.99          # target hue (0..1), a slightly cool red
HUE_SPREAD = 0.35       # remaining fraction of the original hue offsets
SATURATION = (1.08, 0.06)  # factor, offset
STREAK_DARKEN = 0.22    # value reduction for the most yellow pixels


def hsv(rgb):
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
    for k, (r, g, b) in enumerate(choices):
        m = i == k
        out[m] = np.stack([r[m], g[m], b[m]], axis=1)
    return out


def main():
    src = sys.argv[1] if len(sys.argv) > 1 else SRC
    rgb = np.asarray(Image.open(src).convert("RGB"), np.float32) / 255.0
    h, s, v = hsv(rgb)
    # Signed hue offset from red in -0.5..0.5; orange and yellow are positive.
    offset = (h + 0.5) % 1.0 - 0.5
    yellow = np.clip((offset - 0.04) / 0.08, 0, 1)
    h2 = (RED_HUE + offset * HUE_SPREAD) % 1.0
    s2 = np.clip(s * SATURATION[0] + SATURATION[1], 0, 1)
    v2 = v * (1 - STREAK_DARKEN * yellow)
    red = to_rgb(h2, s2, v2)
    # Only the saturated skin; the stem and the dull calyx keep their colour.
    skin = np.clip((s - 0.45) / 0.2, 0, 1) * np.clip((v - 0.12) / 0.1, 0, 1)
    out = rgb + (red - rgb) * skin[..., None]
    Image.fromarray(np.clip(out * 255 + 0.5, 0, 255).astype(np.uint8)).save(OUT, quality=92)
    print("wrote", OUT, "mean", (out.reshape(-1, 3)[v.reshape(-1) > 0.15].mean(0)).round(3))


if __name__ == "__main__":
    main()
