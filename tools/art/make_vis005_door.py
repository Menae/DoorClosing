"""Generate the shared lift-door leaf in metres. Requires Python 3 only."""

import math
from pathlib import Path


OUT = Path(__file__).resolve().parents[2] / "Assets/Models/VIS005DoorLeaf.obj"
HALF_WIDTH = 0.225
HALF_HEIGHT = 1.05
WINDOW_Y = 0.41
GLASS_W = 0.11
GLASS_H = 0.74
CORNER_SEGMENTS = 5


def outline(half_width, half_height, radius, centre_y, z):
    """Counter-clockwise viewed from +Z; straight runs join the four arcs."""
    points = []
    for corner, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        cx = sx * (half_width - radius)
        cy = centre_y + sy * (half_height - radius)
        for step in range(CORNER_SEGMENTS + 1):
            angle = (corner + step / CORNER_SEGMENTS) * math.pi / 2
            points.append((cx + radius * math.cos(angle), cy + radius * math.sin(angle), z))
    return points


def leaf_outline(inset, z):
    return outline(HALF_WIDTH - inset, HALF_HEIGHT - inset, 0.0018 - inset, 0, z)


def window_outline(flange, z):
    # Constant-radius offset keeps the real glazing and its rebate concentric.
    return outline(GLASS_W / 2 + flange, GLASS_H / 2 + flange,
                   0.0035 + flange, WINDOW_Y, z)


def leaf_uv(p):
    return (0.5 + p[0] / (2 * HALF_WIDTH), 0.5 + p[1] / (2 * HALF_HEIGHT))


def glass_uv(p):
    return (0.5 + p[0] / GLASS_W, 0.5 + (p[1] - WINDOW_Y) / GLASS_H)


class Obj:
    def __init__(self):
        self.lines = ["# VIS-005. Metres. Y up. Front +Z. Origin at centre of door."]
        self.positions = {}
        self.uvs = {}
        self.normals = {}

    def group(self, name):
        self.lines.extend(("", "o " + name, "g " + name))

    def index(self, kind, cache, values):
        # Shared indices along the contours also preserve hard profile edges
        # through the independently indexed face normals.
        key = tuple(0 if abs(n) < 0.00000005 else round(n, 7) for n in values)
        if key not in cache:
            cache[key] = len(cache) + 1
            self.lines.append(kind + " " + " ".join(f"{v:.7f}" for v in key))
        return cache[key]

    def face(self, points, uv, reverse=False):
        if reverse:
            points = list(reversed(points))
        a, b, c = points[:3]
        u = [b[i] - a[i] for i in range(3)]
        v = [c[i] - a[i] for i in range(3)]
        n = [u[1]*v[2] - u[2]*v[1], u[2]*v[0] - u[0]*v[2], u[0]*v[1] - u[1]*v[0]]
        magnitude = math.sqrt(sum(k*k for k in n))
        assert magnitude > 1e-12, "degenerate face"
        normal = self.index("vn", self.normals, [k / magnitude for k in n])
        corners = []
        for p in points:
            vi = self.index("v", self.positions, p)
            ti = self.index("vt", self.uvs, uv(p))
            corners.append(f"{vi}/{ti}/{normal}")
        self.lines.append("f " + " ".join(corners))

    def band(self, outer, inner, reverse=False):
        for i in range(len(outer)):
            j = (i + 1) % len(outer)
            uv = leaf_uv
            if outer[i][:2] == inner[i][:2]:
                # The sheet's cut edges have depth. Give their normal maps a
                # nonzero UV area while keeping the original scale of the grain.
                dx, dy = [outer[j][k] - outer[i][k] for k in (0, 1)]
                if abs(dx) > abs(dy):
                    uv = lambda p: leaf_uv((p[0], p[2], 0))
                else:
                    uv = lambda p: leaf_uv((p[2], p[1], 0))
            self.face([outer[i], outer[j], inner[j], inner[i]], uv, reverse)


def build():
    mesh = Obj()
    mesh.group("DoorSteel")
    # Folded skin, edged on both faces. The rectangular window is cut right
    # through the leaf, including the folded return inside the aperture.
    for side in (1, -1):
        face = leaf_outline(0.00065, side * 0.0121)
        edge = leaf_outline(0, side * 0.01145)
        mesh.band(edge, face, side < 0)
        mesh.band(face, window_outline(0.019, side * 0.0121), side < 0)
    mesh.band(leaf_outline(0, -0.01145), leaf_outline(0, 0.01145))
    mesh.band(window_outline(0.019, 0.0121), window_outline(0.019, -0.0121))

    # The raised lip, the flat of the trim, and the sloping return catch light
    # separately when the camera approaches either side of the landing doors.
    frame = [(0.019, 0.0121), (0.0184, 0.0135), (0.0172, 0.01425),
             (0.0112, 0.01425), (0.0096, 0.0136), (0.0036, 0.0067)]
    gasket = [(0.0036, 0.0067), (0.0020, 0.00725), (0.0006, 0.00655),
              (0, 0.0057), (0, 0)]

    for group, profile in (("WindowFrame", frame), ("WindowGasket", gasket)):
        mesh.group(group)
        for side in (1, -1):
            rings = [window_outline(flange, side * z) for flange, z in profile]
            for outer, inner in zip(rings, rings[1:]):
                mesh.band(outer, inner, side < 0)

    mesh.group("WiredGlass")
    contour = window_outline(0, 0)
    center = (0, WINDOW_Y, 0)
    for i, p in enumerate(contour):
        mesh.face([center, p, contour[(i + 1) % len(contour)]], glass_uv)
    return "\n".join(mesh.lines) + "\n"


if __name__ == "__main__":
    with OUT.open("w", encoding="ascii", newline="\n") as handle:
        handle.write(build())
