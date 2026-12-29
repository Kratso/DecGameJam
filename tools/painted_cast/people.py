"""Shared wooden body and rigid turned limbs. Wardrobe data is indexed in PlazaCrowd order."""

from itertools import pairwise
from math import tanh

from forms import (
    BRASS,
    CREAM,
    EYE,
    INK,
    Kit,
    V,
    Y,
    Z,
    clamp,
    pi,
    rot,
    tint,
)

# wood, hair, coat, trousers or shorts, shoe style, trim
LOOKS = {
    "Base": ("e9ab70", "553323", "e9ab70", "e9ab70", "wood", "c4824e"),
    "Alba": ("ba733e", "47291f", "fff3dc", "4168be", "marine", "3159b3"),
    "Bruno": ("df9854", "47241d", "2455af", "d4a970", "penny", "e64d3e"),
    "Dani": ("f5bd85", "ca632c", "169c9b", "4f709d", "trainer", "833fa0"),
    "Hugo": ("e6a862", "67361e", "d8a164", "d19a5c", "penny", "973436"),
    "Ines": ("995034", "432321", "fa6a27", "5376a3", "penny", "218358"),
    "Iris": ("f4b77a", "d46929", "953eb9", "c53760", "trainer", "fa5586"),
    "Lena": ("f2bd84", "edaa3e", "119893", "803660", "wine", "ec5a87"),
    "Leo": ("dc944c", "743b25", "fff2d6", "334974", "trainer", "008c8b"),
    "Nico": ("925132", "301e20", "d1382f", "416797", "trainer", "ffbd31"),
    "Paco": ("ce8650", "bcb5ac", "293956", "97582f", "wine", "c93528"),
    "Rosa": ("df9858", "944424", "f3648a", "dc5377", "trainer", "803665"),
    "Violeta": ("efb47e", "ece5d9", "bb75cf", "fff3de", "strap", "ead9f6"),
}


class Person(Kit):
    def __init__(self, name, level, split, rig):
        super().__init__(level, split)
        self.name = name
        self.skin, self.hair, self.top, self.legs, self.shoe, self.trim = LOOKS[name]
        self.pivots = {b.name: rig.matrix_world @ b.head_local for b in rig.data.bones}
        self.center = self.pivots["Head"].x
        self.cy = self.pivots["Head"].y

    def axis(self, p):
        return V(p) + V((self.center, self.cy, 0))

    def face(self):
        k = self
        skin = k.skin
        k.slot("Dowel • neck", "NeckTwist01")
        k.band(k.axis((0, 0, 1.284)), (0.078, 0.077, 0.081), skin, n=18)
        k.slot("Face • beech", "Head")
        # Broad round-square head. Slightly smaller crown under detachable hair.
        k.oval(
            k.axis((0, -0.013, 1.525)),
            (0.214, 0.193, 0.225),
            skin,
            n=(72, 36, 23, 16),
            h=(48, 22, 14, 10),
            power=0.78,
        )
        for s in (-1, 1):
            k.oval(k.axis((s * 0.208, -0.008, 1.472)), (0.044, 0.036, 0.059), skin, n=14)
            if k.level <= 1:
                k.oval(
                    k.axis((s * 0.216, -0.034, 1.472)),
                    (0.022, 0.012, 0.031),
                    tint(skin, 0.90),
                    n=10,
                )
        k.slot("Face • common eyes and smile", "Head")
        for s in (-1, 1):
            p = k.axis((s * 0.077, -0.200, 1.493))
            if k.level < 2:
                k.oval(p, (0.026, 0.009, 0.029), tint(skin, 0.75), n=12)
            k.oval(p - Y * 0.004, (0.022, 0.016, 0.025), EYE, n=14, gloss=0.60, shade=False)
            if k.level <= 1:
                k.oval(p + V((-0.005, -0.019, 0.008)), (0.0042, 0.0023, 0.0045), "fff6da", n=7)
        k.curl(
            [
                k.axis(p)
                for p in (
                    (-0.045, -0.195, 1.433),
                    (-0.029, -0.196, 1.407),
                    (0.029, -0.196, 1.407),
                    (0.045, -0.195, 1.433),
                )
            ],
            (0.0028, 0.0076, 0.0076, 0.0028),
            "512a1b",
            steps=10,
            n=7,
            depth=1.5,
        )

    def shoes(self, side, x):
        k = self
        k.slot("Footwear • " + side, side + "Foot")
        style = k.shoe
        colour = {
            "wood": "b5733f",
            "marine": "3159a3",
            "penny": "99502c",
            "trainer": CREAM,
            "wine": "7b2c2a",
            "strap": "9c3142",
        }[style]
        sole = {"marine": "965837", "trainer": "e2ba80", "strap": "542822"}.get(style, "5e3522")
        p = V((x, -0.021, 0))

        def toe(v, t, j):
            # A broad round toe box and a narrower heel.
            v.x *= 1.0 - v.y * 0.58
            return v

        # Extend the flat heel into the rolling contact of the reference walk.
        k.form(
            p + Y * 0.002,
            [
                (0, 0.079, 0.150),
                (0.004, 0.089, 0.151),
                (0.014, 0.092, 0.152),
                (0.028, 0.092, 0.151),
                (0.033, 0.089, 0.148),
            ],
            sole,
            16,
            power=0.72,
            warp=toe,
            gloss=0.4,
        )
        k.form(
            p,
            [
                (0.027, 0.089, 0.146),
                (0.036, 0.093, 0.149),
                (0.075, 0.092, 0.142),
                (0.099, 0.086, 0.130, 0, 0.008),
                (0.123, 0.078, 0.104, 0, 0.028),
                (0.143, 0.068, 0.074, 0, 0.05),
                (0.15, 0.052, 0.059, 0, 0.055),
            ],
            colour,
            18,
            power=0.78,
            warp=toe,
            smooth=True,
            gloss=0.48,
        )
        if style == "wood":
            return
        if style in ("marine", "strap", "trainer"):
            k.slot("Sock • " + side, side + "Calf")
            k.form(
                (x, 0.037, 0),
                [(0.108, 0.069), (0.143, 0.074), (0.18, 0.072), (0.201, 0.072)],
                CREAM,
                16,
                tile=4,
            )
            if style == "trainer" and k.level < 2:
                k.torus((x, 0.037, 0.19), (0.072, 0.072), 0.005, "2a9189", n=16)
            k.slot("Footwear • " + side, side + "Foot")
        if self.level == 3 and style in ("penny", "wine", "trainer"):
            return
        if style in ("penny", "wine", "strap", "marine"):
            strap = CREAM if style == "marine" else tint(colour, 1.13)
            arch = [
                (x + dx, -0.083, h)
                for dx, h in (
                    (-0.077, 0.088),
                    (-0.066, 0.114),
                    (-0.044, 0.127),
                    (0, 0.133),
                    (0.044, 0.127),
                    (0.066, 0.114),
                    (0.077, 0.088),
                )
            ]
            k.sweep(arch, 0.012, strap, normal=(0, -1, -0.38), depth=1.42, n=9, gloss=0.49)
            if style == "strap":
                k.pin(
                    (x + (0.079 if x > 0 else -0.079), -0.081, 0.101),
                    0.014,
                    normal=(1 if x > 0 else -1, -0.28, 0.22),
                )
            if k.level <= 1 and style in ("penny", "wine"):
                k.band(
                    (x, -0.095, 0.141),
                    (0.037, 0.006, 0.005),
                    tint(colour, 0.64),
                    10,
                    r=rot(x=-0.85),
                    power=0.6,
                )
        elif style == "trainer":
            for s in (-1, 1):
                k.oval(
                    (x + s * 0.083, 0.005, 0.084),
                    (0.009, 0.058, 0.022),
                    "299993",
                    n=10,
                    r=rot(x=0.27),
                    power=0.74,
                    tile=1,
                )
            for i in range(k.q(3, 3, 2, 1)):
                k.oval(
                    (x, -0.107 + 0.026 * i, 0.124 + 0.013 * i),
                    (0.048, 0.009, 0.0095),
                    "e4c695",
                    n=9,
                    power=0.65,
                )

    def lower(self):
        k = self
        name = k.name
        short = name in ("Alba", "Leo", "Violeta")
        k.slot("Hips", "Pelvis")
        k.oval(k.axis((0, 0, 0.781)), (0.183, 0.142, 0.092), k.legs, n=18, power=0.78)
        for s, side in ((1, "L_"), (-1, "R_")):
            x = k.pivots[side + "Thigh"].x
            p = V((x, 0.034, 0))
            color = k.skin if short else k.legs
            k.slot("Leg • thigh " + side, side + "Thigh")
            k.form(
                p,
                [
                    (0.418, 0.034),
                    (0.447, 0.059),
                    (0.475, 0.071),
                    (0.684, 0.08),
                    (0.743, 0.077),
                    (0.764, 0.047),
                ],
                color,
                16,
                smooth=True,
            )
            if short:
                k.slot("Bermuda • " + side, side + "Thigh")
                scale = "ffffff" if name == "Alba" else k.legs
                k.form(
                    p,
                    [
                        (0.502, 0.102, 0.107, 0, 0),
                        (0.523, 0.11, 0.119),
                        (0.686, 0.105, 0.133),
                        (0.736, 0.088, 0.124),
                        (0.776, 0.064, 0.109),
                    ],
                    scale,
                    18,
                    power=0.82,
                    tile=2 if name == "Alba" else 1,
                )
                k.band(
                    p + Z * 0.52,
                    (0.113, 0.126, 0.026),
                    tint(k.legs, 1.15),
                    n=18,
                    power=0.81,
                    edge=0.36,
                )
            k.slot("Leg • knee " + side, side + "Calf")
            k.oval(p + Z * 0.414, (0.073, 0.073, 0.073), tint(color, 0.925), n=16)
            k.form(
                p,
                [(0.127, 0.059), (0.15, 0.064), (0.367, 0.068), (0.386, 0.06), (0.403, 0.038)],
                color,
                n=16,
                smooth=True,
            )
            k.pin(p + V((0, -0.068, 0.414)), 0.022)
            if name in ("Nico", "Paco", "Ines", "Rosa"):
                k.band(
                    p + Z * 0.193,
                    (0.074, 0.074, 0.028),
                    tint(k.legs, 1.15),
                    n=14,
                    edge=0.28,
                    tile=6,
                )
            k.shoes(side, x)

    def arm(self, s):
        k = self
        side = "L_" if s > 0 else "R_"
        shoulder = k.pivots[side + "Upperarm"]
        elbow = k.pivots[side + "Forearm"]
        wrist = k.pivots[side + "Hand"]
        a = Z.rotation_difference(elbow - shoulder).to_matrix()
        b = Z.rotation_difference(wrist - elbow).to_matrix()
        length = (wrist - elbow).length
        k.slot("Hand • " + side, side + "Hand")
        k.oval(wrist + b @ (Z * 0.038), (0.078, 0.078, 0.078), k.skin, n=15)
        k.slot("Sleeve • " + side, side + "Upperarm")
        bare = k.name == "Base"
        short = k.name in ("Alba", "Ines", "Leo", "Paco", "Lena", "Rosa")
        color = CREAM if k.name in ("Paco", "Nico") else k.top
        if bare or short:
            k.form(
                shoulder,
                [
                    (-0.06, 0.02),
                    (-0.046, 0.054),
                    (-0.01, 0.066),
                    (0.174, 0.063),
                    (0.196, 0.056),
                    (0.223, 0.033),
                ],
                k.skin,
                14,
                r=a,
                smooth=True,
            )
        if not bare:
            puff = k.name in ("Alba", "Rosa", "Lena")
            end = 0.136 if puff else 0.18 if short else 0.229
            profile = [
                (-0.074, 0.018),
                (-0.061, 0.059),
                (-0.042, 0.082),
                (-0.003, 0.094),
                (0.056, 0.101 if puff else 0.088),
                (end - 0.023, 0.085 if puff else 0.081),
                (end, 0.075),
            ]
            k.form(shoulder, profile, color, n=16, r=a, tile=1, smooth=True)
            if short:
                cuff = tint(color, 1.22) if k.name != "Alba" else CREAM
                k.band(shoulder + a @ (Z * end), (0.083, 0.083, 0.021), cuff, 14, r=a, tile=6)
                if k.name in ("Alba", "Leo"):
                    k.band(
                        shoulder + a @ (Z * (end + 0.011)), (0.084, 0.084, 0.006), k.trim, 14, r=a
                    )
                if k.name == "Leo":
                    k.band(
                        shoulder + a @ (Z * (end - 0.044)), (0.086, 0.086, 0.009), "f57558", 14, r=a
                    )
            if k.name in ("Bruno", "Dani"):
                for i, t in enumerate(
                    (CREAM, k.trim, CREAM) if k.name == "Bruno" else (CREAM, k.trim)
                ):
                    k.band(
                        shoulder + a @ (Z * (0.063 + i * 0.033)), (0.091, 0.091, 0.017), t, 14, r=a
                    )
        k.pin(shoulder + V((0, -(0.062 if bare else 0.093), 0)), 0.023)
        k.slot("Forearm • " + side, side + "Forearm")
        if short or bare:
            k.oval(elbow, (0.066, 0.066, 0.066), tint(k.skin, 0.94), n=15)
            k.form(
                elbow,
                [(0.001, 0.036), (0.046, 0.063), (length - 0.04, 0.055), (length, 0.049)],
                k.skin,
                14,
                r=b,
                smooth=True,
            )
            k.pin(elbow - Y * 0.065, 0.019)
        else:
            c = k.trim if k.name == "Dani" else color
            k.oval(elbow, (0.082, 0.082, 0.082), tint(c, 0.96), n=14, tile=1)
            k.form(
                elbow,
                [
                    (0.001, 0.054),
                    (0.048, 0.077),
                    (length - 0.081, 0.081),
                    (length - 0.048, 0.074),
                    (length - 0.023, 0.065),
                ],
                c,
                14,
                r=b,
                tile=1,
                smooth=True,
            )
            cuff = {"Nico": k.top, "Dani": k.top, "Iris": k.trim}.get(k.name, c)
            k.band(
                elbow + b @ (Z * (length - 0.037)),
                (0.073, 0.073, 0.031),
                cuff,
                14,
                r=b,
                tile=4,
                edge=0.3,
            )
            if k.name in ("Nico", "Dani"):
                k.band(elbow + b @ (Z * (length - 0.033)), (0.074, 0.074, 0.007), CREAM, 14, r=b)
        if k.name in ("Leo", "Lena", "Iris") and s == 1:
            k.slot("Bracelet", side + "Forearm")
            c = "138786" if k.name == "Leo" else "fa689a"
            p = wrist - b @ (Z * (0.056 if short else 0.081))
            k.band(p, (0.069, 0.069, 0.019), c, 14, r=b)
            if k.name == "Leo":
                k.oval(p - Y * 0.064, (0.037, 0.016, 0.037), BRASS, n=12)
                k.band(p - Y * 0.077, (0.03, 0.03, 0.004), CREAM, 12, r=rot(x=pi / 2))
                k.sweep(
                    [p + V((-0.012, -0.082, 0.017)), p - Y * 0.082, p + V((0.012, -0.082, 0.011))],
                    0.0028,
                    INK,
                )
            else:
                k.torus(p + b @ (Z * 0.025), (0.061, 0.061), 0.009, BRASS, 14, r=b)


def spine(p):
    z = p.z
    links = [("Pelvis", 0.78), ("Waist", 0.9), ("Spine01", 1.045), ("Spine02", 1.17)]
    for (a, start), (b, end) in pairwise(links):
        if z <= end:
            t = clamp((z - start) / (end - start))
            if t < 0.01:
                return ((a, 1.0),)
            if t > 0.99:
                return ((b, 1.0),)
            return ((a, 1 - t), (b, t))
    return (("Spine02", 1.0),)


# A look combines a body (skin, legs, footwear, face), a jacket, and headwear.
# The same recipes can be rebuilt in the workshop without branching the rig.
RACK = {
    "Sail": ("Alba", "Alba"),
    "Track": ("Bruno", "Leo"),
    "SailCap": ("Alba", "Leo"),
    "TrackStraw": ("Bruno", "Alba"),
}


def human(name, level, split, rig):
    body, _, rack = name.partition("_")
    k = Person(body, level, split, rig)
    k.face()
    k.lower()
    jacket, hat = RACK[rack] if rack else (body, body)
    k.name = jacket
    k.top = LOOKS[jacket][2]
    k.trim = LOOKS[jacket][-1]
    for s in (-1, 1):
        k.arm(s)
    if body == "Base":
        k.slot("Torso • beech", spine)
        k.form(
            k.axis((0, 0, 0)),
            [
                (0.794, 0.168, 0.135),
                (0.807, 0.192, 0.148),
                (0.844, 0.195, 0.149),
                (0.985, 0.17, 0.142),
                (1.12, 0.157, 0.142),
                (1.18, 0.168, 0.14),
                (1.228, 0.147, 0.122),
                (1.254, 0.088, 0.09),
            ],
            k.skin,
            22,
            smooth=True,
        )
    else:
        from portraits import hairstyle
        from wardrobe import dress

        dress(k, spine)
        k.name = body
        k.trim = LOOKS[hat][-1]
        hairstyle(k, hat if rack else None)
        # A rounded nape and gently shortened rear brim leave room for the floor
        # behind the head in the original prone pose. Keep the front silhouette.
        for part in k.pieces.values():
            for i, (x, y, z) in enumerate(part.vertices):
                if y > 0.215 and part.skin[i][0][0] == "Head":
                    part.vertices[i] = (x, 0.215 + 0.068 * tanh((y - 0.215) / 0.068), z)
    return k
