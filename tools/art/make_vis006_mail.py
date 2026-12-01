"""Draw the original mailbox dial faces, tape labels and printed paper stock."""
from io import BytesIO
from functools import lru_cache
from math import cos, pi, sin
from pathlib import Path
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parents[2]
FONT = ROOT / "Assets/Font/NotoSansJP-Regular.ttf"
TARGET = ROOT / "Assets/Texture/VIS006MailPrint.png"
RNG = random.Random(198511)
FIBRE = np.random.default_rng(198511)


@lru_cache(maxsize=None)
def font(size):
    return ImageFont.truetype(str(FONT), size)


def glyph(draw, at, words, size, colour):
    draw.text(at, words, font=font(size), fill=colour)


# Square atlas cells are mapped to the actual aspect ratio by the paper mesh.
def type_lines(d, box, rng, ink, pitch=5):
    x, y, right, bottom = box
    for row in range(y, bottom - 1, pitch):
        end = right - rng.choice([0, 1, 3, 5, 12])
        for start in range(x, end, 4):
            length = rng.choice([1, 2, 3])
            d.line((start, row, min(start + length, end), row), fill=ink)


def postcode(d, x, y, width):
    for i in range(7):
        left = x + i * (width + 2) + (3 if i >= 3 else 0)
        d.rectangle((left, y, left + width, y + width + 2), outline="#b57f72")


def pizza_menu(d, rng):
    ink, red = "#685649", "#905f4c"
    glyph(d, (13, 11), "窯焼きピザ", 18, red)
    glyph(d, (153, 19), "お持ち帰り・配達", 8, ink)
    d.line((12, 43, 242, 43), fill=red)
    for col in range(2):
        for row in range(2):
            x, y = 14 + 118 * col, 53 + 80 * row
            d.ellipse((x + 4, y + 2, x + 68, y + 38), fill="#b99d72", outline=ink)
            d.ellipse((x + 8, y + 5, x + 64, y + 35), fill="#c4ac82", outline=red)
            for _ in range(40):
                a = rng.random() * 2*pi
                r = rng.random() ** .5
                px, py = x+36+int(25*r*cos(a)), y+20+int(12*r*sin(a))
                d.line((px,py,px+2,py+1),fill=rng.choice([red, ink, "#998b69"]))
            glyph(d, (x, y+40), ["マルゲリータ", "きのことチーズ", "トマトとバジル", "季節の野菜"][2*row+col], 8, ink)
            type_lines(d, (x,y+57,x+99,y+68), rng, ink)
    d.line((13,216,243,216), fill=red)
    type_lines(d, (13,224,241,246), rng, ink)


def property_leaflet(d, rng):
    ink, gray = "#5f655f", "#9a9f8f"
    glyph(d, (15, 7), "住まいのご案内", 16, ink)
    glyph(d, (16, 32), "分譲・賃貸", 8, ink)
    for x, y, w, h in [(15,53,140,85),(80,155,157,74)]:
        d.rectangle((x,y,x+w,y+h), outline=ink,width=3)
        for k in range(x+3,x+w//2-8,6):
            d.line((k,y+4,k,y+h-4),fill="#bebfb1")
        for a,b in [((.46,0),(.46,.60)),((.46,.79),(.46,1)),((.46,.54),(.63,.54)),
                    ((.75,.54),(1,.54)),((.70,0),(.70,.54))]:
            d.line((x+w*a[0],y+h*a[1],x+w*b[0],y+h*b[1]), fill=ink,width=2)
        d.arc((x+.46*w-13,y+.65*h-13,x+.46*w+13,y+.65*h+13),180,270,fill=gray)
        glyph(d, (x+.13*w, y+.36*h), "洋室", 7, ink)
    type_lines(d, (167,60,240,130), rng, ink)
    type_lines(d, (15,158,68,227), rng, ink)
    d.line((14,238,241,238), fill=gray)


def utility_leaflet(d, rng):
    ink, blue = "#656b68", "#647e85"
    glyph(d,(17,18),"水まわり修理",15,blue)
    glyph(d,(17,45),"蛇口・配管の点検",9,ink)
    type_lines(d,(17,72,157,108),rng,ink)
    # Small offset-printed line illustration of a tap.
    d.line([(183,97),(183,78),(193,69),(219,69),(219,57),(228,57),(228,77),
            (221,83),(198,83),(194,87),(194,97)],fill=blue,width=2)
    d.line([(206,68),(206,57),(196,57),(196,52),(218,52),(218,56),(211,56),(211,68)],fill=blue,width=2)
    for y in (130,165,200):
        d.rectangle((18,y,39,y+15),outline=blue)
        d.line((24,y+7,28,y+11,35,y+4),fill=blue)
        type_lines(d,(48,y,233,y+22),rng,ink)
    d.line((16,237,238,237),fill=blue)


def newsprint(d, rng, inside):
    ink, muted = "#575954", "#72756d"
    news = ("商店街の朝市には旬の野菜が並んだ。近所の人たちが買い物に訪れた。"
            "市民会館で開かれた展示会には地域の作品が集まった。図書室からのお知らせ。"
            "週末の催しでは子どもたちも参加し、会場は終日にぎわった。")
    if not inside:
        glyph(d,(13,5),"夕　刊",20,ink)
        glyph(d,(161,17),"地域・くらし",9,ink)
        d.line((12,38,245,38),fill=ink,width=2)
    top = 13 if inside else 51
    for x in (13,72,131,190):
        for y in range(top,244,63):
            d.line((x,y,x+50,y),fill=muted)
            for col in range(x+2,x+48,7):
                offset = rng.randrange(len(news))
                for line, row in enumerate(range(y+3,min(y+57,243),7)):
                    glyph(d,(col,row),news[(offset+line)%len(news)],6,muted)
    # A small halftone streetscape and caption interrupt the vertical type.
    x0, y0 = (92,25) if inside else (141,71)
    d.rectangle((x0,y0,x0+85,y0+54),fill="#b9bbb4",outline=ink)
    for px in range(2,83,2):
        roof = 20 + int(8*sin(px*.075)) - (9 if 37 < px < 54 else 0)
        for py in range(roof,53,3):
            if (px//2 + py//3) % 5 and rng.randrange(7):
                d.point((x0+px,y0+py), fill=ink)


def envelope(d, large):
    seam = "#b69a72" if large else "#c3bbab"
    if large:
        # Brown document envelope with a pasted address label and postage mark.
        d.rectangle((68,87,181,170),fill="#d9d2bb")
        glyph(d,(77,99),"御　中",8,"#777468")
        d.line((78,119,157,119),fill="#a7a38e")
        d.rectangle((20,15,47,36),outline="#8e8069")
        glyph(d,(23,18),"料金",7,"#857864")
        d.line((3,235,24,246,231,246,250,237),fill=seam)
    else:
        # Folded and glued seams on the reverse of a long envelope.
        d.line((3,16,17,39,125,70,239,37,252,14),fill=seam,width=2)
        d.line((129,71,129,232),fill=seam)
        d.line((3,239,25,228,230,228,253,239),fill=seam)
        d.line((4,243,25,232,230,232),fill="#d6cfbe")


def print_page(kind):
    bases = ["#d8ceae","#d8d7c4","#dce0d3","#b8bbb4","#e2d9c5",
             "#bda27d","#e0d7c5","#c0c1b8","#d4d5c7"]
    paper = Image.new("RGB",(256,256),bases[kind])
    d = ImageDraw.Draw(paper)
    rng = random.Random(3152+kind)
    if kind in (0,1,2):
        (pizza_menu, property_leaflet, utility_leaflet)[kind](d,rng)
    elif kind in (3,7):
        newsprint(d,rng,kind==7)
    elif kind in (4,5):
        envelope(d,kind==5)
    elif kind==6:
        glyph(d,(83,11),"郵 便 は が き",10,"#a48676")
        postcode(d,137,36,11)
        d.rectangle((18,19,52,57),outline="#9caca4",width=2)
        d.polygon([(21,48),(32,31),(39,43),(46,33),(49,48)],fill="#8c9d95")
        d.line((118,82,118,230),fill="#c0b6a4")
        for y in (153,177,201):
            d.line((133,y,229,y),fill="#b7b09d")
    else:
        type_lines(d,(19,143,115,175),rng,"#989e91")
        type_lines(d,(138,143,233,175),rng,"#989e91")
        glyph(d,(19,189),"お申し込み・お問い合わせ",8,"#8a8e83")
    return paper


def name_tape(index):
    names = ("田辺 森 川口 - 松井 井上 - - 長谷川 杉本 青木 藤原 - 原 木下 "
             "小林 - 福田 大野 近藤 中村 上野 高野 - 清水 長田 石川 - 小西 岡本 "
             "山田 - 林 山下 - 広瀬 田中 石井 - 松田 鈴木 - 安藤 野口 加藤").split()
    base = [(213,208,185),(203,197,167),(221,219,202),(213,207,182)][index % 4]
    tape = Image.new("RGB", (160, 28), base)
    d = ImageDraw.Draw(tape)
    d.line((0,26,159,26),fill="#938c75")
    if names[index] != "-":
        glyph(d,(RNG.randint(42,52),-2), " ".join(names[index]), RNG.randint(18,20), "#514f45")
    for x in (2,139):
        edge = x + RNG.randrange(12,19)
        d.polygon([(x,1),(edge,0),(edge-2,24),(x+2,26)], fill="#c5b78c")
        d.line((x+3,3,edge-2,2),fill="#dbd3b3")
        d.line((edge-1,4,edge-3,23),fill="#a99d77")
    return tape


def build():
    atlas = Image.new("RGB", (1024,1024), "#d0c6ad")
    for i in range(9):
        atlas.paste(print_page(i), ((i%3)*256,(i//3)*256))
    d = ImageDraw.Draw(atlas)
    cx,cy = 896,128
    d.ellipse((cx-117,cy-117,cx+117,cy+117),fill="#292c2d")
    for i in range(40):
        a = i*2*pi/40-pi/2
        inner = 90 if i%4==0 else 98
        d.line((cx+inner*cos(a),cy+inner*sin(a),cx+108*cos(a),cy+108*sin(a)),fill="#d2d1bf",width=3 if i%4==0 else 2)
        if i%4==0:
            x,y=cx+76*cos(a),cy+76*sin(a)
            d.text((x,y),str(i//4),anchor="mm",font=ImageFont.truetype(str(FONT),22),fill="#d8d8c8")
    for r, colour in [(56,"#4e5251"),(51,"#2b302e"),(44,"#3a3e3a")]:
        d.ellipse((cx-r,cy-r,cx+r,cy+r),fill=colour)
    d.polygon([(cx-6,cy-42),(cx+5,cy-42),(cx+3,cy-20),(cx-3,cy-20)], fill="#d5c9a6")
    # Swatches used on the rolled steel bezel and the dark knurled grip.
    d.rectangle((785,266,865,310),fill="#a6aaa0")
    d.rectangle((884,266,965,310),fill="#393e39")
    for i in range(45):
        atlas.paste(name_tape(i), (4+(i%6)*170,772+(i//6)*31))
    pixels = np.asarray(atlas).astype(np.float32)
    noise = FIBRE.normal(0,2.7,(1024,1024,1))
    pixels = np.uint8(np.clip(pixels+noise,0,255))
    buf = BytesIO()
    Image.fromarray(pixels).save(buf, format="PNG", optimize=True)
    if not TARGET.exists() or TARGET.read_bytes()!=buf.getvalue():
        TARGET.write_bytes(buf.getvalue())


if __name__ == "__main__":
    build()
