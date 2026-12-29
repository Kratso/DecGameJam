"""Small surfaces of revolution, shaped sections and variable-radius sweeps.

Coordinates are metres, Z up, -Y forward. The same sections drive the master and
three independently tessellated game meshes. UV seams stay on the back of parts.
"""

from functools import lru_cache
from itertools import pairwise
from math import copysign, cos, pi, sin, tau

import bpy
import numpy as np
from mathutils import Euler, Matrix
from mathutils import Vector as V

I = Matrix.Identity(3)
X, Y, Z = (V(a) for a in ((1, 0, 0), (0, 1, 0), (0, 0, 1)))
BRASS = "f7b740"
CREAM = "fff2d6"
INK = "321e1c"
EYE = "211818"


def rot(x=0, y=0, z=0):
    return Euler((x, y, z)).to_matrix()


def unit(v):
    return V(v).normalized()


def curve(x, p):
    return copysign(abs(x) ** p, x)


def clamp(t):
    return min(max(t, 0), 1)


def lerp(a, b, t):
    return a + (b - a) * t


def cubic(a, b, c, d, t):
    s = 1 - t
    return a * s**3 + b * 3 * t * s * s + c * 3 * t * t * s + d * t**3


@lru_cache(None)
def rgb(code):
    return tuple(i / 255 for i in bytes.fromhex(code))


def tint(code, k):
    return tuple(min(1.0, c * k) for c in (rgb(code) if isinstance(code, str) else code))


def mix(a, b, t):
    return tuple(lerp(x, y, clamp(t)) for x, y in zip(tint(a, 1), tint(b, 1)))


def uv(tile, u, v):
    if tile >= 3:
        v = (tile - 3 + 0.095 + 0.81 * v) / 4
    return (
        (tile % 2 if tile < 3 else 1) * 0.5 + 0.012 + 0.476 * u,
        (0.5 if tile >= 2 else 0) + 0.012 + 0.476 * v,
    )


class Surface:
    def __init__(self):
        self.vertices, self.faces, self.coords = [], [], []
        self.paint, self.skin = [], []

    def object(self, name, mat, rig=None):
        data = bpy.data.meshes.new(name)
        data.from_pydata(self.vertices, [], self.faces)
        data.update()
        if data.validate(verbose=True):
            raise ValueError(f"Bad mesh {name}")
        data.polygons.foreach_set("use_smooth", np.ones(len(data.polygons), dtype=bool))
        layer = data.uv_layers.new(name="UVMap")
        layer.uv.foreach_set("vector", np.asarray(self.coords, dtype="f").ravel())
        col = data.color_attributes.new(name="Finish", type="BYTE_COLOR", domain="POINT")
        col.data.foreach_set("color_srgb", np.array(self.paint, dtype="f").ravel())
        data.color_attributes.active_color_index = 0
        data.materials.append(mat)
        obj = bpy.data.objects.new(name, data)
        bpy.context.collection.objects.link(obj)
        if rig:
            groups = {}
            for i, binding in enumerate(self.skin):
                for key, w in binding:
                    assert key in rig.data.bones, key
                    groups.setdefault((key, round(w, 3)), []).append(i)
            for (bone, weight), ids in groups.items():
                group = obj.vertex_groups.get(bone) or obj.vertex_groups.new(name=bone)
                group.add(ids, weight, "REPLACE")
            obj.parent = rig
            obj.modifiers.new("Bind", "ARMATURE").object = rig
        return obj


class Kit:
    def __init__(self, quality, split=False):
        self.level = quality  # 0 master, 1 street, 2 plaza, 3 rooftops
        self.split = split
        self.pieces = {}
        self.slot("Core", "Head")

    def q(self, master, street, plaza, rooftop):
        return (master, street, plaza, rooftop)[self.level]

    def count(self, n):
        if isinstance(n, tuple):
            return self.q(*n)
        return max(4, round(n * self.q(2.1, 1, 0.65, 0.38)))

    def slot(self, title, bone):
        self.title, self.bone = title, bone

    def mesh(self):
        return self.pieces.setdefault(self.title if self.split else "Skin", Surface())

    def build(self, mat, rig, label):
        return [
            s.object(label if not self.split else title, mat, rig)
            for title, s in self.pieces.items()
        ]

    def rings(self, sections, color, tile=0, gloss=None, closed=False, shade=True):
        """Loft a list of CCW rings. A point on either end is a pole."""
        mesh = self.mesh()
        rows = []
        strips = len(sections) - (0 if closed else 1)
        n = max(map(len, sections))
        if gloss is None:
            gloss = 0.76 if color == BRASS else 0.59 if color == EYE else 0.37
        bone = self.bone
        for j, points in enumerate(sections):
            row = []
            for i, p in enumerate(points):
                row.append(len(mesh.vertices))
                mesh.vertices.append(tuple(p))
                col = color(p, i / n, j / strips) if callable(color) else color
                k = (
                    (0.935 + 0.065 * max(0, sin(pi * j / strips)) ** 0.55)
                    if shade and not closed
                    else 1
                )
                mesh.paint.append((*tint(col, k), gloss))
                mesh.skin.append(bone(p) if callable(bone) else ((bone, 1.0),))
            rows.append(row)
        for j in range(strips):
            a, b = rows[j], rows[(j + 1) % len(rows)]
            low, high = j / strips, (j + 1) / strips
            for i in range(n):
                u, w = i / n, (i + 1) / n
                k = (i + 1) % n
                if len(a) == 1:
                    face = (a[0], b[k], b[i])
                    coords = (((u + w) / 2, low), (w, high), (u, high))
                elif len(b) == 1:
                    face = (a[i], a[k], b[0])
                    coords = ((u, low), (w, low), ((u + w) / 2, high))
                else:
                    face = (a[i], a[k], b[k], b[i])
                    coords = ((u, low), (w, low), (w, high), (u, high))
                mesh.faces.append(face)
                mesh.coords.extend(uv(tile, *c) for c in coords)

    def form(
        self,
        center,
        profile,
        color,
        n=16,
        r=I,
        power=1,
        tile=0,
        gloss=None,
        warp=None,
        shade=True,
        smooth=False,
    ):
        """Each section is height, X radius, optional Y radius and X,Y offsets."""
        center = V(center)
        n = self.count(n)
        steps = [
            (
                a[0],
                a[1],
                a[2] if len(a) > 2 else a[1],
                a[3] if len(a) > 3 else 0,
                a[4] if len(a) > 4 else 0,
            )
            for a in profile
        ]
        if smooth and self.level <= 1:
            # Chaikin on sections rounds the lathe without inflating the game meshes.
            for _ in range(2 - self.level):
                new = [steps[0]]
                for a, b in pairwise(steps):
                    for t in (0.25, 0.75):
                        new.append(tuple(lerp(x, y, t) for x, y in zip(a, b)))
                steps = new + [steps[-1]]
        if steps[0][1] > 0:
            a = steps[0]
            steps.insert(0, (a[0], 0, 0, *a[3:]))
        if steps[-1][1] > 0:
            a = steps[-1]
            steps.append((a[0], 0, 0, *a[3:]))
        sections = []
        for j, (z, x, y, dx, dy) in enumerate(steps):
            points = []
            for i in range(n if x else 1):
                t = tau * i / n
                v = V((dx - x * curve(sin(t), power), dy + y * curve(cos(t), power), z))
                if warp:
                    v = warp(v, t, j / (len(steps) - 1))
                points.append(center + r @ v)
            sections.append(points)
        self.rings(sections, color, tile, gloss, shade=shade)

    def oval(self, center, dims, color, n=12, h=None, r=I, power=1, **kw):
        n = self.count(n)
        h = self.count(h) if h else max(4, int(n * 0.56))
        if h % 2:
            h += 1
        x, y, z = dims
        profile = []
        for i in range(h + 1):
            t = pi * (i / h - 0.5)
            f = curve(cos(t), power) if 0 < i < h else 0
            profile.append((z * curve(sin(t), power), x * f, y * f))
        self.form(center, profile, color, n=(n,) * 4, r=r, power=power, **kw)

    def band(self, center, dims, color, n=16, r=I, edge=0.18, power=1, **kw):
        a, b, h = dims
        bevel = edge * min(a, b, h)
        profile = [
            (-h, a - bevel, b - bevel),
            (-h + bevel, a, b),
            (h - bevel, a, b),
            (h, a - bevel, b - bevel),
        ]
        if self.level == 0:
            profile.insert(1, (-h + bevel * 0.29, a - bevel * 0.29, b - bevel * 0.29))
            profile.insert(-1, (h - bevel * 0.29, a - bevel * 0.29, b - bevel * 0.29))
        self.form(center, profile, color, n=n, r=r, power=power, **kw)

    def sweep(
        self, path, radii, color, n=8, normal=(0, -1, 0), loop=False, tile=0, gloss=None, depth=1
    ):
        """Rounded cross section with a stable facing vector for carved locks and trim."""
        path = [V(i) for i in path]
        n = self.count(n)
        sections = []
        for i, p in enumerate(path):
            rad = radii[i] if isinstance(radii, list) else radii
            diff = (path[(i + 1) % len(path)] if i + 1 < len(path) or loop else p) - (
                path[i - 1] if i or loop else p
            )
            tangent = diff.normalized()
            right = tangent.cross(normal).normalized()
            assert right.length > 0.1
            out = right.cross(tangent)
            sections.append(
                [
                    p + rad * (cos(tau * j / n) * out * depth + sin(tau * j / n) * right)
                    for j in range(n)
                ]
                if rad
                else [p]
            )
        if not loop:
            if len(sections[0]) > 1:
                sections.insert(0, [path[0]])
            if len(sections[-1]) > 1:
                sections.append([path[-1]])
        self.rings(sections, color, tile, gloss, closed=loop)

    def curl(self, points, radii, color, steps=9, **kw):
        count = self.count(steps)
        t = [i / count for i in range(count + 1)]
        path = [cubic(*map(V, points), a) for a in t]
        vals = [cubic(*radii, a) for a in t] if isinstance(radii, tuple) else radii
        self.sweep(path, vals, color, **kw)

    def pin(self, p, radius, normal=(0, -1, 0), color=BRASS):
        if self.level == 3 and radius < 0.012:
            return
        axis = Z.rotation_difference(unit(normal)).to_matrix()
        if self.level <= 1:
            self.band(
                p, (radius * 1.07, radius * 1.07, radius * 0.14), "8a4b20", n=10, r=axis, gloss=0.66
            )
        self.oval(
            V(p) + unit(normal) * (0.07 * radius),
            (radius, radius, 0.65 * radius),
            color,
            n=(24, 10, 7, 5),
            h=(12, 6, 4, 4),
            r=axis,
            shade=False,
        )

    def torus(self, p, dims, radius, color, n=18, r=I, **kw):
        segments = self.count(n)
        path = [
            V(p) + r @ V((dims[0] * sin(tau * i / segments), dims[1] * cos(tau * i / segments), 0))
            for i in range(segments)
        ]
        self.sweep(path, radius, color, n=7, normal=r @ Z, loop=True, **kw)

    def star(self, p, size, color, r=I, points=5):
        sections = []
        for d, f in ((0.002, 0), (0.002, 0.9), (0, 1), (-size * 0.15, 0.9), (-size * 0.18, 0)):
            ring = []
            for i in range(2 * points if f else 1):
                a = pi * i / points
                s = size * f * (0.55 if i % 2 else 1)
                ring.append(V(p) + r @ V((-s * sin(a), d, s * cos(a))))
            sections.append(ring)
        self.rings(sections, color, tile=1)

    def petal(self, p, size, count=6, r=I):
        for i in range(count):
            angle = tau * i / count
            m = r @ rot(y=angle)
            self.oval(
                V(p) + m @ (Z * (size * 0.57)),
                (size * 0.29, size * 0.20, size * 0.47),
                CREAM,
                n=(15, 7, 5, 5),
                r=m,
                tile=1,
            )
        self.oval(
            V(p) - r @ (Y * size * 0.18), (size * 0.4, size * 0.25, size * 0.4), "ffb729", n=9, r=r
        )
