"""Generates Vision's built-in procedural backgrounds (1280x720 PNG). Run: python3 make_backgrounds.py <out_dir>"""
import sys
import numpy as np
from PIL import Image, ImageFilter, ImageDraw

W, H = 1280, 720
rng = np.random.default_rng(7)
out = sys.argv[1] if len(sys.argv) > 1 else "."


def save(arr, name):
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8)).save(f"{out}/{name}.png", optimize=True)


yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)

# Studio: soft spotlight on a deep violet wall, matching the app's accent colour.
d = np.sqrt(((xx - W * 0.5) / W) ** 2 + ((yy - H * 0.38) / H) ** 2)
glow = np.exp(-(d ** 2) / 0.09)[..., None]
studio = np.array([18, 14, 34]) + glow * np.array([70, 48, 150])
studio += rng.normal(0, 1.6, studio.shape)  # grain hides banding
save(studio, "Studio")

# Sunset bokeh: warm vertical gradient with out-of-focus light discs.
t = (yy / H)[..., None]
sunset = (1 - t) * np.array([255, 150, 90]) + t * np.array([90, 40, 110])
img = Image.fromarray(np.clip(sunset, 0, 255).astype(np.uint8))
layer = Image.new("RGB", (W, H), (0, 0, 0))
draw = ImageDraw.Draw(layer)
for _ in range(60):
    x, y, r = rng.uniform(0, W), rng.uniform(0, H * 0.8), rng.uniform(14, 60)
    c = tuple(int(v) for v in rng.uniform([180, 110, 60], [255, 220, 160]))
    draw.ellipse([x - r, y - r, x + r, y + r], fill=c)
layer = layer.filter(ImageFilter.GaussianBlur(9))
blended = np.asarray(img, np.float32) + np.asarray(layer, np.float32) * 0.45
save(blended, "Sunset")

# Night city: dark blue gradient with blurred window lights.
t = (yy / H)[..., None]
night = (1 - t) * np.array([12, 18, 40]) + t * np.array([30, 24, 60])
layer = Image.new("RGB", (W, H), (0, 0, 0))
draw = ImageDraw.Draw(layer)
x = 0
while x < W:
    bw, bh = rng.integers(60, 150), rng.integers(200, 560)
    draw.rectangle([x, H - bh, x + bw, H], fill=(14, 16, 28))
    for wy in range(H - bh + 14, H, 22):
        for wx in range(int(x) + 10, int(x + bw) - 10, 18):
            if rng.random() < 0.35:
                c = tuple(int(v) for v in rng.uniform([200, 160, 80], [255, 230, 170]))
                draw.rectangle([wx, wy, wx + 8, wy + 10], fill=c)
    x += bw + rng.integers(4, 20)
layer = layer.filter(ImageFilter.GaussianBlur(6))
city = np.maximum(night, np.asarray(layer, np.float32))
save(city, "Night City")
