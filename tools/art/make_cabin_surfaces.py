"""Rebuild the original VIS-003 cabin surface maps and typeset prop artwork."""
from io import BytesIO
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / "Assets" / "Texture"
FONT = ROOT / "Assets" / "Font" / "NotoSansJP-Regular.ttf"
BICUBIC = Image.Resampling.BICUBIC
RNG = np.random.default_rng(31081984)


def noise(size, cells):
    """Smooth noise, independent of the destination texel density."""
    w, h = size
    small = RNG.normal(0, 1, (cells[1], cells[0])).astype("float32")
    return np.asarray(Image.fromarray(small).resize((w, h), BICUBIC))


def white(size):
    return RNG.standard_normal((size[1], size[0]), dtype="float32")


def coords(size):
    w, h = size
    x = np.linspace(0, 1, w, dtype="float32")[None, :]
    y = np.linspace(0, 1, h, dtype="float32")[:, None]
    return x, y  # zero y is the top of the PNG and V=1 on a Unity Quad.


def oval(x, y, cx, cy, rx, ry):
    return np.exp(-(((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2))


def ramp01(r):
    return np.clip(r, 0, 1)


def as_rgb(shade, base, gain):
    return np.stack([base[i] + gain[i] * shade for i in range(3)], axis=2)


def u8(data):
    return np.rint(np.clip(data, 0, 255)).astype("uint8")


def save_png(image, name):
    """Only touch changed source assets in an open Unity project."""
    path = OUTPUT / f"VIS003{name}.png"
    encoded = BytesIO()
    image.save(encoded, format="PNG")
    new_bytes = encoded.getvalue()
    if not path.exists() or path.read_bytes() != new_bytes:
        path.write_bytes(new_bytes)


def store(name, base, relief, metal, smooth, normal_strength=1):
    save_png(Image.fromarray(u8(base)), f"{name}Base")
    # Tangent-space +Y points up the texture. PNG rows increase downward.
    down, right = np.gradient(relief)
    nx = -right * normal_strength
    ny = down * normal_strength
    inv_length = 1 / np.sqrt(1 + nx * nx + ny * ny)
    normals = np.stack((nx * inv_length, ny * inv_length, inv_length), axis=-1)
    normal_image = Image.fromarray(u8(127.5 + 127.5 * normals))
    w, h = normal_image.size
    detail_size = (w // 2, h // 2)
    save_png(normal_image.resize(detail_size, Image.Resampling.LANCZOS), f"{name}Normal")
    # URP Lit reads R for metalness and A for smoothness in Metallic maps.
    r = Image.fromarray(u8(np.broadcast_to(metal, relief.shape)))
    a = Image.fromarray(u8(smooth))
    zero = Image.new("L", (w, h), 0)
    packed = Image.merge("RGBA", (r, zero, zero, a))
    save_png(packed.resize(detail_size, Image.Resampling.BOX), f"{name}Metallic")


def marks(size, strokes, x_range, y_range, length_range, slope, erode):
    """Interrupted shallow scrapes with a tapered end."""
    w, h = size
    layer = Image.new("L", size)
    d = ImageDraw.Draw(layer)
    for _ in range(strokes):
        px = RNG.uniform(*x_range) * w
        py = RNG.uniform(*y_range) * h
        length = RNG.uniform(*length_range) * w
        dy = length * RNG.uniform(-slope, slope)
        width = int(RNG.choice([1, 1, 1, 2, 2, 3]))
        tone = int(RNG.integers(60, 200))
        end = (px + length, py + dy)
        bend = (px + length * .55, py + dy * .38 + RNG.normal(0, 1.3))
        d.line([(px, py), bend], fill=tone, width=width)
        d.line([bend, end], fill=int(tone * .79), width=max(1, width - 1))
    interrupted = np.asarray(layer, dtype="float32") / 255
    return interrupted * ramp01((1 - erode) + noise(size, (w // 5, h // 5)) * erode)


def wood():
    size = (1024, 2048)
    x, y = coords(size)
    # Long, individually wandering fibres on quarter-cut printed veneer.
    bend = noise(size, (7, 5)) * .0038 + noise(size, (17, 10)) * .00065
    bent_x = x + bend + .0018 * np.sin(11 * y + 28 * x)
    broad = noise(size, (19, 3))
    spacing = RNG.uniform(.6, 1.5, 48)
    path = np.r_[0, np.cumsum(spacing)]
    uneven_x = np.interp(bent_x, np.linspace(0, 1, 49), path / path[-1]).astype("float32")
    vessels = np.zeros((size[1], size[0]), dtype="float32")
    for cycles, weight, thin in ((40, .55, 2.9), (87, .24, 4.7), (137, .13, 4.6)):
        phase = 2 * np.pi * (uneven_x * cycles + noise(size, (22, 4)) * .31)
        fade = .38 + .72 * ramp01(.58 + noise(size, (33, 4)) * .52)
        vessels += weight * fade * (.5 + .5 * np.sin(phase)) ** thin
    fibre = noise(size, (590, 18)) * .55 + noise(size, (280, 36)) * .45
    pores = ramp01((noise(size, (425, 165)) - .38) * .95)
    abrasion = marks(size, 34, (.04, .86), (.49, .62), (.007, .095), .14, .48)
    incised = marks(size, 13, (.02, .91), (.51, .61), (.01, .125), .09, .40)
    # Small former adhesive label, slightly tilted; only its edges retain dirt.
    tx = x - .74 + (y - .42) * .09
    ty = y - .42 - (x - .74) * .022
    outline_dist = np.maximum(np.abs(tx) - .060, (np.abs(ty) - .014) * 2)
    remnant = ramp01(.5 - outline_dist * 380)
    rim = np.exp(-((outline_dist + .001) / .0022) ** 2)
    rim *= ramp01(.36 + noise(size, (160, 180)) * .45)
    shade = (broad * 5.0 - (vessels - .23) * 30 + fibre * 4.7 - pores * 5.1
             + white(size) * .85 + abrasion * 41 - incised * 29 + remnant * 2.2 - rim * 13)
    # Pale golden teak under the cabin's warm-white lighting.
    base = as_rgb(shade, (150, 125, 76), (1, .79, .60))
    relief = -vessels * .8 - pores * .45 - incised * 1.0
    smooth = 112 + fibre * 3 - abrasion * 27 - incised * 18 - rim * 20
    store("Wood", base, relief, 0, smooth, .47)


def brushed(name, size):
    x, y = coords(size)
    w, h = size
    grain = (noise(size, (w, 7)) * .43 + noise(size, (w // 2, 21)) * .35
             + noise(size, (w, 94)) * .22)
    cloudy = noise(size, (10, 17)) * .21 + noise(size, (19, 31)) * .11
    short = noise(size, (w // 2, h // 12))
    rough = np.zeros((h, w), dtype="float32")
    if name == "Door":
        # The door meeting edge is U=0. Keep the broad field quite clean.
        grime = np.exp(-x * 58) * (.57 + .20 * noise(size, (3, 24)))
        grime += np.exp(-(1 - y) * 30) * (.59 + .20 * noise(size, (27, 5)))
        grime += oval(x, y, .14, .943, .31, .055) * .15
        scratches = marks(size, 34, (.02, .92), (.83, .99), (.007, .11), .45, .52)
        for cx, cy in ((.10, .49), (.19, .52), (.125, .458)):
            rough += .14 * oval(x, y, cx, cy, .065, .047)
        base_tint = (185, 184, 179)
    else:
        grime = np.exp(-np.minimum(x, 1 - x) * 95) * .22
        grime = grime + .07 * oval(x, y, .44, .68, .38, .24)
        scratches = marks(size, 20, (.08, .83), (.32, .79), (.018, .111), .5, .4)
        # Irregular overlaps around the hand-height button area.
        for _ in range(26):
            rough += RNG.uniform(.12, .30) * oval(
                x, y, RNG.uniform(.24, .76), RNG.uniform(.43, .72),
                RNG.uniform(.035, .11), RNG.uniform(.006, .025))
        base_tint = (177, 177, 171)
    grime = ramp01(grime)
    smudge = ramp01(rough * (.85 + noise(size, (53, 96)) * .28))
    shade = (grain * 7.4 + short * 1.8 + cloudy * 3 + white(size) * .6
             - grime * 55 - smudge * 12 + scratches * 25)
    base = as_rgb(shade, base_tint, (1, .985, .96))
    base[:, :, 2] -= grime * 3
    metal = 230 - grime * 110 - smudge * 30
    smooth = 145 + grain * 10 + short * 4 - grime * 62 - smudge * 75 - scratches * 36
    store(name, base, grain * .76 + short * .18 - scratches * 1.0, metal, smooth, .47)


def floor():
    size = (1024, 1024)
    x, y = coords(size)
    coarse = noise(size, (17, 19))
    pepper = noise(size, (490, 560))
    chips = Image.new("L", size, 128)
    d = ImageDraw.Draw(chips)
    for _ in range(23000):
        cx, cy = RNG.random(2) * size
        r = RNG.uniform(.45, 2.25)
        tone = int(RNG.choice((57, 78, 91, 155, 170, 190, 203)))
        d.polygon([(cx-r, cy-r*.33), (cx+r*.7, cy-r*.9),
                   (cx+r, cy+r*.55), (cx-r*.31, cy+r)], fill=tone)
    chips = (np.asarray(chips, dtype="float32") - 128) / 64
    worn = oval(x, y, .47, .90, .38, .23) * (.90 + .12 * coarse)
    worn += oval(x, y, .63, .74, .19, .20) * .16
    worn = ramp01(worn)
    shoe = marks(size, 29, (.10, .84), (.67, .99), (.008, .061), .65, .55)
    dark = marks(size, 21, (.04, .88), (.13, .97), (.005, .050), .50, .58)
    shade = ((chips * 6.4 + pepper * 2) * (1 - worn * .35)
             + coarse * 2.5 + noise(size, (95, 99)) * 1.5 + white(size) * .9
             + worn * 15 + shoe * 22 - dark * 24)
    base = as_rgb(shade, (102, 103, 98), (.99, 1.0, .95))
    relief = (chips * .15 + pepper * .15) * (1 - worn * .7) - shoe * .22
    smooth = 77 + worn * 53 + pepper * 4 - dark * 25
    store("Floor", base, relief, 0, smooth, .65)


def label_text(draw, where, words, px, color, anchor="lt", weight=0):
    font = ImageFont.truetype(str(FONT), px)
    draw.text(where, words, font=font, fill=color, anchor=anchor,
              stroke_width=weight, stroke_fill=color)


def finish_label(image, name, paper_color, grain, stains):
    w, h = image.size
    x, y = coords((w, h))
    pixels = np.asarray(image).astype("float32")
    edge = np.minimum(np.minimum(x, 1-x) * w, np.minimum(y, 1-y) * h)
    grime = np.exp(-edge / max(2., h * .011)) * (5 + 3 * noise((w, h), (33, 17)))
    old = noise((w, h), (9, 7)) * stains + white((w, h)) * grain - grime
    # Increased weathering on light paper, with just a little ink variation.
    paper_mask = .38 + .62 * ramp01(pixels.mean(axis=2) / paper_color)
    pixels += (old * paper_mask)[:, :, None] * [1., 1.04, 1.18]
    save_png(Image.fromarray(u8(pixels)), name)


def inspection_label():
    size = (900, 600)
    cream, ink, green = (227, 225, 198), (45, 64, 58), (52, 99, 82)
    image = Image.new("RGB", size, cream)
    d = ImageDraw.Draw(image)
    d.rectangle((17, 17, 882, 582), outline=green, width=7)
    d.rectangle((29, 29, 870, 570), outline=green, width=2)
    d.rectangle((31, 31, 869, 99), fill=green)
    label_text(d, (450, 64), "昇　降　機　保　守　記　録", 30, cream, "mm")
    label_text(d, (450, 168), "定期検査済証", 89, ink, "mm", 1)
    d.line((68, 229, 832, 229), fill=green, width=3)
    label_text(d, (450, 271), "下記の昇降機の定期検査を実施しました。", 31, ink, "mm")
    d.rectangle((72, 325, 828, 453), outline=green, width=3)
    d.line((295, 326, 295, 452), fill=green, width=3)
    d.line((74, 390, 827, 390), fill=green, width=2)
    for cy, key, value in [(357, "設備番号", "ＥＶ－０１"), (422, "検査区分", "定　期")]:
        label_text(d, (185, cy), key, 30, ink, "mm")
        label_text(d, (325, cy), value, 31, ink, "lm")
    label_text(d, (76, 505), "深瀬昇降機製作所　保守点検係", 29, ink, "lm")
    d.ellipse((713, 465, 805, 557), outline=(136, 73, 57), width=4)
    d.ellipse((720, 472, 798, 550), outline=(136, 73, 57), width=2)
    label_text(d, (759, 511), "検済", 26, (136, 73, 57), "mm", 1)
    finish_label(image, "Inspection", 227, .75, .92)


def camera_label():
    size = (960, 320)
    dark, red, ivory = (54, 53, 48), (137, 49, 38), (225, 222, 204)
    image = Image.new("RGB", size, ivory)
    d = ImageDraw.Draw(image)
    d.rounded_rectangle((9, 9, 950, 310), radius=12, outline=red, width=7)
    d.rounded_rectangle((25, 27, 227, 293), radius=4, fill=red)
    # A fixed surveillance camera housing and its wall bracket.
    d.polygon([(46, 112), (66, 85), (206, 122), (191, 150)], fill=ivory)
    d.polygon([(62, 122), (173, 151), (164, 178), (77, 156)], fill=ivory)
    d.line([(103, 164), (95, 188), (68, 179), (68, 206)],
           fill=ivory, width=9)
    d.rectangle((48, 196, 74, 208), fill=ivory)
    label_text(d, (126, 252), "防　犯", 27, ivory, "mm")
    label_text(d, (591, 77), "録　　画　　中", 35, red, "mm", 1)
    label_text(d, (592, 175), "防犯カメラ作動中", 76, dark, "mm", 2)
    d.line((271, 236, 911, 236), fill=red, width=2)
    label_text(d, (592, 262), "共 用 部 防 犯 設 備", 24, dark, "mm")
    finish_label(image, "Camera", 225, .7, .9)


def emergency_label():
    size = (960, 480)
    gold, ink = (222, 183, 70), (49, 47, 39)
    image = Image.new("RGB", size, gold)
    d = ImageDraw.Draw(image)
    d.rectangle((13, 13, 946, 466), outline=ink, width=5)
    d.rectangle((29, 29, 931, 133), fill=ink)
    # Signal triangle cut directly from the dark title bar.
    d.polygon([(71, 108), (103, 51), (135, 108)], fill=gold)
    d.line((103, 72, 103, 91), fill=ink, width=6)
    d.ellipse((100, 98, 106, 104), fill=ink)
    label_text(d, (511, 81), "非常時のご案内", 67, gold, "mm", 1)
    label_text(d, (65, 180), "万一、途中で停止したときは", 47, ink, weight=1)
    d.line((65, 256, 891, 256), fill=ink, width=2)
    label_text(d, (65, 297), "インターホンでお知らせください。", 44, ink, weight=1)
    label_text(d, (65, 376), "ドアから離れ、応答をお待ちください。", 34, ink)
    finish_label(image, "Emergency", 200, .85, 1.15)


def notice_label():
    size = (700, 990)
    paper, ink, dull_red = (228, 223, 204), (60, 59, 54), (145, 79, 67)
    image = Image.new("RGB", size, paper)
    d = ImageDraw.Draw(image)
    label_text(d, (641, 70), "共用部掲示　設備第０４号", 22, ink, "rt")
    label_text(d, (65, 143), "ご入居の皆さまへ", 32, ink)
    label_text(d, (350, 263), "お 知 ら せ", 67, ink, "mm", 1)
    d.line((92, 323, 608, 323), fill=ink, width=3)
    label_text(d, (350, 386), "共用部の清掃について", 42, ink, "mm", 1)
    for cy, line in [(470, "いつも共用部の美化にご協力いただき、"),
                     (521, "ありがとうございます。"),
                     (606, "清掃中は、エレベーターの床が"),
                     (657, "滑りやすくなることがあります。"),
                     (708, "足元にお気をつけてご利用ください。")]:
        label_text(d, (62, cy), line, 29, ink)
    d.line((62, 808, 638, 808), fill=(164, 159, 144), width=2)
    label_text(d, (566, 856), "夕枝建物管理株式会社　設備管理室", 26, ink, "rm")
    d.rectangle((578, 827, 636, 885), outline=dull_red, width=3)
    label_text(d, (607, 856), "管理", 21, dull_red, "mm", 1)
    finish_label(image, "Notice", 228, .95, 1.5)


def capacity_label():
    size = (960, 320)
    ink = (48, 48, 45)
    streak = noise(size, (4, 275)) * 1.9 + white(size) * .9
    image = Image.fromarray(u8(as_rgb(streak, (173, 173, 164), (1, 1, 1))))
    d = ImageDraw.Draw(image)
    d.rectangle((14, 14, 945, 305), outline=(87, 86, 81), width=3)
    label_text(d, (480, 109), "定員15名　積載量1000kg", 65, ink, "mm", 2)
    d.line((78, 174, 882, 174), fill=ink, width=2)
    label_text(d, (480, 231), "深瀬昇降機製作所", 45, ink, "mm", 1)
    finish_label(image, "Capacity", 173, .45, .5)


if __name__ == "__main__":
    wood()
    brushed("Door", (1024, 2048))
    brushed("Panel", (512, 2048))
    floor()
    inspection_label()
    camera_label()
    emergency_label()
    notice_label()
    capacity_label()
