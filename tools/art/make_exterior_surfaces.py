"""Author the VIS-004 exterior textures. Run from any directory with Pillow and NumPy."""

from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parents[2]
TARGET = ROOT / "Assets/Texture"
FONT = ROOT / "Assets/Font/NotoSansJP-Regular.ttf"
RNG = np.random.default_rng(805)


def noise(h, w, cells_x, cells_y):
    """Periodic, smooth value noise including the border between consecutive tiles."""
    grid = RNG.uniform(-1, 1, (cells_y, cells_x))
    x = np.arange(w) * cells_x / w
    y = np.arange(h) * cells_y / h
    ix, iy = x.astype(int), y.astype(int)
    x, y = x - ix, y - iy
    sx, sy = x * x * (3 - 2 * x), (y * y * (3 - 2 * y))[:, None]
    low = grid[iy[:, None], ix] * (1 - sx) + grid[iy[:, None], (ix + 1) % cells_x] * sx
    high = grid[(iy[:, None] + 1) % cells_y, ix] * (1 - sx) + grid[(iy[:, None] + 1) % cells_y, (ix + 1) % cells_x] * sx
    return low * (1 - sy) + high * sy


def colored(base, grain):
    return np.array(base) + grain[..., None]


def image(pixels):
    return Image.fromarray(np.uint8(np.clip(pixels, 0, 255)))


def save(name, pixels):
    image(pixels).save(TARGET / ("VIS004" + name + ".png"), optimize=True)


def floor():
    n = 512
    y, x = np.mgrid[:n, :n] / n
    # Short, paired ribs pressed into the sheet at alternating angles.
    row = np.floor(y * 52)
    cell_x = (x * 36 + (row % 2) * .5) % 1 - .5
    cell_y = (y * 52) % 1 - .5
    shear = np.where(row % 2 == 0, .55, -.55)
    radial = np.sqrt(((cell_x + cell_y * shear) / .29) ** 2 + (cell_y / .27) ** 2)
    relief = np.maximum(0, 1 - radial ** 2)
    grain = RNG.normal(0, 3.5, (n, n)) + noise(n, n, 28, 29) * 2.5
    fleck = np.where(RNG.random((n, n)) < .017, 10, 0)
    save("Floor", colored((116, 122, 115), grain + fleck + relief * 7 + noise(n, n, 4, 5) * 5))
    dh_x = (np.roll(relief, -1, axis=1) - np.roll(relief, 1, axis=1)) * .30
    dh_y = (np.roll(relief, -1, axis=0) - np.roll(relief, 1, axis=0)) * .30
    normal = np.stack((-dh_x, dh_y, np.ones_like(dh_y)), axis=-1)
    normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
    save("FloorNormal", 127.5 * (1 + normal))


def concrete():
    n = 512
    sand = RNG.normal(0, 3.1, (n, n)) + 3 * noise(n, n, 108, 112)
    save("Wall", colored((190, 184, 164), sand + 4 * noise(n, n, 10, 9) + 4 * noise(n, n, 3, 4)))
    broad = noise(n, n, 5, 4) + noise(n, n, 7, 9) * .31 + noise(n, n, 32, 25) * .13
    damp = np.clip((broad - .33) * 2.3, 0, 1)
    ring = np.exp(-((broad - .44) / .082) ** 2)
    save("Ceiling", colored((191, 186, 170), sand * .7 + 3 * broad) -
         damp[..., None] * (18, 19, 21) - ring[..., None] * (7, 9, 10))
    h, w = 512, 1024
    y, x = np.mgrid[:h, :w] / np.array([h, w])[:, None, None]
    runoff = np.zeros_like(y)
    for _ in range(80):
        start, span = RNG.random(), RNG.uniform(.07, .90)
        wid, strength = RNG.uniform(.0009, .012), RNG.uniform(.08, .46)
        wobble = .0016 * np.sin(y * 5 + start * 30)
        dx = (x - start - wobble + .5) % 1 - .5
        vertical = np.maximum(0, 1 - y / span) ** .95
        runoff += strength * vertical * np.exp(-(dx / (wid * (.48 + vertical))) ** 2)
    texture = RNG.normal(0, 3.0, (h, w)) + 4 * noise(h, w, 14, 6) + 3 * noise(h, w, 53, 42)
    save("Parapet", colored((172, 172, 158), texture) -
         (np.clip(runoff, 0, 1) * (1 + .2 * noise(h, w, 64, 34)))[..., None] * (83, 81, 73))


def door():
    h, w = 1024, 512
    y, x = np.mgrid[:h, :w] / np.array([h, w])[:, None, None]
    grain = RNG.normal(0, 1.8, (h, w))
    enamel = colored((161, 169, 157), grain + noise(h, w, 37, 38) * 1.7 + noise(h, w, 5, 11) * 2.3)
    edge = np.minimum(x, 1 - x)
    crumb = (noise(h, w, 90, 123) + .38 * noise(h, w, 220, 312)) * .0044
    bottom = .007 + .009 * noise(h, w, 11, 2) + .018 * np.maximum(0, noise(h, w, 4, 3))
    # Local pits eat the bottom hem and isolated spots around the vertical folded edges.
    pits = (1 - y < bottom + crumb) | ((edge < .003 + crumb * .8) & (noise(h, w, 17, 31) > .33))
    oxide = colored((113, 71, 47), grain * 3 + noise(h, w, 79, 128) * 23)
    bloom = np.maximum(0, 1 - (1 - y) / np.maximum(.012, bottom + .024))
    enamel -= bloom[..., None] * (11, 26, 33)
    save("Door", np.where(pits[..., None], oxide, enamel))


def detail_atlas():
    n = 256
    y, x = np.mgrid[:n, :n]
    atlas = Image.new("RGB", (4 * n, 4 * n))
    colors = [(157, 158, 148), (43, 45, 43), (192, 187, 166), (87, 97, 94),
              (147, 91, 62), (69, 108, 108), (75, 101, 65), (151, 71, 53),
              (115, 91, 62), (184, 169, 133), (78, 94, 97)]
    for index, color in enumerate(colors):
        grain = RNG.normal(0, 2.3, (n, n)) + noise(n, n, 8, 7) * 2
        if index == 0:
            grain += RNG.normal(0, 2.4, (n, 1))
        if index == 8:
            edge = np.minimum(np.minimum(x, n - 1 - x), np.minimum(y, n - 1 - y))
            grain += RNG.normal(0, 8, (n, n)) + 4 * np.cos(x * .83) + 5 * np.cos(y * 1.19)
            grain -= np.where(edge < 13, 37, 0)
        if index in (9, 10):
            # Rolled/patterned privacy glass with uneven silhouettes on its other side.
            grain += 10 * np.sin(x * .42 + noise(n, n, 31, 46)) + 5.0 * noise(n, n, 53, 75)
            grain += 9 * noise(n, n, 5, 7) + 5 * np.cos(x * .14)
        atlas.paste(image(colored(color, grain)), ((index % 4) * n, (index // 4) * n))
    font = ImageFont.truetype(str(FONT), 88)
    for index, surname in enumerate(["佐藤", "中村", "高橋", "田中", "伊藤"], start=11):
        # Lettering occupies the middle third of one cell, mapped onto a 13 x 5 cm plate.
        plate = image(colored((200, 193, 173), noise(n, n, 10, 3) * 3 + RNG.normal(0, 1.7, (n, n))))
        ink = ImageDraw.Draw(plate)
        ink.text((n / 2, n / 2 - 2), surname, font=font, anchor="mm", fill=(44, 44, 40),
                 stroke_width=0)
        atlas.paste(plate, ((index % 4) * n, (index // 4) * n))
    atlas.save(TARGET / "VIS004Fittings.png", optimize=True)


if __name__ == "__main__":
    floor()
    concrete()
    door()
    detail_atlas()
