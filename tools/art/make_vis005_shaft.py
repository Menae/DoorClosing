"""Regenerate the VIS-005 landing-side shaft module, in metres, and its color atlas."""
from io import BytesIO
from math import cos, pi, sin
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw


ROOT = Path(__file__).resolve().parents[2]
MODEL = ROOT / "Assets/Models/VIS005ShaftModule.obj"
BLIND_MODEL = ROOT / "Assets/Models/VIS005BlindShaft.obj"
TEXTURE = ROOT / "Assets/Texture/VIS005ShaftAtlas.png"
SIZE = 1024
LOW, HIGH = -.18, 2.82  # Exactly one storey, including its sill and slab nose.
# Pixel rectangles in the PNG, measured from the top left. Leave padding at tile edges.
PATCHES = {
    "concrete": (0, 0, 736, 1024), "door": (736, 0, 1024, 640),
    "oxide": (736, 640, 880, 832), "iron": (880, 640, 1024, 832),
    "bright": (736, 832, 880, 1024), "rubber": (880, 832, 1024, 1024),
}


def texture():
    rng = np.random.default_rng(381977)
    atlas = Image.new("RGB", (SIZE, SIZE))

    def noise(w, h, nx, ny):
        values = Image.fromarray(rng.normal(size=(ny, nx)).astype(np.float32))
        return np.asarray(values.resize((w, h), Image.Resampling.BICUBIC))

    def color(base, variation):
        return Image.fromarray(np.uint8(np.clip(np.asarray(base) + variation[:, :, None], 0, 255)))

    w, h = 736, 1024
    y, x = np.mgrid[:h, :w]
    fine = rng.normal(0, 3, (h, w))
    pigment = 3.5 * noise(w, h, 6, 9) + 3 * noise(w, h, 28, 42)
    aggregate = 2.5 * noise(w, h, 172, 205) + fine
    seepage = np.maximum(noise(w, h, 65, 4) - .4, 0) * (3 + 3 * np.cos(y * .008))
    surface = pigment + aggregate - seepage
    for edge in (68, 383, 706, 976):
        # Offset form panels between pours. Laitance traces catch the light along their lips.
        joint = y - edge - .9 * np.sin(x * .014 + edge)
        surface += 6 * np.exp(-((joint + 1.8) / 1.3) ** 2) - 15 * np.exp(-(joint / 1.15) ** 2)
    for low, high, px in [(0, 383, 133), (383, 706, 81), (706, 976, 624)]:
        seam = (x - px - .6 * np.sin(y / 67))
        surface -= 8 * np.exp(-(seam / 1.5) ** 2) * ((y > low) & (y < high))
    for px in (58, 181, 551, 688):
        for py in (129, 434, 757):
            cx, cy = px + rng.uniform(-7, 7), py + rng.uniform(-9, 9)
            r = np.hypot(x - cx, y - cy)
            surface += 7 * np.exp(-((r - 5.6) / 1.3) ** 2) - 23 * np.exp(-(r / 3.4) ** 2)
            surface -= 5 * np.exp(-((x-cx-1) / 3.3) ** 2) * np.exp(-abs(y-cy) / 27) * (y > cy)
    aggregate_color = color([96, 96, 89], surface)
    draw = ImageDraw.Draw(aggregate_color)
    for _ in range(3300):
        cx, cy = int(rng.integers(w)), int(rng.integers(h))
        value = int(rng.integers(7, 23))
        ink = tuple(max(0, c - value) for c in aggregate_color.getpixel((cx, cy)))
        draw.line((cx, cy, cx + int(rng.choice([0, 0, 1, 2])), cy + int(rng.choice([0, 1]))), fill=ink)
    atlas.paste(aggregate_color, (0, 0))

    w, h = 288, 640
    y, x = np.mgrid[:h, :w]
    grime = np.maximum(noise(w, h, 54, 5), 0) * 3
    plate = noise(w, h, 8, 11) * 3 + rng.normal(0, 1.8, (h, w)) - grime
    # The pressed channels rise gradually on one flank and return sharply on the other.
    for center in (63, 218):
        channel = abs(x - center)
        plate += (channel < 9) * 5 + 16 * np.exp(-((x-center+10) / 3) ** 2)
        plate -= 23 * np.exp(-((x-center-11) / 3) ** 2)
    for cy in (65, 322, 574):
        plate += 13 * np.exp(-((y-cy+3) / 1.7) ** 2) - 17 * np.exp(-((y-cy-4) / 2.4) ** 2)
        for cx in (30, 102, 183, 257):
            rr = np.hypot(x-cx, y-cy)
            plate -= 13 * np.exp(-(rr / 2.4) ** 2)
    plate -= 12 * np.exp(-np.minimum(x, w-1-x) / 4)
    plate -= (8 + 6 * np.maximum(noise(w, h, 34, 3), 0)) * np.exp(-(h-1-y) / 40)
    atlas.paste(color((94, 104, 102), plate), (736, 0))

    for name, base, brushing in [
        ("oxide", (96, 84, 69), 1), ("iron", (69, 77, 77), 2),
        ("bright", (151, 155, 149), 4), ("rubber", (43, 47, 46), .8),
    ]:
        x0, y0, x1, y1 = PATCHES[name]
        w, h = x1-x0, y1-y0
        cloud = noise(w, h, 7, 8)
        mottling = 2 * cloud + rng.normal(0, 2, (h, w)) + brushing * noise(w, h, 100, 6)
        if name == "oxide":
            mottling -= 6 * np.maximum(0, noise(w, h, 16, 27) + .4)
        atlas.paste(color(base, mottling), (x0, y0))
    return atlas


def atlas_uv(name, u, v):
    left, top, right, bottom = PATCHES[name]
    inset = 4
    return ((left + inset + u * (right-left-2*inset)) / SIZE,
            1 - (bottom - inset - v * (bottom-top-2*inset)) / SIZE)


class Module:
    def __init__(self, name="VIS005ShaftModule", concrete_bottom=LOW):
        self.lines = ["# One metre per unit; Y up. Front faces the lift car.", f"o {name}"]
        self.count = 0
        self.concrete_bottom = concrete_bottom

    def face(self, points, patch, uvs):
        # Geometry is laid out in Unity local axes. Mirror X and invert winding for RH OBJ.
        points = np.asarray(points) * [-1, 1, 1]
        normal = np.cross(points[2] - points[0], points[1] - points[0])
        normal /= np.linalg.norm(normal)
        for point, (u, v) in zip(points, uvs):
            self.lines.append("v %.6f %.6f %.6f" % tuple(point))
            self.lines.append("vt %.7f %.7f" % atlas_uv(patch, u, v))
            self.lines.append("vn %.6f %.6f %.6f" % tuple(normal))
        indices = list(range(self.count + 1, self.count + len(points) + 1))
        for i in range(1, len(indices) - 1):
            self.lines.append("f " + " ".join(f"{n}/{n}/{n}" for n in (indices[0], indices[i+1], indices[i])))
        self.count += len(points)

    def box(self, x0, x1, y0, y1, z0, z1, patch):
        p = [(x0,y0,z0), (x1,y0,z0), (x1,y1,z0), (x0,y1,z0),
             (x0,y0,z1), (x1,y0,z1), (x1,y1,z1), (x0,y1,z1)]
        for face in ((4,5,6,7), (1,0,3,2), (0,4,7,3), (5,1,2,6), (7,6,2,3), (0,1,5,4)):
            points = [p[i] for i in face]
            if patch == "concrete" and face in ((4,5,6,7), (1,0,3,2)):
                uv = [((x+1.2)/2.4, (y-self.concrete_bottom)/3) for x, y, z in points]
            else:
                uv = [(0,0), (1,0), (1,1), (0,1)]
            self.face(points, patch, uv)

    def tube(self, start, end, radius, patch, sides=8):
        start, end = np.array(start), np.array(end)
        line = end - start
        line /= np.linalg.norm(line)
        axis = np.array([1.,0.,0.]) if abs(line[0]) < .9 else np.array([0.,1.,0.])
        a = np.cross(line, axis)
        a /= np.linalg.norm(a)
        b = np.cross(line, a)
        ring = [cos(i*2*pi/sides)*a + sin(i*2*pi/sides)*b for i in range(sides)]
        for i in range(sides):
            r, s = ring[i]*radius, ring[(i+1) % sides]*radius
            self.face([start+r, start+s, end+s, end+r], patch,
                      [(i/sides,0), ((i+1)/sides,0), ((i+1)/sides,1), (i/sides,1)])
        cap = [end + radius*q for q in ring]
        uv = [(.5+.49*cos(i*2*pi/sides), .5+.49*sin(i*2*pi/sides)) for i in range(sides)]
        self.face(cap, patch, uv)
        self.face([start + radius*q for q in reversed(ring)], patch, list(reversed(uv)))


def shaft():
    mesh = Module()
    box, tube = mesh.box, mesh.tube
    # Shaft wall and concrete slab, interrupting all surfaces at the clear opening.
    box(-1.2,-.45,LOW,HIGH,-.135,-.016,"concrete")
    box(.45,1.2,LOW,HIGH,-.135,-.016,"concrete")
    box(-.45,.45,2.10,HIGH,-.135,-.016,"concrete")
    box(-.45,.45,LOW,0,-.135,-.016,"concrete")
    # Zinc sill cap, nosing and angle below it. Highest point is exactly floor level.
    box(-.58,.58,-.112,-.017,-.018,.014,"iron")
    box(-.56,.56,-.027,0,-.090,.047,"bright")
    box(-.55,.55,-.027,-.022,.047,.05,"bright")
    for x in (-.43,-.24,.24,.43):
        box(x-.012,x+.012,-.147,-.039,-.016,.023,"oxide")
    for x in (-.50, .45):
        box(x,x+.05,0,2.10,-.084,.003,"iron")
    box(-.54,.54,2.10,2.17,-.084,.007,"iron")
    # Twin flange guide rail, clips, and anchor plates; continuous blade at each repeat.
    box(.745,.851,LOW,HIGH,-.016,.003,"iron")
    box(.784,.812,LOW,HIGH,.003,.039,"iron")
    box(.788,.808,LOW,HIGH,.039,.044,"bright")
    for y in (.47, 1.87):
        box(.697,.902,y-.065,y+.065,-.016,-.004,"oxide")
        for x in (.74, .858):
            box(x-.025,x+.025,y-.029,y+.029,-.004,.017,"iron")
            tube((x,y,.015), (x,y,.026), .015,"bright",6)
    # Three conduits grouped under saddle straps; one feed turns into the operator housing.
    for x, radius in ((-.989,.014),(-.940,.011),(-.9,.008)):
        tube((x,LOW,.004), (x,HIGH,.004), radius, "rubber")
    for y in (.30,1.34,2.56):
        box(-1.027,-.866,y-.025,y+.025,-.016,.002,"oxide")
        box(-1.004,-.879,y-.011,y+.011,.010,.021,"iron")
        for x in (-1.014,-.868):
            tube((x,y,.000), (x,y,.011), .008,"bright",6)
    y = 2.465
    tube((-.900,y,.001),(-.511,y,.001),.009,"rubber")
    box(-.548,-.354,2.37,2.558,-.015,.025,"iron")
    box(-.535,-.366,2.383,2.546,.025,.030,"oxide")
    for x in (-.516,-.385):
        tube((x,2.522,.029),(x,2.522,.036),.007,"bright",6)
    # The two narrow cabin windows frame different hardware as the slab passes.
    # Galvanized conduit doglegs out of the operator housing into a pull box.
    tube((-.361,2.466,.003),(-.301,2.466,.003),.012,"bright")
    tube((-.306,2.463,.003),(-.226,2.538,.003),.012,"bright")
    tube((-.229,2.533,.003),(-.229,2.591,.003),.012,"bright")
    box(-.303,-.153,2.580,2.712,-.015,.024,"iron")
    box(-.295,-.161,2.588,2.704,.024,.031,"oxide")
    for x, y in ((-.279,2.687),(-.178,2.606)):
        tube((x,y,.030),(x,y,.038),.008,"bright",6)
    # Cut both parts at the storey boundary so adjacent modules join continuously.
    for y0, y1 in ((2.707,HIGH),(LOW,-.112)):
        tube((-.229,y0,.002),(-.229,y1,.002),.014,"bright")
    box(-.259,-.198,2.756,2.772,-.014,.020,"iron")
    # A stepped sill support picks up the slab nose at the other cabin window.
    box(.145,.310,2.484,2.669,-.016,.000,"oxide")
    box(.173,.280,2.523,2.625,.000,.018,"iron")
    for x in (.165,.291):
        tube((x,2.647,.000),(x,2.647,.012),.011,"bright",6)
    for y0, y1 in ((2.54,HIGH),(LOW,-.083)):
        box(.205,.253,y0,y1,.001,.029,"iron")
        box(.202,.214,y0,y1,.029,.038,"bright")
    box(.151,.301,2.531,2.551,.018,.043,"iron")
    # A horizontal rolled header and two visible hanger wheels above the door.
    box(-.678,.677,2.203,2.326,-.016,.002,"oxide")
    box(-.675,.675,2.304,2.329,.002,.024,"iron")
    box(-.665,.665,2.320,2.327,.024,.027,"bright")
    for x in (-.329,.335):
        tube((x,2.295,.001),(x,2.295,.020),.054,"rubber",18)
        tube((x,2.295,.020),(x,2.295,.032),.038,"iron",14)
        tube((x,2.295,.032),(x,2.295,.039),.012,"bright",6)
        box(x-.018,x+.018,2.145,2.243,-.005,.012,"iron")
    return ("\n".join(mesh.lines) + "\n").encode("ascii")


def blind_shaft():
    mesh = Module("VIS005BlindShaft", concrete_bottom=0)
    box, tube = mesh.box, mesh.tube
    # The concrete returns 3 mm into a narrow pour joint at the repeat boundary.
    box(-1.2,1.2,0,3,-.135,-.019,"concrete")
    box(-1.2,1.2,.004,2.996,-.019,-.016,"concrete")
    # Continuous services match the landing module's ends at both sides of the shaft.
    box(.745,.851,0,3,-.016,.003,"iron")
    box(.784,.812,0,3,.003,.039,"iron")
    box(.788,.808,0,3,.039,.044,"bright")
    for x, radius in ((-.989,.014),(-.940,.011),(-.9,.008)):
        tube((x,0,.004),(x,3,.004),radius,"rubber")
    for y in (.70,2.22):
        box(-1.010,-.874,y-.010,y+.010,-.013,.022,"iron")
        box(.718,.875,y-.024,y+.024,-.014,.012,"oxide")
    # Through one vision panel, the galvanized tube offsets around a mounting plate.
    x = -.229
    tube((x,0,.002),(x,1.090,.002),.014,"bright")
    tube((x,1.086,.002),(x-.049,1.171,.002),.014,"bright")
    tube((x-.049,1.167,.002),(x-.049,1.398,.002),.014,"bright")
    tube((x-.049,1.394,.002),(x,1.479,.002),.014,"bright")
    tube((x,1.475,.002),(x,3,.002),.014,"bright")
    box(-.249,-.166,1.202,1.347,-.014,.003,"oxide")
    tube((-.206,1.271,.003),(-.206,1.271,.013),.011,"iron",6)
    for y in (.405,2.027):
        box(x-.044,x+.044,y-.014,y+.014,-.014,.020,"iron")
        tube((x+.031,y,.019),(x+.031,y,.027),.007,"bright",6)
    tube((x,2.306,.002),(x,2.342,.002),.018,"iron")
    # A narrower steel channel and spaced anchors pass the other vision panel.
    box(.205,.253,0,3,.001,.029,"iron")
    box(.202,.214,0,3,.029,.038,"bright")
    for y in (.918,2.517):
        box(.158,.299,y-.053,y+.053,-.015,.000,"oxide")
        box(.182,.277,y-.015,y+.015,.000,.033,"iron")
        for bx in (.171,.286):
            tube((bx,y,-.001),(bx,y,.011),.010,"bright",6)
    return ("\n".join(mesh.lines) + "\n").encode("ascii")


def save(path, contents):
    if not path.exists() or path.read_bytes() != contents:
        path.write_bytes(contents)


if __name__ == "__main__":
    buffer = BytesIO()
    texture().save(buffer, format="PNG", optimize=True)
    save(TEXTURE, buffer.getvalue())
    save(MODEL, shaft())
    save(BLIND_MODEL, blind_shaft())
