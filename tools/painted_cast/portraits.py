"""Modular carved hair, hats, jewellery and eyewear."""

from forms import BRASS, CREAM, V, Y, Z, clamp, cos, pi, rot, sin, tau, tint


def hairstyle(k, hat=None):
    # A shorter crown for deep hats. Colour, visible fringe and face stay tied
    # to the wearer, so covered curls never pierce a cap.
    name = k.name if not hat or k.name in ("Alba", "Leo", "Paco") else "Leo"
    h = k.hair
    p = k.axis
    k.slot("Hair • " + name, "Head")

    def edge(v, t, j):
        # Higher fringe in front, lower nape, room for the ears.
        v.z += (0.10 * (-cos(t)) - 0.019) * clamp((1.71 - v.z) / 0.15)
        return v

    k.form(
        p((0, -0.013, 0)),
        [
            (1.56, 0.208, 0.188),
            (1.57, 0.23, 0.213),
            (1.614, 0.233, 0.216),
            (1.676, 0.213, 0.197),
            (1.725, 0.168, 0.161),
            (1.751, 0.117, 0.112),
            (1.765, 0.064, 0.067),
            (1.77, 0),
        ],
        h,
        n=24,
        power=0.8,
        warp=edge,
        smooth=True,
    )

    def lock(coords, radii, c=h, width=0.74):
        k.curl([p(q) for q in coords], radii, c, steps=10, n=10, depth=width)

    def wave(mirror=1):
        for s in (-1, 1):
            k.oval(p((s * 0.201, -0.046, 1.58)), (0.039, 0.112, 0.101), h, n=13, r=rot(x=0.36))
        for i in range(2 if k.level <= 2 else 1):
            j = i * 0.041
            lock(
                [
                    (mirror * 0.13, -0.11, 1.69 + j * 0.45),
                    (mirror * 0.044, -0.23, 1.724 + j),
                    (-mirror * 0.097, -0.268, 1.552 + j),
                    (-mirror * 0.208, -0.111, 1.571 + j),
                ],
                (0.019, 0.102, 0.056, 0.003),
                tint(h, 1.03 - i * 0.11),
            )
        lock(
            [
                (0.068 * mirror, -0.156, 1.706),
                (0.175 * mirror, -0.182, 1.713),
                (0.208 * mirror, -0.12, 1.598),
                (0.225 * mirror, -0.047, 1.525),
            ],
            (0.025, 0.07, 0.057, 0.003),
        )

    if name == "Alba":
        k.oval(p((0, 0.074, 1.525)), (0.241, 0.154, 0.181), h, n=20, power=0.72)
        for s in (-1, 1):
            lock(
                [
                    (s * 0.14, -0.024, 1.701),
                    (s * 0.227, -0.06, 1.599),
                    (s * 0.243, -0.075, 1.403),
                    (s * 0.171, -0.113, 1.36),
                ],
                (0.045, 0.081, 0.099, 0.016),
                width=1.69,
            )
        lock(
            [
                (0.156, -0.104, 1.653),
                (0.036, -0.236, 1.662),
                (-0.098, -0.237, 1.553),
                (-0.214, -0.1, 1.536),
            ],
            (0.016, 0.086, 0.049, 0.004),
        )
    elif name in ("Bruno", "Dani", "Hugo", "Violeta", "Rosa", "Iris"):
        wave(-1 if name in ("Rosa", "Dani") else 1)
        if name in ("Bruno", "Dani"):
            for i in range(2):
                j = i * 0.073
                lock(
                    [
                        (-0.135, -0.105 + j, 1.663),
                        (-0.105, -0.188 + j, 1.798),
                        (0.147, -0.137 + j, 1.716),
                        (0.149, -0.072 + j, 1.819 - j * 0.72),
                    ],
                    (0.051, 0.107, 0.123, 0.007),
                    tint(h, 1.06 - i * 0.08),
                    1.2,
                )
        elif name == "Violeta":
            k.oval(p((0, 0.058, 1.774)), (0.126, 0.123, 0.098), h, n=18)
            for i in (-1, 1):
                k.oval(
                    p((i * 0.052, 0.045, 1.774)),
                    (0.067, 0.115, 0.093),
                    tint(h, 1 + i * 0.04),
                    n=14,
                    r=rot(x=0.32, y=i * 0.33),
                )
            k.torus(p((0, 0.067, 1.734)), (0.116, 0.118), 0.013, k.trim)
        elif name == "Rosa":
            k.oval(p((-0.125, 0.157, 1.43)), (0.121, 0.112, 0.111), h, n=17)
            k.oval(p((-0.17, 0.139, 1.448)), (0.09, 0.121, 0.094), tint(h, 1.08), n=14)
        elif name == "Iris":
            k.oval(p((-0.089, 0.117, 1.728)), (0.078, 0.074, 0.071), "fc6997", n=14)
            lock(
                [
                    (-0.074, 0.12, 1.737),
                    (-0.32, 0.118, 1.91),
                    (-0.325, 0.13, 1.429),
                    (-0.441, 0.125, 1.515),
                ],
                (0.048, 0.159, 0.087, 0.005),
            )
    elif name in ("Nico", "Ines"):
        # Stagger the curls around the head to avoid a regular grid.
        for j, (count, z, rad, size) in enumerate(
            [(10, 1.596, 0.198, 0.079), (9, 1.683, 0.169, 0.086), (6, 1.752, 0.105, 0.079)]
        ):
            if k.level >= 3 and j == 1:
                continue
            for i in range(count):
                a = tau * (i + j * 0.5) / count
                pos = p(
                    (
                        sin(a) * rad,
                        cos(a) * rad * 0.98 - 0.013,
                        z - 0.057 * cos(a) + 0.008 * sin(i * 7),
                    )
                )
                if name == "Ines" and j > 0:
                    continue
                k.oval(
                    pos, (size, size, size), tint(h, 0.94 + 0.14 * sin(i * 12 + j)), n=(16, 9, 7, 5)
                )
        if name == "Ines":
            k.oval(p((0, 0.121, 1.53)), (0.242, 0.148, 0.202), h, n=17)
            for i in range(7):
                a = i * 0.47 - 1.41
                k.oval(
                    p((0.196 * sin(a), 0.18 * cos(a) + 0.019, 1.445 + 0.021 * cos(i * 4))),
                    (0.077, 0.077, 0.081),
                    tint(h, 0.97 + 0.1 * sin(i * 14)),
                    n=10,
                )
        else:
            k.oval(p((0, 0, 1.769)), (0.103, 0.098, 0.082), h, n=12)
    elif name == "Lena":
        k.oval(p((0, 0.126, 1.487)), (0.251, 0.138, 0.18), h, n=19, power=0.8)
        wave()
        for s in (-1, 1):
            for i in range(2):
                lock(
                    [
                        (s * 0.193, 0.072 * i, 1.659),
                        (s * 0.295, -0.115 + 0.118 * i, 1.507),
                        (s * 0.146, -0.099 + 0.13 * i, 1.385),
                        (s * 0.332, -0.043 + 0.119 * i, 1.386),
                    ],
                    (0.046, 0.093, 0.122, 0.009),
                    tint(h, 0.93 + i * 0.09),
                    1.16,
                )
    elif name == "Leo":
        for s in (-1, 1):
            k.oval(p((s * 0.206, -0.071, 1.564)), (0.033, 0.07, 0.074), h, n=12)
        for i in range(4):
            x = -0.125 + i * 0.073
            z = 1.557 + 0.014 * (i % 2)
            y = -0.19 + 0.078 * abs(x / 0.16) ** 2
            lock(
                [
                    (x + 0.026, y + 0.065, 1.671),
                    (x + 0.033, y + 0.026, 1.634),
                    (x - 0.012, y - 0.022, 1.59),
                    (x - 0.039, y + 0.017, z),
                ],
                (0.023, 0.055, 0.041, 0.002),
            )
    elif name == "Paco":
        for s in (-1, 1):
            k.oval(p((s * 0.197, -0.012, 1.574)), (0.052, 0.13, 0.099), h, n=13, r=rot(x=0.42))
    accessories(k, hat)


def accessories(k, hat):
    name = hat or k.name
    p = k.axis
    k.slot("Headwear • " + name, "Head")
    if name == "Alba":
        warm = "eeb869"
        k.band(p((0, -0.009, 1.649)), (0.327, 0.30, 0.021), warm, n=36, edge=0.69, tile=5)
        k.torus(p((0, -0.009, 1.648)), (0.312, 0.289), 0.012, "f8ce81", n=32)
        k.form(
            p((0, -0.009, 0)),
            [
                (1.644, 0.25, 0.23),
                (1.71, 0.245, 0.228),
                (1.789, 0.237, 0.216),
                (1.809, 0.226, 0.206),
                (1.814, 0.207, 0.19),
            ],
            warm,
            n=32,
            tile=5,
            smooth=True,
        )
        k.band(p((0, -0.009, 1.704)), (0.251, 0.234, 0.032), k.trim, n=32, tile=6)
        k.petal(p((0.149, -0.207, 1.708)), 0.055, r=rot(z=0.57))
    elif name == "Leo":
        c = k.trim
        k.oval(p((0, -0.137, 1.655)), (0.258, 0.206, 0.025), c, n=24, r=rot(x=0.12), power=0.72)
        k.form(
            p((0, 0, 0)),
            [
                (1.637, 0.241, 0.237),
                (1.669, 0.251, 0.239),
                (1.744, 0.225, 0.208),
                (1.788, 0.166, 0.155),
                (1.824, 0.092, 0.075),
                (1.829, 0),
            ],
            c,
            n=28,
            smooth=True,
        )
        k.oval(p((0, -0.194, 1.73)), (0.152, 0.042, 0.094), CREAM, n=17, r=rot(x=-0.52))
        k.oval(p((0, -0.239, 1.723)), (0.061, 0.014, 0.061), c, n=14, r=rot(x=-0.45))
        k.star(p((0, -0.252, 1.722)), 0.046, BRASS, r=rot(x=-0.45))
        k.oval(p((0, 0, 1.829)), (0.024, 0.024, 0.014), c, n=10)
    elif name == "Paco":
        k.oval(p((0, -0.136, 1.638)), (0.218, 0.16, 0.022), "ae6834", n=20, r=rot(x=0.09))
        k.band(p((0, -0.015, 1.646)), (0.239, 0.223, 0.026), "a96b35", n=22, tile=6)
        k.oval(
            p((0, -0.021, 1.709)), (0.267, 0.265, 0.112), "dd9850", n=26, power=0.86, r=rot(x=0.101)
        )
        k.oval(p((0, 0, 1.816)), (0.023, 0.023, 0.013), "bb7738", n=10)
    elif name == "Ines":
        c = "eb4436"
        k.oval(p((0, 0.001, 1.685)), (0.249, 0.238, 0.128), c, n=24)
        k.torus(p((0, -0.01, 1.651)), (0.242, 0.226), 0.021, c, n=26, r=rot(x=-0.02))
        for s in (-1, 1):
            k.oval(p((s * 0.063, -0.16, 1.795)), (0.04, 0.04, 0.097), c, n=12, r=rot(y=s * 0.91))
        k.oval(p((0, -0.164, 1.769)), (0.044, 0.045, 0.045), c, n=11)
        if k.level <= 2:
            for j in range(2):
                for i in range(11):
                    a = tau * (i + j * 0.47) / 11
                    b = 0.11 + 0.52 * j
                    point = p(
                        (0.249 * sin(a) * cos(b), 0.238 * cos(a) * cos(b), 1.685 + 0.128 * sin(b))
                    )
                    k.oval(point, (0.012, 0.012, 0.012), CREAM, n=(9, 6, 5, 5))
    elif name == "Iris":
        k.band(p((0, -0.023, 1.606)), (0.25, 0.252, 0.029), "f65288", n=26, r=rot(x=0.072), tile=6)
        k.star(p((0.11, -0.251, 1.59)), 0.027, BRASS, r=rot(z=0.4))
    elif name == "Lena":
        for i in range(2):
            k.oval(
                p((0.177 + i * 0.021, -0.177 + i * 0.013, 1.686 - i * 0.035)),
                (0.043, 0.024, 0.018),
                "f36479",
                n=10,
                r=rot(y=-0.42, z=0.44),
            )
    elif name == "Dani":
        c = "077e83"
        for s in (-1, 1):
            for x, radius, width, col in (
                (0.241, 0.105, 0.035, c),
                (0.284, 0.097, 0.022, CREAM),
                (0.308, 0.072, 0.012, c),
                (0.322, 0.035, 0.01, BRASS),
            ):
                k.band(
                    p((s * x, -0.012, 1.487)),
                    (radius, radius, width),
                    col,
                    n=18,
                    r=rot(y=pi / 2),
                    edge=0.65,
                )
        arc = [
            p((0.257 * cos(pi * i / 20), 0.034, 1.5 + 0.329 * sin(pi * i / 20))) for i in range(21)
        ]
        k.sweep(arc, 0.026, CREAM, n=10, depth=1.37)
        k.sweep([v + V((0, -0.029, 0)) for v in arc], 0.012, c, n=7)
    name = k.name
    if name in ("Bruno", "Hugo", "Rosa", "Violeta"):
        glasses(k)
    if name in ("Bruno", "Hugo", "Paco"):
        whiskers(k)
    if name in ("Rosa", "Ines"):
        k.slot("Hoops", "Head")
        for s in (-1, 1):
            k.oval(p((s * 0.213, -0.056, 1.431)), (0.022, 0.02, 0.02), BRASS, n=10)
            k.torus(p((s * 0.216, -0.056, 1.39)), (0.033, 0.04), 0.009, BRASS, 16, r=rot(x=pi / 2))


def glasses(k):
    k.slot("Eyewear", "Head")
    p = k.axis
    clear = k.name in ("Hugo", "Violeta")
    cat = k.name == "Rosa"
    colour = BRASS if clear else CREAM if cat else "241d20"
    for s in (-1, 1):
        m = rot(z=0.205 * s)
        a = p((s * 0.087, -0.226, 1.509))
        if clear:
            k.torus(a, (0.069, 0.069), 0.0085, colour, n=24, r=m @ rot(x=pi / 2))
        else:

            def tip(v, t, j, s=s):
                if cat:
                    v.y += 0.028 * (v.x / 0.094) ** 2 + 0.008 * s * v.x / 0.094
                    v.x *= 1 + v.y * 2
                return v

            k.oval(
                a,
                (0.088, 0.063, 0.021),
                colour,
                n=19,
                r=m @ rot(x=pi / 2),
                power=0.63,
                warp=tip,
                gloss=0.51,
            )
            k.oval(
                a - m @ Y * 0.013,
                (0.072, 0.049, 0.014),
                "252433",
                n=17,
                r=m @ rot(x=pi / 2),
                power=0.71,
                warp=tip,
                gloss=0.60,
            )
        k.sweep(
            [
                p((s * 0.155, -0.214, 1.514)),
                p((s * 0.19, -0.181, 1.511)),
                p((s * 0.224, -0.105, 1.519)),
                p((s * 0.222, -0.009, 1.509)),
            ],
            0.008 if clear else 0.012,
            colour,
            n=7,
            normal=Z,
        )
        k.pin(p((s * 0.175, -0.209, 1.506)), 0.009)
    k.curl(
        [
            p(t)
            for t in (
                (-0.023, -0.235, 1.496),
                (-0.012, -0.24, 1.516),
                (0.012, -0.24, 1.516),
                (0.023, -0.235, 1.496),
            )
        ],
        0.008 if clear else 0.013,
        colour,
        n=7,
        steps=6,
    )


def whiskers(k):
    k.slot("Whiskers", "Head")
    beard = k.name == "Hugo"
    c = k.hair if k.name != "Paco" else "603626"
    for s in (-1, 1):
        k.curl(
            [
                k.axis((x * s, y, z))
                for x, y, z in (
                    (0, -0.211, 1.43),
                    (0.026, -0.24, 1.432),
                    (0.084, -0.217, 1.375),
                    (0.127, -0.183, 1.445),
                )
            ],
            (0.011, 0.037, 0.03, 0.002),
            c,
            n=10,
            steps=12,
            depth=0.68,
        )
    if beard:
        k.oval(k.axis((0, -0.07, 1.37)), (0.192, 0.135, 0.087), c, n=22, power=0.8)
        for i in range(-3, 4):
            q = i / 3
            k.oval(
                k.axis((0.165 * q, -0.159 + 0.085 * q * q, 1.347 + 0.061 * q * q)),
                (0.066, 0.055, 0.056),
                tint(c, 1 + 0.07 * cos(i * 4)),
                n=12,
            )
        for s in (-1, 1):
            k.oval(k.axis((s * 0.186, -0.073, 1.44)), (0.036, 0.054, 0.087), c, n=12)
