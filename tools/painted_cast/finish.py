"""Pack the original generated albedos. Bake fine relief in tangent space."""

from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
OUT = HERE.parents[1] / "Assets/Characters/PaintedCast/Surfaces"
SIZE = 1024
PI = np.pi
V, U = np.mgrid[0:SIZE, 0:SIZE].astype("f") / SIZE


def stock(name):
    """Use the neutral channel for tintable finish. Keep the source PNG untouched."""
    original = Image.open(HERE / "source" / (name + ".png")).convert("RGB")
    data = np.asarray(original.resize((SIZE, SIZE), Image.Resampling.LANCZOS), dtype="f")
    grain = data[:, :, 2] * 0.64 + data[:, :, 1] * 0.36
    # Match the back seam of turned surfaces and keep contrast through mipmapping.
    middle = grain[:, [0, -1]].mean(axis=1)
    for i in range(24):
        f = (1 - i / 24) ** 2
        for x in (i, -1 - i):
            grain[:, x] += (middle - grain[:, x]) * f
    grain = (grain - grain.mean()) / max(grain.std(), 1.0)
    return grain.clip(-3, 3)


def anchor():
    tile = Image.new("L", (SIZE, SIZE))
    draw = ImageDraw.Draw(tile)
    for r in range(3):
        for c in range(6):
            x, y = 93 + 167 * c + (r % 2) * 42, 190 + r * 320
            draw.ellipse((x - 11, y - 44, x + 11, y - 22), outline=255, width=6)
            draw.line((x, y - 22, x, y + 39), fill=255, width=7)
            draw.line((x - 21, y - 10, x + 21, y - 10), fill=255, width=6)
            draw.arc((x - 37, y - 24, x + 37, y + 42), 8, 172, fill=255, width=7)
            for s in (-1, 1):
                draw.polygon(
                    [(x + 42 * s, y + 1), (x + 40 * s, y + 25), (x + 23 * s, y + 16)], fill=255
                )
    return np.asarray(tile.filter(ImageFilter.GaussianBlur(1)), dtype="f") / 255.0


def bake():
    OUT.mkdir(exist_ok=True, parents=True)
    grain, paint = stock("Beech"), stock("Enamel")
    # In UV order from the lower left. Keep a safe margin around each swatch.
    colour = np.empty((SIZE * 2, SIZE * 2, 3), "f")
    height = np.empty_like(colour[:, :, 0])

    def lay(x, y, base, relief):
        area = np.s_[(1 - y) * SIZE : (2 - y) * SIZE, x * SIZE : (x + 1) * SIZE]
        colour[area] = base
        height[area] = relief

    lay(0, 0, (234 + grain * 11)[:, :, None], grain * 0.068)
    lay(1, 0, (239 + paint * 7)[:, :, None], paint * 0.045)
    badge = anchor()
    fabric = np.array([59, 102, 171]) + paint[:, :, None] * 5
    gold = np.array([254, 192, 69]) + grain[:, :, None] * 5
    lay(0, 1, fabric + (gold - fabric) * badge[:, :, None], paint * 0.04 + badge * 1.55)
    relief = paint * 0.045
    for i in range(4):
        band = np.floor(4 * (1 - V)).clip(0, 3) == i
        t = (1 - V) * 4 - i
        if i == 0:  # alternating zipper teeth
            z = np.cos(PI * 2 * (U * 18 + (t > 0.5) * 0.5))
            pattern = np.exp(-(((t - 0.5) / 0.32) ** 8)) * (z * 0.5 + 0.5) ** 0.7 * 1.8
        elif i == 1:  # fine ribs
            pattern = np.cos(U * PI * 96) * 0.55
        elif i == 2:  # plaited straw
            pattern = np.cos(PI * 16 * t + 0.82 * np.cos(PI * 80 * U)) * 0.72
        else:  # raised double thread and inlaid dash
            stripe = np.exp(-(((abs(t - 0.5) - 0.24) / 0.04) ** 2))
            pattern = stripe * 1.3 + 0.8 * np.exp(-(((t - 0.5) / 0.056) ** 2)) * (
                np.cos(U * PI * 56) > 0.1
            )
        relief[band] += pattern[band]
    lay(1, 1, (233 + paint * 6 + relief * 10)[:, :, None], relief)

    # Central difference derivative of the relief in texel units. PNG scanlines
    # run opposite to V. Both Blender and Unity sample positive green up.
    normal = np.empty_like(colour)
    for r in (0, SIZE):
        for c in (0, SIZE):
            a = np.s_[r : r + SIZE, c : c + SIZE]
            dy, dx = np.gradient(height[a])
            grad = np.stack([-dx, dy, np.ones_like(dx)], axis=2)
            normal[a] = (1 + grad / np.linalg.norm(grad, axis=2, keepdims=True)) * 127.5
    for name, array in [("Paint", colour), ("Relief", normal)]:
        Image.fromarray(array.round().clip(0, 255).astype("uint8")).save(OUT / (name + ".png"))


if __name__ == "__main__":
    bake()
