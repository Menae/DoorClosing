"""Generate the original VIS-004 lift landing surface and equipment maps."""
from io import BytesIO
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parents[2]
FONT = ROOT / "Assets/Font/NotoSansJP-Regular.ttf"
OUT = ROOT / "Assets/Texture"
RNG = np.random.default_rng(19850308)


def noise(width, height, columns, rows):
    small = Image.fromarray(RNG.normal(size=(rows, columns)).astype("float32"))
    return np.asarray(small.resize((width, height), Image.Resampling.BICUBIC))


def rgb(values):
    return Image.fromarray(np.uint8(np.clip(np.rint(values), 0, 255)))


def save(image, name):
    path = OUT / ("VIS004Hall" + name + ".png")
    buffer = BytesIO()
    image.save(buffer, format="PNG")
    data = buffer.getvalue()
    if not path.exists() or data != path.read_bytes():
        path.write_bytes(data)


def lettering(draw, xy, value, size, color, anchor="mm", stroke=0):
    font = ImageFont.truetype(str(FONT), size)
    draw.text(xy, value, font=font, fill=color, anchor=anchor,
              stroke_width=stroke, stroke_fill=color)


def tiles():
    # 35 square fired tiles across the full 3.50 m side wall, eight courses high.
    width, height = 1024, 256
    y, x = np.mgrid[0:height, 0:width]
    tx = (x + .5) / width * 35
    ty = (y + .5) / height * 8
    distance = np.minimum(np.minimum(tx % 1, 1 - tx % 1),
                          np.minimum(ty % 1, 1 - ty % 1))
    joint = np.clip((distance - .011) / .054, 0, 1)
    variation = RNG.normal(0, 3.2, (8, 35))[ty.astype(int), tx.astype(int)]
    grain = RNG.normal(0, 1, (height, width))
    uneven = noise(width, height, 29, 10)
    runoff = np.maximum(noise(width, height, 103, 4) - .42, 0)
    lower_dirt = np.exp(-(height - y) / 34) * (3 + 8 * runoff)
    glaze = (np.array([184, 177, 155]) + (variation + 1.9 * uneven +
             grain * 1.1 - lower_dirt)[:, :, None])
    grout = np.array([118, 115, 101]) + (grain * 3.1 - lower_dirt)[:, :, None]
    base = grout * (1 - joint[:, :, None]) + glaze * joint[:, :, None]
    save(rgb(base), "Tiles")
    relief = 2.4 * joint + uneven * .07 + grain * .07
    dy, dx = np.gradient(relief)
    normals = np.stack((-dx, dy, np.ones_like(dx)), axis=2)
    normals /= np.linalg.norm(normals, axis=2)[:, :, None]
    save(rgb((normals + 1) * 127.5).resize((512, 128), Image.Resampling.LANCZOS),
         "TilesNormal")


def painted_door():
    w, h = 440, 1008
    y, x = np.mgrid[0:h, 0:w]
    fine = RNG.normal(size=(h, w))
    mottling = noise(w, h, 9, 19)
    edge = np.minimum(x, w - x)
    rub = np.exp(-((x - 355) / 51) ** 2 - ((y - 525) / 65) ** 2)
    grime = np.exp(-(h - y) / 63) * (5 + 3 * np.abs(noise(w, h, 73, 9)))
    shade = .8 * fine + 2.3 * mottling - grime + 4 * rub - 9 * np.exp(-edge / 6)
    green = np.array([133, 146, 137]) + shade[:, :, None]
    oxide_edge = np.maximum(0, noise(w, h, 126, 12) + .25)
    rust_limit = 5 + 16 * oxide_edge + 28 * np.exp(-((x - 27) / 27) ** 2)
    corrosion = np.clip((rust_limit - (h - y)) / 7 + fine * .33, 0, 1)
    oxide = np.array([109, 78, 50]) + 12 * fine[:, :, None]
    image = rgb(green * (1 - corrosion[:, :, None]) + oxide * corrosion[:, :, None])
    d = ImageDraw.Draw(image)
    for _ in range(48):
        px, py = RNG.integers(5, w - 8), RNG.integers(788, h - 7)
        length = int(RNG.integers(2, 15))
        color = tuple(max(0, v - 12) for v in image.getpixel((px, py)))
        d.line((px, py, px + length, py + int(RNG.integers(-3, 4))), fill=color)
    return image


def board_face():
    w, h = 544, 360
    y, x = np.mgrid[:h, :w]
    grain = RNG.normal(size=(h, w))
    exposure = 3.5 * noise(w, h, 10, 8)
    old_sheet = ((np.abs(x - 356 - .025 * y) < 66) & (np.abs(y - 187) < 99))
    surface = np.array([89, 106, 88]) + (
        3 * grain + exposure - old_sheet * 8 + 1.5 * np.sin(2.7 * x + .3 * y)
    )[:, :, None]
    image = rgb(surface)
    d = ImageDraw.Draw(image)
    for _ in range(115):
        px, py = RNG.integers(24, w - 24), RNG.integers(30, h - 20)
        d.point((px, py), fill=(53, 66, 52))
        d.point((px + 1, py + 1), fill=(116, 129, 103))
    d.rounded_rectangle((203, 9, 341, 33), radius=2, fill=(190, 185, 164),
                        outline=(68, 71, 62), width=2)
    lettering(d, (272, 20), "掲　示　板", 17, (50, 57, 51))
    return image


def exit_sign():
    image = Image.new("RGB", (544, 128), (217, 223, 202))
    d = ImageDraw.Draw(image)
    green = (37, 112, 76)
    d.rectangle((6, 6, 537, 121), fill=green)
    ink = (229, 233, 210)
    # A custom wayfinding icon drawn from basic strokes, separate from the type.
    d.line([(91, 102), (48, 102), (48, 22), (95, 22), (95, 48)], fill=ink, width=6)
    d.ellipse((76, 31, 92, 47), fill=ink)
    d.line([(83, 48), (72, 65), (88, 76), (106, 96)], fill=ink, width=9)
    d.line([(72, 64), (63, 79), (40, 86)], fill=ink, width=8)
    d.line([(81, 48), (95, 60), (110, 60)], fill=ink, width=6)
    d.line([(77, 49), (66, 48), (55, 59)], fill=ink, width=5)
    lettering(d, (318, 51), "非　常　口", 57, ink, stroke=1)
    lettering(d, (318, 98), "E M E R G E N C Y   E X I T", 16, ink)
    return image


def extinguisher_sign():
    image = Image.new("RGB", (544, 146), (207, 201, 179))
    d = ImageDraw.Draw(image)
    red, white = (165, 42, 30), (240, 229, 200)
    d.rectangle((5, 5, 538, 140), fill=red)
    lettering(d, (246, 54), "消　火　器", 62, white, stroke=1)
    lettering(d, (245, 110), "F I R E   E X T I N G U I S H E R", 16, white)
    d.polygon([(459, 36), (474, 36), (474, 75), (489, 75), (467, 100),
               (444, 75), (459, 75)], fill=white)
    return image


def dial():
    image = Image.new("RGB", (96, 96), (197, 194, 168))
    d = ImageDraw.Draw(image)
    d.arc((12, 12, 83, 83), 135, 266, fill=(157, 54, 44), width=7)
    d.arc((12, 12, 83, 83), 266, 318, fill=(68, 119, 78), width=7)
    d.arc((12, 12, 83, 83), 318, 405, fill=(157, 54, 44), width=7)
    d.line((48, 50, 61, 22), fill=(41, 44, 39), width=3)
    d.ellipse((43, 45, 52, 54), fill=(41, 44, 39))
    return image


def tank_label():
    image = Image.new("RGB", (260, 246), (208, 205, 182))
    d = ImageDraw.Draw(image)
    d.rectangle((4, 4, 255, 241), outline=(85, 83, 70), width=2)
    d.rectangle((9, 10, 251, 65), fill=(143, 38, 26))
    lettering(d, (130, 35), "粉末消火器", 36, (235, 226, 202), stroke=1)
    lettering(d, (130, 91), "蓄圧式　ＡＢＣ", 24, (53, 59, 52))
    for i, (c, initial) in enumerate([((123, 116, 88), "A"), ((151, 132, 49), "B"),
                                      ((48, 89, 122), "C")]):
        x = 53 + 76 * i
        d.ellipse((x - 23, 115, x + 23, 161), fill=c)
        lettering(d, (x, 137), initial, 28, (237, 227, 199))
    lettering(d, (130, 188), "粉末（ABC） 3.0 kg", 19, (49, 55, 51))
    d.line((27, 210, 232, 210), fill=(120, 121, 104), width=2)
    lettering(d, (130, 224), "共 用 設 備", 14, (77, 79, 69))
    return image


def atlas():
    # Bounds in pixels from the upper left. The matching UV rectangles live in ExteriorHallArt.
    image = Image.new("RGB", (1024, 1024), (114, 115, 99))
    for (left, top), face in (
        ((8, 8), painted_door()), ((468, 8), board_face()),
        ((468, 392), exit_sign()), ((468, 544), extinguisher_sign()),
        ((472, 720), dial()), ((598, 722), tank_label())
    ):
        pixels = np.pad(np.asarray(face), ((4, 4), (4, 4), (0, 0)), mode="edge")
        image.paste(Image.fromarray(pixels), (left - 4, top - 4))
    save(image, "Fittings")


if __name__ == "__main__":
    tiles()
    atlas()
