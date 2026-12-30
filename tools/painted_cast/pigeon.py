"""One articulated city pigeon. All contact positions use the Paloma01 reference."""

from forms import EYE, Kit, V, clamp, mix, pi, rot

# The sign of X is converted by the FBX importer. The legacy pivot names are
# retained even though the visible winding key is deliberately absent.
HINGE = (0, -0.119, 0.279)
MARKER = (0, -0.162, 0.278)


def bird(level, split):
    k = Kit(level, split)
    k.slot("Pear • body", "Body")

    def body_colour(p, u, v):
        slate = mix("a2aac0", "64738e", (p.y + 0.048) * 5 + (p.z - 0.14) * 3)
        w = clamp((-p.y + 0.019) * 12)
        band = (p.z - 0.177 - 0.02 * p.y) / 0.066
        plum = mix(slate, "8c6ba2", clamp(band * 2.35) * w)
        return mix(plum, "39847f", clamp((band - 0.48) * 2.1) * w)

    k.form(
        (0, 0, 0),
        [
            (0.057, 0, 0, 0, 0.001),
            (0.062, 0.045, 0.054),
            (0.077, 0.071, 0.089, 0, 0.002),
            (0.107, 0.09, 0.116, 0, 0.004),
            (0.136, 0.097, 0.128, 0, 0.003),
            (0.161, 0.097, 0.126, 0, -0.006),
            (0.195, 0.089, 0.111, 0, -0.017),
            (0.22, 0.073, 0.092, 0, -0.032),
            (0.24, 0.056, 0.067, 0, -0.047),
            (0.25, 0.044, 0.049, 0, -0.059),
            (0.256, 0.032, 0.035, 0, -0.064),
            (0.258, 0, 0, 0, -0.068),
        ],
        body_colour,
        n=(64, 36, 22, 14),
        smooth=True,
    )

    k.slot("Swivel • crown", "Head")

    def slate(p, u, v):
        return mix("414c65", "67738e", (p.z - 0.24) * 9.0)

    k.form(
        (0, -0.071, 0),
        [
            (0.239, 0),
            (0.241, 0.032),
            (0.245, 0.043),
            (0.254, 0.052),
            (0.267, 0.058),
            (0.285, 0.061),
            (0.301, 0.061),
            (0.32, 0.055),
            (0.334, 0.044),
            (0.344, 0.028),
            (0.349, 0.013),
            (0.35, 0),
        ],
        slate,
        n=(64, 36, 24, 16),
        smooth=True,
    )
    for s in (-1, 1):
        m = rot(z=s * 0.98)
        eye = V((0, -0.071, 0.299)) + m @ V((0, -0.0597, 0))
        if level < 3:
            k.oval(eye, (0.0105, 0.003, 0.0105), "3d3944", n=14, r=m)
        k.oval(
            eye + m @ V((0, -0.0017, 0)), (0.00875, 0.0065, 0.00875), EYE, n=16, r=m, shade=False
        )
        if level < 2:
            k.oval(
                eye + m @ V((-0.0023, -0.0079, 0.0031)),
                (0.0014, 0.0005, 0.0014),
                "fff8df",
                n=7,
                r=m,
                gloss=0.51,
            )
    k.slot("Cere • upper beak", "Head")

    # Both closed halves have an inner face. The small inset below the cere
    # conceals the joint without exposing any accessories from the outside.
    def upper(p, t, j):
        p.y = max(-0.001, p.y) - 0.003 * j * j
        return p

    bill_axis = rot(x=pi / 2)
    k.form(
        HINGE,
        [
            (0, 0.018, 0.018),
            (0.012, 0.017, 0.017),
            (0.026, 0.013, 0.012),
            (0.038, 0.006, 0.007),
            (0.043, 0.002, 0.003),
            (0.044, 0),
        ],
        "423934",
        n=20,
        r=bill_axis,
        warp=upper,
        power=0.85,
    )
    k.oval((0, -0.133, 0.297), (0.017, 0.010, 0.008), "ffebce", n=16, power=0.82, r=rot(x=0.27))
    k.slot("Hinge • lower beak", "BeakLower")

    def jaw(p, t, j):
        p.y = min(-0.0017, p.y - 0.002) - 0.003 * j * j
        return p

    k.form(
        HINGE,
        [
            (0, 0.016, 0.009),
            (0.014, 0.015, 0.009),
            (0.026, 0.010, 0.007),
            (0.037, 0.005, 0.004),
            (0.041, 0.0015, 0.0015),
        ],
        "302b2f",
        n=18,
        r=bill_axis,
        warp=jaw,
    )

    for s, side in ((1, "Left"), (-1, "Right")):
        k.slot("Paddle • " + side, "Wing" + side)
        wing_axis = rot(x=-2.24)

        def taper(p, t, j, s=s):
            # Follow the rounded hull under the hinge and draw the tip in.
            p.x += s * (0.009 - 0.024 * ((p.z + 0.004) / 0.117) ** 2)
            return p

        def paint(p, u, v):
            # Stripes follow the wing sections, so both sides read in flight.
            i = round(v * 15)
            return "2f3c5a" if 6 <= i <= 7 or 10 <= i <= 11 else mix("a9b0c7", "929eb7", v)

        profile = [
            (-0.113, 0),
            (-0.109, 0.011, 0.021),
            (-0.098, 0.018, 0.036),
            (-0.081, 0.022, 0.049),
            (-0.050, 0.024, 0.056),
            (-0.028, 0.024, 0.057),
            (-0.027, 0.024, 0.057),
            (-0.003, 0.023, 0.056),
            (-0.002, 0.023, 0.056),
            (0.025, 0.021, 0.051),
            (0.026, 0.021, 0.051),
            (0.048, 0.019, 0.045),
            (0.049, 0.019, 0.045),
            (0.078, 0.016, 0.035),
            (0.102, 0.009, 0.019),
            (0.108, 0),
        ]
        k.form(
            (s * 0.083, 0.018, 0.146),
            profile,
            paint,
            n=(42, 20, 14, 9),
            r=wing_axis,
            warp=taper,
            shade=False,
        )
        k.band(
            (s * 0.087, -0.059, 0.185),
            (0.0095, 0.0095, 0.011),
            "995f27",
            n=10,
            r=rot(y=s * pi / 2),
            gloss=0.66,
        )
        k.pin((s * 0.097, -0.059, 0.185), 0.013, (s * 0.96, -0.24, 0.2))
        k.slot("Foot • " + side, "Leg" + side)
        x = s * 0.0346
        k.band((x, -0.0015, 0.055), (0.014, 0.014, 0.028), "c46754", n=16)
        k.form(
            (x, -0.011, 0),
            [
                (0, 0.024, 0.031),
                (0.001, 0.028, 0.036),
                (0.009, 0.03, 0.038),
                (0.019, 0.029, 0.036),
                (0.026, 0.025, 0.031),
                (0.031, 0.017, 0.022),
                (0.032, 0),
            ],
            "d66c59",
            n=16,
            power=0.8,
        )
        for i in (-1, 0, 1):
            k.oval(
                (x + i * 0.017, -0.036 + 0.003 * abs(i), 0.014),
                (0.0138, 0.024, 0.014),
                "df7863",
                n=12,
                power=0.78,
                r=rot(z=i * 0.15),
            )

    k.slot("Rounded fan", "Tail")
    k.form(
        (0, 0.081, 0.13),
        [
            (-0.036, 0.025, 0.014),
            (-0.012, 0.037, 0.019),
            (0.035, 0.045, 0.018),
            (0.079, 0.050, 0.016),
            (0.10, 0.049, 0.015),
            (0.111, 0.042, 0.014),
            (0.119, 0.03, 0.01),
            (0.122, 0),
        ],
        lambda p, u, v: mix("66738c", "45516c", v),
        n=20,
        power=0.78,
        r=rot(x=-2.07),
        smooth=True,
    )
    return k
