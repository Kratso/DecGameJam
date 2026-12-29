"""Fitted shells. Front ornaments follow the same cross-sections as the garment."""

from itertools import pairwise

from forms import BRASS, CREAM, V, Y, Z, clamp, cos, lerp, pi, rot, sin, tau, tint

PROFILE = [
    (0.745, 0.185, 0.151),
    (0.755, 0.211, 0.167),
    (0.78, 0.215, 0.171),
    (0.88, 0.205, 0.168),
    (0.965, 0.198, 0.162),
    (1.08, 0.194, 0.163),
    (1.17, 0.196, 0.163),
    (1.207, 0.185, 0.154),
    (1.236, 0.15, 0.13),
    (1.26, 0.083, 0.086),
]


def section(z):
    for (a, x, y), (b, u, v) in pairwise(PROFILE):
        if z <= b:
            t = clamp((z - a) / (b - a))
            return lerp(x, u, t), lerp(y, v, t)
    return PROFILE[-1][1:]


class Tailor:
    def __init__(self, k, spine):
        self.k = k
        self.spine = spine
        self.o = k.axis((0, 0, 0))

    def front(self, x, z, e=0.004):
        a, b = section(z)
        y = b * max(0, 1 - abs(x / a) ** 2.32) ** 0.43
        return self.o + V((x, -y - e, z))

    def panel(self, points, color, e=0.01, thick=0.008, tile=1):
        # Convex fabric panels, with a tucked rim, curved to the body.
        k = self.k
        if sum(a[0] * b[1] - a[1] * b[0] for a, b in zip(points, points[1:] + points[:1])) < 0:
            points = points[::-1]
        cx = sum(x for x, z in points) / len(points)
        cz = sum(z for x, z in points) / len(points)
        border = []
        for a, b in zip(points, points[1:] + points[:1]):
            n = max(1, int((abs(a[1] - b[1]) + abs(a[0] - b[0])) * k.q(37, 20, 13, 9)))
            for i in range(n):
                border.append((lerp(a[0], b[0], i / n), lerp(a[1], b[1], i / n)))
        rings = []
        for f, d in (
            (0, -0.004),
            (1, -0.005),
            (1, e),
            (0.92, e + thick),
            (0.51, e + thick),
            (0, e + thick),
        ):
            if f == 0.51 and k.level > 1:
                continue
            rings.append(
                [
                    self.front(lerp(cx, x, f), lerp(cz, z, f), d)
                    for x, z in (border if f else border[:1])
                ]
            )
        k.rings(rings, color, tile)

    def stripe(self, z, half, color, slope=None, tile=1, e=0.004):
        k = self.k
        count = k.q(56, 24, 16, 12)
        rings = []
        samples = [(-half, -0.003), (-half, e)]
        if half > 0.023:
            samples.extend([(-half * 0.72, e), (0, e), (half * 0.72, e)])
        samples.extend([(half, e), (half, -0.003)])
        for dz, offset in samples:
            ring = []
            for i in range(count):
                t = tau * i / count
                h = z + dz + (slope(t) if slope else 0)
                a, b = section(h)
                x, y = -sin(t), cos(t)
                ring.append(
                    self.o
                    + V(
                        (
                            (a + offset) * x * (abs(x) + 1e-8) ** (-0.14),
                            (b + offset) * y * (abs(y) + 1e-8) ** (-0.14),
                            h,
                        )
                    )
                )
            rings.append(ring)
        k.rings(rings, color, tile, closed=True, shade=False)

    def buttons(self, count, top, interval, color=BRASS, x=0, e=0.008):
        for i in range(count):
            self.k.pin(self.front(x, top - i * interval, e), 0.0165, color=color)

    def bow(self, color):
        k = self.k
        p = self.front(0, 1.187, 0.028)
        for s in (-1, 1):
            k.oval(
                p + V((s * 0.039, 0, 0)),
                (0.038, 0.019, 0.032),
                color,
                n=12,
                power=0.67,
                r=rot(y=-s * 0.12),
                tile=1,
            )
        k.oval(p - Y * 0.014, (0.024, 0.019, 0.023), tint(color, 1.14), n=11, power=0.8, tile=1)

    def collar(self, c, style="round"):
        k = self.k
        k.band(self.o + Z * 1.25, (0.112, 0.105, 0.024), c, n=18, tile=4, edge=0.46)
        for s in (-1, 1):
            if style == "round":
                p = self.front(0.058 * s, 1.214, 0.007)
                k.oval(
                    p,
                    (0.062, 0.018, 0.045),
                    c,
                    n=14,
                    r=rot(x=-0.41, y=s * 0.16, z=s * 0.21),
                    tile=1,
                )
            else:
                self.panel(
                    [
                        (s * x, z)
                        for x, z in [(0, 1.217), (0.073, 1.246), (0.115, 1.211), (0.056, 1.158)]
                    ],
                    c,
                    e=0.029,
                )

    def belt(self):
        k = self.k
        self.stripe(0.89, 0.026, k.trim, e=0.009, tile=6)
        center = self.front(0, 0.89, 0.018)
        k.band(center, (0.043, 0.036, 0.011), BRASS, n=14, power=0.41, r=rot(x=pi / 2), gloss=0.74)
        k.band(center - Y * 0.012, (0.028, 0.02, 0.004), k.trim, n=12, power=0.48, r=rot(x=pi / 2))

    def tracksuit(self):
        k = self.k
        if k.name == "Bruno":
            for j, c in enumerate((CREAM, k.trim, CREAM)):
                self.stripe(1.047 + 0.03 * j, 0.015, c)
        if k.name == "Dani":

            def chevron(t):
                return 0.13 * abs(sin(t))

            self.stripe(0.979, 0.024, CREAM, chevron)
            k.band(
                self.front(0.109, 0.834, 0.013),
                (0.045, 0.054, 0.022),
                "263e46",
                n=14,
                r=rot(x=pi / 2, z=0.33),
                power=0.43,
            )
            for x in (0.094, 0.125):
                for z in (0.816, 0.849):
                    k.oval(self.front(x, z, 0.035), (0.008, 0.006, 0.008), CREAM, n=7)
        k.band(self.o + Z * 1.256, (0.112, 0.108, 0.042), k.top, n=18, tile=4)
        self.stripe(0.775, 0.026, tint(k.trim if k.name == "Dani" else k.top, 0.91), tile=4)
        if k.name == "Bruno":
            for s in (-1, 1):
                k.curl(
                    [
                        self.front(s * x, z, 0.004)
                        for x, z in ((0.069, 0.845), (0.086, 0.861), (0.126, 0.906), (0.143, 0.915))
                    ],
                    0.009,
                    "142f68",
                    n=7,
                    steps=6,
                )
        points = [self.front(0, z, 0.011) for z, _, _ in PROFILE]
        k.sweep(points, 0.009, "fff0c1", n=7, normal=(0, -1, 0), tile=3)
        k.band(
            self.front(0, 1.201, 0.025),
            (0.013, 0.012, 0.032),
            BRASS,
            n=10,
            power=0.5,
            r=rot(x=-0.34),
        )
        k.pin(self.front(0, 1.226, 0.036), 0.012)

    def apron(self):
        k = self.k
        green = k.trim
        self.panel(
            [
                (-0.127, 1.145),
                (0.127, 1.145),
                (0.174, 0.867),
                (0.155, 0.758),
                (-0.155, 0.758),
                (-0.174, 0.867),
            ],
            green,
            0.013,
        )
        self.stripe(0.837, 0.089, green, e=0.013)
        for s in (-1, 1):
            top = self.o + V((s * 0.105, 0, 1.249))
            k.curl(
                [
                    self.front(s * 0.11, 1.12, 0.017),
                    self.front(s * 0.103, 1.234, 0.044),
                    top + V((0, -0.11, 0.039)),
                    top,
                ],
                0.019,
                green,
                n=9,
                normal=(1, 0, 0),
            )
            back = [top, top + V((0, 0.058, 0))]
            for i in range(13):
                z = 1.23 - i * 0.027
                x = s * (0.104 - 0.244 * i / 12)
                v = self.front(x, z, 0.009)
                v.y = 2 * self.o.y - v.y
                back.append(v)
            k.sweep(back, 0.015, green, n=8, normal=(1, 0, 0), depth=1.25)
            k.pin(self.front(s * 0.106, 1.12, 0.026), 0.019)
        self.panel(
            [(-0.095, 0.931), (0.095, 0.931), (0.09, 0.818), (0, 0.793), (-0.09, 0.818)],
            tint(green, 1.19),
            0.03,
        )
        k.oval(self.front(0, 1.044, 0.034), (0.041, 0.024, 0.042), "ff9425", n=14)
        k.oval(
            self.front(0.019, 1.089, 0.041), (0.026, 0.012, 0.012), "98bc46", n=12, r=rot(y=-0.56)
        )
        k.band(self.o + Z * 1.25, (0.107, 0.11, 0.022), tint(k.top, 1.12), n=16, tile=4)

    def tailoring(self):
        k = self.k
        hugo = k.name == "Hugo"
        self.panel(
            [(-0.088, 1.252), (0.088, 1.252), (0.11, 1.202), (0, 0.981), (-0.11, 1.202)],
            CREAM,
            0.018,
        )
        self.collar(CREAM, "point")
        if hugo:
            self.panel(
                [(-0.023, 1.182), (0.023, 1.182), (0.034, 1.065), (0, 1.022), (-0.034, 1.065)],
                k.trim,
                0.037,
            )
            k.oval(self.front(0, 1.191, 0.042), (0.03, 0.018, 0.026), k.trim, n=10, power=0.6)
            for s in (-1, 1):
                for pts in [
                    [(0.087, 1.244), (0.146, 1.166), (0.071, 1.157), (0.025, 1.111)],
                    [(0.111, 1.176), (0.145, 1.129), (0.003, 0.981), (0.046, 1.123)],
                ]:
                    self.panel([(x * s, z) for x, z in pts], tint(k.top, 1.09), 0.034)
                self.panel(
                    [
                        (x * s, z)
                        for x, z in [(0.072, 0.882), (0.153, 0.883), (0.151, 0.85), (0.074, 0.847)]
                    ],
                    k.top,
                    0.009,
                )
            self.buttons(2, 0.961, 0.113, "834021")
            self.panel([(0.074, 1.053), (0.103, 1.088), (0.14, 1.059)], CREAM, 0.017)
        else:
            self.bow(k.trim)
            self.buttons(2, 1.113, 0.065, e=0.027)
            self.buttons(3, 0.946, 0.078)
            self.panel([(0.077, 1.057), (0.107, 1.093), (0.146, 1.064)], CREAM, 0.011)


def dress(k, spine):
    name = k.name
    t = Tailor(k, spine)
    k.slot("Garment • " + name, spine)

    def cloth(p, u, v):
        if name == "Dani" and p.z < 0.98 + 0.13 * abs(sin(tau * u)):
            return k.trim
        return k.top

    rows = PROFILE
    if name == "Dani":
        rows = sorted(
            PROFILE + [(z, *section(z)) for z in (0.99, 1.0, 1.02, 1.04, 1.06, 1.1, 1.115)]
        )
    k.form(t.o, rows, cloth, n=24, power=0.86, tile=1, smooth=True)
    k.slot("Closures • " + name, spine)
    if name == "Alba":
        t.collar(CREAM)
        t.bow(k.trim)
        t.buttons(3, 1.083, 0.112)
    elif name in ("Bruno", "Dani"):
        t.tracksuit()
    elif name in ("Hugo", "Paco"):
        t.tailoring()
    elif name == "Ines":
        t.apron()
    elif name == "Iris":
        for j, c in enumerate(("ffa537", "fa548e")):
            t.stripe(0.963 + j * 0.062, 0.023, c, lambda a: -0.105 * sin(a))
        t.stripe(0.779, 0.028, k.trim, tile=4)
        k.band(t.o + Z * 1.253, (0.108, 0.104, 0.028), k.trim, n=18, tile=4)
    elif name in ("Lena", "Rosa"):
        if name == "Lena":
            for s in (-1, 1):
                t.panel(
                    [(s * x, z) for x, z in ((0.082, 1.25), (0.127, 1.159), (0.008, 1.074))],
                    CREAM,
                    0.013,
                )
            t.buttons(2, 1.019, 0.201)
        else:
            t.collar(CREAM)
            t.buttons(3, 1.14, 0.085)
        t.belt()
    elif name == "Leo":
        t.collar(CREAM, "point")
        t.stripe(1.007, 0.03, k.trim)
        t.stripe(0.911, 0.03, "f97662")
        t.buttons(2, 1.18, 0.056)
    elif name == "Nico":
        k.band(t.o + Z * 1.248, (0.113, 0.104, 0.027), k.top, n=18, tile=4)
        k.torus(t.o + Z * 1.251, (0.113, 0.104), 0.006, CREAM)
        t.stripe(0.776, 0.026, k.top, tile=4)
        t.stripe(0.777, 0.006, CREAM, e=0.007)
        t.buttons(4, 1.19, 0.103)
        k.star(t.front(0.101, 1.127, 0.0003), 0.055, k.trim, r=rot(z=0.4))
        k.star(k.axis((0, 0.162, 1.036)), 0.107, k.trim, r=rot(z=pi))
        for s in (-1, 1):
            t.panel(
                [
                    (s * x, z)
                    for x, z in ((0.079, 0.867), (0.134, 0.946), (0.148, 0.938), (0.095, 0.853))
                ],
                CREAM,
            )
    elif name == "Violeta":
        k.band(t.o + Z * 1.243, (0.118, 0.11, 0.022), CREAM, n=18)
        for i in range(-2, 3):
            p = t.front(i * 0.057, 1.19 + 0.008 * abs(i), 0.006)
            k.oval(p, (0.046, 0.023, 0.045), CREAM, n=12, r=rot(z=i * 0.24))
        t.buttons(4, 1.099, 0.089, CREAM)
        k.petal(t.front(0.097, 1.106, 0.02), 0.043, r=rot(z=0.28))
        t.stripe(0.776, 0.025, tint(k.top, 0.93), tile=4)
