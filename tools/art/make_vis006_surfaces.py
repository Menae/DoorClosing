"""Generate the VIS-006 entrance finishes. Requires Pillow and NumPy."""

from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw


OUTPUT = Path(__file__).resolve().parents[2] / "Assets/Texture/VIS006Surfaces"
SIZE = 1024
RNG = np.random.default_rng(19850506)


def byte_image(data):
    return Image.fromarray(np.rint(np.clip(data, 0, 255)).astype(np.uint8))


def noise(shape, columns, rows):
    """Bicubic noise with periodic borders in both directions."""
    cells = RNG.integers(0, 256, (rows, columns), dtype=np.uint8)
    padded = Image.fromarray(np.pad(cells, 2, mode="wrap"))
    h, w = shape
    return (np.asarray(padded.resize((w, h), Image.Resampling.BICUBIC,
                                     box=(2, 2, columns + 2, rows + 2)),
                       dtype=np.float32) - 127.5) / 127.5


def save_finish(name, rgb, smoothness, height, width_m, height_m):
    h, w = height.shape
    base = np.dstack((rgb, smoothness * 255))
    byte_image(base).save(OUTPUT / (name + ".png"), optimize=True)
    # Height is in mm. Derivatives are metric even on the rectangular brick module.
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * w / (2000 * width_m)
    dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * h / (2000 * height_m)
    normals = np.stack((-dx, dy, np.ones_like(dx)), axis=-1)
    normals /= np.linalg.norm(normals, axis=-1, keepdims=True)
    normal_image = byte_image((normals + 1) * 127.5)
    normal_image.resize((512, 512), Image.Resampling.LANCZOS).save(
        OUTPUT / (name + "Normal.png"), optimize=True)


def terrazzo():
    # A 960 mm bay: beige cement with split marble, quartz, ochre and slate chips.
    # Draw every fragment touching a boundary on the opposite edge as well.
    shape = (SIZE, SIZE)
    n = SIZE * 2
    mosaic = Image.new("RGB", (n, n), (150, 143, 129))
    relief = Image.new("L", (n, n), 96)
    color_draw, relief_draw = ImageDraw.Draw(mosaic), ImageDraw.Draw(relief)
    palette = np.array([(207, 200, 183), (188, 183, 167), (224, 216, 197),
                        (163, 152, 133), (124, 119, 109), (102, 101, 95),
                        (170, 145, 115), (139, 132, 121), (193, 173, 155)])
    probabilities = [.23, .15, .12, .09, .12, .075, .065, .10, .05]
    for count, radius in [(69000, (.48, 1.28)), (17000, (1.12, 2.65)),
                          (5200, (2.3, 4.7)), (550, (4.2, 6.3))]:
        for _ in range(count):
            cx, cy = RNG.uniform(0, SIZE, 2)
            scale = RNG.uniform(*radius)
            short = scale * RNG.uniform(.48, .96)
            orientation = RNG.uniform(0, 2 * np.pi)
            cs, sn = np.cos(orientation), np.sin(orientation)
            corners = int(RNG.integers(4, 8))
            angles = (np.arange(corners) + RNG.uniform(-.24, .24, corners)) * (2 * np.pi / corners)
            r = RNG.uniform(.65, 1.2, corners)
            px, py = scale * r * np.cos(angles), short * r * np.sin(angles)
            x, y = 2 * (cx + cs * px - sn * py), 2 * (cy + sn * px + cs * py)
            base = palette[RNG.choice(len(palette), p=probabilities)]
            rgb = tuple(int(v) for v in base + round(RNG.normal(0, 6)))
            elevation = int(RNG.integers(112, 193))
            x_tiles = [0, n] if x.min() < 0 else [0, -n] if x.max() >= n else [0]
            y_tiles = [0, n] if y.min() < 0 else [0, -n] if y.max() >= n else [0]
            for ox in x_tiles:
                for oy in y_tiles:
                    poly = list(zip((x + ox).astype(int).tolist(), (y + oy).astype(int).tolist()))
                    color_draw.polygon(poly, fill=rgb)
                    relief_draw.polygon(poly, fill=elevation)
    rgb = np.asarray(mosaic.resize(shape, Image.Resampling.LANCZOS), dtype=np.float32)
    chip = np.asarray(relief.resize(shape, Image.Resampling.LANCZOS), dtype=np.float32) / 255
    mottling = noise(shape, 17, 19) * 3.1 + noise(shape, 5, 5) * 2.2
    grain = RNG.normal(0, 1.4, shape)
    rgb += (mottling + grain)[:, :, None]
    # Flush, dulled divider strips bedded in the cast surface, with a hairline at the edge.
    y, x = np.indices(shape) + .5
    distance = np.minimum(np.minimum(x, SIZE - x), np.minimum(y, SIZE - y)) * .96 * 1000 / SIZE
    divider = np.clip(1.50 - distance, 0, 1)
    edge = np.exp(-((distance - 1.35) / .57) ** 2)
    rgb = rgb * (1 - divider[:, :, None]) + (np.array([134, 128, 111]) +
          grain[:, :, None]) * divider[:, :, None] - edge[:, :, None] * 13
    # Keep the aggregate-to-cement contrast while balancing the ground-floor lighting.
    rgb += np.array([3.5, .5, 3])
    smooth = .42 + chip * .33 + noise(shape, 23, 19) * .027 + divider * .09
    save_finish("Terrazzo", rgb, smooth, chip * .16 - edge * .12, .96, .96)


def ceramic(name, brown):
    shape = (SIZE, SIZE)
    # Fired ceramic covers a 225 x 67.5 mm module or 100 mm square module including grout.
    cols, rows = (5, 16) if brown else (10, 10)
    pitch_x, pitch_y = (.225, .0675) if brown else (.10, .10)
    width_m, height_m = cols * pitch_x, rows * pitch_y
    y, x = np.indices(shape, dtype=np.float32) + .5
    x, y = x / SIZE * cols, y / SIZE * rows
    row = y.astype(int)
    if brown:
        x += (row % 2) * .5
    col = x.astype(int) % cols
    uneven = noise(shape, 82, 85) * .26 + noise(shape, 29, 34) * .17
    dx = np.minimum(x % 1, 1 - x % 1) * pitch_x * 1000
    dy = np.minimum(y % 1, 1 - y % 1) * pitch_y * 1000
    distance = np.minimum(dx, dy) + uneven
    # The shoulder is softly rolled over into the recessed mortar bed.
    half_joint = 3.65 if brown else 1.55
    coverage = np.clip((distance - half_joint + .5) / 1.15, 0, 1)
    shoulder = np.clip((distance - half_joint + .4) / (2.65 if brown else 1.85), 0, 1)
    shoulder = shoulder * shoulder * (3 - 2 * shoulder)
    mineral = noise(shape, 115, 105)
    pools = noise(shape, 49, 57) + .58 * noise(shape, 94, 102)
    kiln = RNG.normal(0, 1, (rows, cols, 1))[row, col]
    warm = RNG.normal(0, 1, (rows, cols, 1))[row, col]
    grit = RNG.normal(0, 1.35, shape)
    if brown:
        body = np.array([135, 120, 52]) + kiln * [4.4, 4.0, 3.0] + warm * [1.2, .5, -.8]
        granules = np.clip((mineral - .44) * 9, 0, 6)
        # Fine horizontal drag lines from extrusion appear under the partly glazed face.
        grooves = noise(shape, 11, 465) * .73 + noise(shape, 51, 345) * .35
        body += (pools * 5.0 + grit * .97 + grooves * 2.8 - granules)[:, :, None]
        mortar = np.array([103, 112, 79]) + (mineral * 9.5 + grit * 2.2)[:, :, None]
        face_height = 1.42 + pools * .13 + grooves * .13
        smoothness = .39 + pools * .037 + kiln[:, :, 0] * .018
    else:
        body = np.array([204, 199, 177]) + kiln * [4.7, 4.4, 3.7] + warm * [1.5, .5, -1.5]
        body += (pools * 1.65 + grit * .55)[:, :, None]
        mortar = np.array([155, 151, 136]) + (mineral * 6.6 + grit)[:, :, None]
        face_height = 1.10 + pools * .055
        smoothness = .56 + pools * .025 + kiln[:, :, 0] * .014
    body -= ((1 - shoulder) * (11 if brown else 6))[:, :, None]
    rgb = mortar + coverage[:, :, None] * (body - mortar)
    height = face_height * shoulder + (1 - coverage) * mineral * .22
    smooth = .21 + coverage * (smoothness - .21)
    save_finish(name, rgb, smooth, height, width_m, height_m)


def weathering():
    # Two non-repeating translucent stains on sheltered corners by the outer entrance.
    shape = (512, 512)
    y, x = (np.indices(shape, dtype=np.float32) + .5) / 512
    alpha = np.zeros(shape)
    pale = np.zeros(shape)
    bends = noise(shape, 6, 12)
    texture = noise(shape, 78, 119)
    for salt, center, top, length, breadth, count in [
            (False, .42, .08, .79, .21, 19), (True, .39, .14, .55, .126, 35),
            (True, .70, .21, .34, .055, 9)]:
        for _ in range(count):
            start = float(np.clip(RNG.normal(center, breadth * .44), .04, .96))
            end = length * RNG.uniform(.32, 1)
            origin = top + RNG.uniform(-.04, .04)
            t = (y - origin) / end
            width = RNG.uniform(.003, .020) * (1.10 - .63 * np.clip(t, 0, 1))
            trail = np.exp(-((x - start - bends * .006 * t) / width) ** 2)
            fade = np.clip(t * 26, 0, 1) * np.clip(1 - t, 0, 1) ** .86
            layer = trail * fade * RNG.uniform(.045, .25)
            if salt:
                pale += layer
            else:
                alpha += layer * .95
    pale = np.clip(pale * (1 + texture * .95), 0, .62)
    alpha = np.clip(alpha * (1 + texture * .45), 0, .34)
    total = pale + alpha * (1 - pale)
    dark_rgb = np.array([79, 68, 58])
    salt_rgb = np.array([214, 212, 191]) + texture[:, :, None] * 14
    rgb = (dark_rgb * (alpha * (1 - pale))[:, :, None] + salt_rgb * pale[:, :, None]) / np.maximum(
        total[:, :, None], .00001)
    byte_image(np.dstack((rgb, total * 255))).save(OUTPUT / "Runoff.png", optimize=True)


if __name__ == "__main__":
    OUTPUT.mkdir(exist_ok=True, parents=True)
    terrazzo()
    ceramic("Brick", brown=True)
    ceramic("Ivory", brown=False)
    weathering()
