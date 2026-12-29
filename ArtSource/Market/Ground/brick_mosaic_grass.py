"""El mercado · pavimentos B1, C1, D1. Geometría en mm. Salida Blender en metros."""

import math
import random
import sys
import time
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

if not bpy.app.background:
    raise RuntimeError("Start a clean Blender background process for each source.")
args = sys.argv[sys.argv.index("--") + 1 :]
root = Path(__file__).resolve().parent
work = Path(args[0]).resolve()
work.mkdir(exist_ok=True, parents=True)
code = args[1]
B = code == "B1"
C = code == "C1"
D = code == "D1"
period, mm, name, texture = (
    (1800, 5, "Espiga de horno", "Arcilla")
    if B
    else (2400, 6, "Ola de puerto", "Caliza")
    if C
    else (2000, 12, "Verde de sombra", "Pradera")
)
half = period / 2
P = period / 1000
TAU = math.tau
if code not in ("B1", "C1", "D1"):
    raise ValueError(code)
t0 = time.time()


def log(*a):
    print(code, round(time.time() - t0, 2), *a, flush=True)


bpy.ops.wm.read_factory_settings(use_empty=True)
S = bpy.context.scene
S.name = "01 · " + code + "   /   " + name
S.unit_settings.system = "METRIC"
S.unit_settings.length_unit = "METERS"
S.render.engine = "CYCLES"
S.render.use_stamp_filename = False
S.render.filepath = "//" + code + "-Maestro.png"
S.cycles.samples = 24
bpy.context.preferences.filepaths.save_version = 0


def coll(n):
    c = bpy.data.collections.new(n)
    S.collection.children.link(c)
    return c


core = coll("01 · Originales   /   superficie esculpida")
sur = coll("02 · Repeticiones enlazadas   /   3 × 3")
studio = coll("03 · Estudio   /   solo Blender")


def source(file):
    im = bpy.data.images.load(str(root / file), check_existing=True)
    im.colorspace_settings.name = "sRGB"
    im.pack()
    im.filepath_raw = "//" + file
    for p in im.packed_files:
        p.filepath = "//" + file
    return im


pigment = source("Pigments/" + texture + ".png")
sand = source("Pigments/Mortero.png") if not D else pigment


def srgb(a):
    a = np.asarray(a, dtype=np.float64) / 255
    return np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)


def paint(face=True):
    key = (
        ("MER-11 · Ladrillo" if B else "MER-12/13 · Empedrado" if C else "MER-14 · Poáceas")
        if face
        else ("Junta dorada" if B else "Junta de cal")
    )
    m = bpy.data.materials.new(key)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    L = nt.links.new

    def n(typ, name, x, y, width=190):
        u = nt.nodes.new("ShaderNode" + typ)
        u.location = (x, y)
        u.name = name
        u.label = name
        u.width = width
        return u

    out = n("OutputMaterial", "Superficie", 1010, 350)
    bs = n("BsdfPrincipled", key, 680, 350, 240)
    L(bs.outputs[0], out.inputs[0])
    bs.inputs["Specular IOR Level"].default_value = 0.28
    m.diffuse_color = (
        *srgb(
            ([226, 111, 82] if B else [247, 229, 203] if C else [112, 153, 54])
            if face
            else [186, 151, 108]
        ),
        1,
    )

    def tex(im, uv, y):
        un = n("UVMap", uv, -1450, y)
        un.uv_map = uv
        a = n("TexImage", texture if face else "Árido", -1190, y, 252)
        a.image = im
        a.extension = "MIRROR"
        a.interpolation = "Linear"
        L(un.outputs[0], a.inputs[0])
        return a.outputs[0]

    def attr(name, x, y, i=0):
        a = n("Attribute", name, x, y)
        a.attribute_name = name
        return a.outputs[i]

    def vec(name, x, y, mode, a, b, c=None):
        v = n("VectorMath", name, x, y)
        v.operation = mode
        for i, s in enumerate([a, b, c]):
            if s is None:
                continue
            if hasattr(s, "node"):
                L(s, v.inputs[i])
            else:
                v.inputs[i].default_value = s
        return v.outputs[0]

    t = tex(pigment if face else sand, "Pincel", 465)
    if D:
        # Conservar la dirección de las hojas incluso al pasar por el borde de la pintura.
        def mix0(name, u, v, f, x, y):
            r = n("MixRGB", name, x, y)
            L(f, r.inputs[0])
            L(u, r.inputs[1])
            L(v, r.inputs[2])
            return r.outputs[0]

        a = attr("Contrafase U", -1450, 867, 2)
        b = attr("Contrafase V", -1450, 1023, 2)
        u = tex(pigment, "U", 80)
        v = tex(pigment, "V", -282)
        uv = tex(pigment, "UV", -662)
        t = mix0(
            "Continuidad V",
            mix0("Tallo", t, u, a, -930, 388),
            mix0("Punta", v, uv, a, -930, -387),
            b,
            -686,
            281,
        )
        for no in nt.nodes:
            if no.type == "TEX_IMAGE":
                no.extension = "REPEAT"
            no.location.x -= 695
    mean = srgb(
        ([232.8, 101, 68.4] if B else [251.8, 226.9, 184] if C else [116.2, 163.3, 52.9])
        if face
        else [205, 171.5, 132.9]
    )
    if face:
        tint = attr("Veta", -890, 726)
        paint = vec("Pincelada local", -860, 445, "SUBTRACT", t, mean)
        sca = attr("Intensidad", -810, 36)
        col = vec("Veladura", -526, 493, "MULTIPLY_ADD", paint, sca, tint)
        f = vec("Reservar luces", -268, 593, "SUBTRACT", col, (0.927, 0.927, 0.927))
        f = vec("Luz de cal", -40, 653, "MAXIMUM", f, (0, 0, 0))
        col = vec("Luz suave", 199, 501, "MULTIPLY_ADD", f, (-0.68, -0.68, -0.68), col)
        col = vec("Valor mínimo", 444, 539, "MAXIMUM", col, (0.006, 0.006, 0.003))
    else:
        base = srgb([248, 211, 158] if B else [165, 142, 116])
        paint = vec("Veladura de albero", -815, 424, "SUBTRACT", t, mean)
        col = vec("Mortero", -580, 415, "MULTIPLY_ADD", paint, (0.87, 0.9, 0.98), base)
    rough = attr("Grano", -352, -126, 2)
    L(col, bs.inputs["Base Color"])
    yc = n("RGBToBW", "Trazo", -830, -324)
    L(t, yc.inputs[0])
    v0 = float(np.dot(mean, [0.2126, 0.7152, 0.0722]))
    ofs = n("Math", "Cota del trazo", -558, -750)
    ofs.operation = "SUBTRACT"
    ofs.inputs[1].default_value = v0
    L(yc.outputs[0], ofs.inputs[0])
    rm = n("Math", "Estrías", -542, -332)
    rm.operation = "MULTIPLY"
    rm.inputs[1].default_value = -0.37
    L(ofs.outputs[0], rm.inputs[0])
    rr = n("Math", "Rugosidad mate", 10, -108)
    rr.operation = "ADD"
    rr.use_clamp = True
    L(rough, rr.inputs[0])
    L(rm.outputs[0], rr.inputs[1])
    L(rr.outputs[0], bs.inputs["Roughness"])
    disp = n("Math", "Grano en metros", -290, -755)
    disp.operation = "MULTIPLY"
    disp.inputs[1].default_value = (0.00134 if B else 0.00089 if C else 0.0012) if face else 0.00042
    L(ofs.outputs[0], disp.inputs[0])
    bump = n("Bump", "Microrrelieve", 25, -649)
    bump.inputs["Distance"].default_value = 1.0
    bump.inputs["Strength"].default_value = 1.0
    L(disp.outputs[0], bump.inputs["Height"])
    L(bump.outputs[0], bs.inputs["Normal"])
    nt.nodes.active = next(n for n in nt.nodes if n.type == "TEX_IMAGE")
    return m


stone = paint()
mortar = None if D else paint(False)


def sat(a):
    return np.clip(a, 0, 1)


def smo(a):
    t = sat(a)
    return t * t * (3 - 2 * t)


def patch(a, b, u):
    return a + (b - a) * u


def axis(half):
    fine = np.array(
        [0, 0.31, 0.70, 1.15, 1.72, 2.38, 3.15, 4.04, 5.08, 6.32, 7.85, 9.71, 12.05, 14.95]
    )
    inner = np.linspace(fine[-1], half, math.ceil((half - fine[-1]) / 3.7) + 1)[1:]
    coord = np.r_[fine, inner] - half
    return np.r_[coord[:-1], -coord[::-1]]


def basegrid(x, y):
    ny, nx = x.shape
    q = np.arange(nx * ny).reshape(ny, nx)
    a = q[:-1, :-1].ravel()
    # Diagonal de cada cuadrante hacia el centro. Evitar el triángulo colineal de la esquina.
    t = ((q[:-1, :-1] % nx - (nx - 1) / 2) * (q[:-1, :-1] // nx - (ny - 1) / 2)).ravel() >= 0
    f = np.vstack(
        [
            np.column_stack([a, a + 1, np.where(t, a + nx + 1, a + nx)]),
            np.column_stack([np.where(t, a, a + 1), a + nx + 1, a + nx]),
        ]
    )
    ids = np.r_[q[0, :-1], q[:-1, -1], q[-1, :0:-1], q[:0:-1, 0]]
    return f, ids


def attach(name, mat, cx, cy, x, y, z, at, uv, depth, closed=True):
    # Mallas trianguladas, con base y fuste. Todas las magnitudes de diseño están en mm.
    f, rim = basegrid(x, y)

    def xyz(x, y, z):
        return np.column_stack([k.ravel() for k in (x, y, z)])

    v = xyz(x, y, z)
    n = len(v)
    nf = len(f)
    fa = v[f[:, 1], :2] - v[f[:, 0], :2]
    fb = v[f[:, 2], :2] - v[f[:, 0], :2]
    area = 0.5 * (fa[:, 0] * fb[:, 1] - fa[:, 1] * fb[:, 0])
    assert area.min() > 1e-6, (name, "inversión", area.min(), f[area.argmin()])
    if closed:
        bot = np.arange(n, n + len(rim))
        last = bot[-1] + 1
        n1 = np.roll(rim, -1)
        b1 = np.roll(bot, -1)
        f = np.vstack(
            (
                f,
                np.column_stack([rim, bot, n1]),
                np.column_stack([bot, b1, n1]),
                np.column_stack([bot, np.full_like(bot, last), b1]),
            )
        )
        v = np.vstack(
            (
                v,
                np.column_stack([v[rim, :2], np.full(len(rim), depth)]),
                [np.mean(x), np.mean(y), depth],
            )
        )
    tr = bpy.data.meshes.new(name)
    tr.vertices.add(len(v))
    tr.vertices.foreach_set("co", (v * 0.001).astype("f").ravel())
    tr.loops.add(len(f) * 3)
    tr.polygons.add(len(f))
    idx = f.astype("i").ravel()
    tr.loops.foreach_set("vertex_index", idx)
    tr.polygons.foreach_set("loop_start", np.arange(0, len(idx), 3, dtype="i"))
    tr.polygons.foreach_set("use_smooth", np.arange(len(f)) < nf)
    tr.update(calc_edges=True)
    extrap = np.r_[np.arange(n), rim, n // 2] if closed else np.arange(n)
    for k, a in at.items():
        values = np.asarray(a).reshape(n, -1)
        iscol = values.shape[1] == 3
        if iscol:
            values = np.column_stack([values, np.ones(n)])
        a = tr.attributes.new(k, "FLOAT_COLOR" if iscol else "FLOAT", "POINT")
        a.data.foreach_set("color" if iscol else "value", values[extrap].astype("f").ravel())
    for k, (u, vv) in uv.items():
        a = tr.uv_layers.new(name=k)
        a.data.foreach_set(
            "uv", np.column_stack((u.ravel(), vv.ravel()))[extrap[idx]].astype("f").ravel()
        )
    tr.materials.append(mat)
    obj = bpy.data.objects.new(name, tr)
    core.objects.link(obj)
    obj.location = (cx * 0.001, cy * 0.001, 0)
    obj["Triángulos de cara"] = nf
    obj["Área mínima proyectada (mm²)"] = float(np.min(area))
    return obj


def warp(x, y):
    # Cambiar la dirección de las hiladas y la de sus juntas. Igual periodo y tangente al empalmar.
    phase = TAU * (x + 98) / 1200
    return x - 91 * np.sin(TAU * y / 2400) * np.sin(phase), y - 151 * np.cos(phase) * (
        0.78 + 0.22 * np.cos(TAU * y / 2400)
    )


def tile(r, c, ii):
    rng = random.Random((31947 if B else 63801) + r * 791 + c * 329)
    R = rng.uniform
    bx = (c + r) % 6 == 3
    if B:
        cx = (c + (0.5 if bx else 1.5)) * 100 - half
        cy = (r + (1.5 if bx else 0.5)) * 100 - half
        cx = (cx + half) % period - half
        cy = (cy + half) % period - half
        ax = 150 - R(3.12, 3.8)
        ay = 50 - R(3.12, 3.8)
    else:
        cx = (c + 0.5 + (r % 2) * 0.5) * 100 - half
        cy = r * 100 - half
        ax = 50 - R(2.2, 2.95)
        ay = 50 - R(2.2, 2.95)
    gx, gy = np.meshgrid(axis(ax), axis(ay))
    a = ax - np.abs(gx)
    b = ay - np.abs(gy)
    d = np.minimum(a, b)
    diff = abs(a - b)
    corner = np.zeros_like(d)
    reach = 0 * d
    crack = 0 * d
    for sy in (-1, 1):
        for sx in (-1, 1):
            cut = R(0, 1) < (0.038 if B else 0.09)
            size = R(9, 17) if cut else R(3.7, 7.1) if B else R(6.7, 13.3)
            radius = R(3.3, 5.75) if cut else size
            positive = np.maximum(size - diff + radius, 0)
            k = np.where(positive > 2 * radius, positive - radius, positive**2 / (4 * radius))
            weight = (gx * sx > 0) & (gy * sy > 0)
            corner += 0.5 * weight * k * (1 - smo(d / 36))
            reach += weight * sat(positive / (2 * radius))
            if cut:
                crack += weight * sat(positive / (2 * radius))
    u = gx - np.sign(gx) * corner
    v = gy - np.sign(gy) * corner

    def wave(t, scales):
        return sum(
            R(0.71, 1) * amp * np.sin(2 * np.pi * t / R(lam * 0.82, lam * 1.17) + R(-3.14, 3.14))
            for lam, amp in scales
        )

    wav = [(92, 0.55), (51, 0.36), (29, 0.23), (15, 0.143), (9, 0.074)]
    x = u + R(-0.26, 0.26) + patch(wave(v, wav), wave(v, wav), smo(0.5 + u / 82))
    y = v + R(-0.26, 0.26) + patch(wave(u, wav), wave(u, wav), smo(0.5 + v / 75))
    width = R(3.6, 5.4) if B else R(4.4, 6.45)
    width += wave(u, [(49, 0.32), (14, 0.22)]) + wave(v, [(41, 0.26), (26, 0.23)]) + 0.67 * crack
    d = d * (1 + 0.412 * reach)
    rim = (1 - sat(d / width)) ** R(1.59, 2.37)
    irregular = wave(0.79 * x + 0.633 * y, [(87, 0.03), (27, 0.017), (14, 0.013)]) + wave(
        -0.54 * x + 0.56 * y, [(72, 0.029), (31, 0.017), (17, 0.012)]
    )
    crown = (
        (R(3.94, 4.35) if B else R(4.19, 5.23)) + x * R(-0.00092, 0.00092) + y * R(-0.0014, 0.0014)
    )
    crown += (
        wave(u + 0.15 * v, [(94, 0.063), (142, 0.071)])
        + wave(v - 0.25 * u, [(114, 0.067), (69, 0.041)])
        + irregular
    )
    crown += (0.092 if B else 0.235) * (1 - (u / ax) ** 2) * (1 - (v / ay) ** 2)
    pin = 0 * d
    for i in range(6 if B else 3):
        XX = R(-ax + 6, ax - 6)
        YY = R(-ay + 6, ay - 6)
        size = R(1.6, 4.8)
        for j in range(1 + (i % 4 == 0)):
            mask = (abs(x - XX) < 14) & (abs(y - YY) < 14)
            pin[mask] += R(0.094, 0.335) * np.exp(
                -(((x[mask] - XX) / size) ** 2 + ((y[mask] - YY) / (0.74 * size)) ** 2)
            )
            XX += R(-14, 12)
            YY += R(7, 11)
            size *= 0.65
    z = patch(crown - pin, 0.035 + 0.036 * irregular, rim)
    assert z.min() >= 0 and z.max() < mm, (r, c, z.min(), z.max())
    if B:
        tones = [
            (218, 97, 70),
            (231, 113, 80),
            (229, 120, 88),
            (224, 98, 68),
            (239, 137, 95),
            (208, 87, 68),
            (234, 117, 77),
            (226, 113, 82),
        ]
        intensity = (1.31, 1.58, 1.98)
        X, Y = (-y, x) if bx else (x, y)
        title = "Soga" if not bx else "Tizón"
    else:
        stripe = 11 <= r <= 13
        tones = (
            [
                (95, 100, 111),
                (102, 111, 125),
                (123, 129, 141),
                (115, 118, 124),
                (92, 101, 114),
                (110, 119, 124),
                (107, 110, 115),
            ]
            if stripe
            else [
                (246, 230, 206),
                (249, 233, 206),
                (245, 227, 201),
                (248, 229, 199),
                (237, 212, 180),
                (250, 235, 215),
                (247, 230, 200),
            ]
        )
        intensity = (0.765, 0.465, 0.47) if stripe else (2.38, 1.41, 1.34)
        xx, yy = warp(cx + x, cy + y)
        cx, cy = warp(cx, cy)
        X, Y = xx - cx, yy - cy
        title = "Pizarra atlántica" if stripe else "Marfil"
    dye = srgb(rng.choice(tones)) * R(0.981, 1.023)
    tint = np.ones((*d.shape, 3)) * dye
    tint *= (1 + 0.024 * np.sin((x + y * 0.6) / 39 + R(-2, 2)))[..., None]
    factor = 1 + 0.045 * np.exp(-(((d - width * 0.78) / 1.62) ** 2)) - 0.112 * rim - 0.113 * pin
    attr = {
        "Veta": tint * factor[..., None],
        "Intensidad": np.broadcast_to(intensity, tint.shape),
        "Grano": R(0.71, 0.79)
        + 0.038 * rim
        + 0.053 * pin
        + 0.025 * np.sin(x / 34 + y / 85)
        + 0.051 * irregular,
    }
    phi = R(-0.07, 0.07) if B else R(-3.14, 3.14)
    ca, sa = math.cos(phi), math.sin(phi)
    scale = R(385, 562) if B else R(230, 366)
    uv = {
        "Pincel": (
            R(0.415, 0.585) + (ca * x - sa * y) / scale,
            R(0.255, 0.745) + (sa * x + ca * y) / scale,
        )
    }
    obj = attach("%02d.%02d · %s" % (ii + 1, r + 1, title), stone, cx, cy, X, Y, z, attr, uv, -14)
    obj["Pieza"] = "300 × 100 mm" if B else "100 × 100 mm · nominal"
    obj["Cota máxima (mm)"] = float(z.max())
    return obj


def bed():
    a = np.linspace(-half, half, 201)
    x, y = np.meshgrid(a, a)
    h = np.full_like(x, 0.213)
    gr = np.full_like(x, 0.877)
    for i, (l, k, e) in enumerate(
        [(7, 16, 0.049), (37, -2, 0.033), (15, 19, 0.028), (48, 57, 0.019), (-34, 73, 0.012)]
    ):
        h += e * np.cos(2 * np.pi * (l * x + k * y) / period + 0.81 * i)
        gr += 0.0065 * np.sin(2 * np.pi * (l * x - k * y) / period - 1.6 * i)
    return attach(
        "00 · Cama de mortero",
        mortar,
        0,
        0,
        x,
        y,
        h,
        {"Grano": gr},
        {"Pincel": (2 + x * 4 / period, 2 + y * 4 / period)},
        -22,
        closed=False,
    )


tiles = []
if not D:
    for r in range(18 if B else 24):
        for c in range(18 if B else 24):
            if C or (r + c) % 6 in [0, 3]:
                tiles.append(tile(r, c, len(tiles)))
    assert len(tiles) == (108 if B else 576)
    floor = bed()


def turf():
    # Campo esculpido en 3D con pinceles analíticos. La altura procede de la sección de
    # cada brizna y de las ondulaciones del terreno. Un único borde abierto a repetir.
    K = 1152
    step = period / K
    coord = np.arange(K) * step - half
    x, y = np.meshgrid(coord, coord)

    def ripple(i, j, p=0):
        return np.cos(TAU * (i * x + j * y) / period + p)

    field = (
        0.44 * ripple(3, 5)
        + 0.57 * ripple(-4, -2, 2.1)
        + 0.26 * ripple(-1, 6, 0.86)
        + 0.19 * ripple(8, -7, 4.7)
    )
    bed = 1.97 + field + 0.24 * ripple(-13, 10) + 0.14 * ripple(16, 18, 0.4)
    hue = (
        0.33 * ripple(7, 4)
        + 0.48 * ripple(-5, 9, 1.8)
        + 0.20 * ripple(14, 11, 1.15)
        + 0.15 * ripple(-7, -8)
    )
    relief = np.zeros_like(x)
    value = np.zeros_like(x)
    glint = np.zeros_like(x)
    r = random.Random(52535)
    R = r.uniform
    count = 0
    for j in range(22):
        for i in range(23):
            cx = (i + (j % 2) * 0.5 + R(-0.27, 0.27)) / 23 * period - half
            cy = (j + R(-0.30, 0.30)) / 22 * period - half
            main = R(-0.38, 0.38) + 0.27 * math.cos(3 * TAU * (cx + cy) / period)
            pigment = R(-0.095, 0.071)
            amplitude = R(5.15, 7.53)
            for k in range(r.randint(5, 9)):
                count += 1
                a = main + R(-0.96, 0.96)
                stroke = R(55, 132)
                ww = R(10, 21)
                X = cx + R(-13, 13)
                Y = cy + R(-15, 15)
                ca, sa = math.cos(a), math.sin(a)
                reach = math.ceil((stroke * 0.55 + ww + 19) / step)
                mx, my = X + 0.5 * sa * stroke, Y + 0.5 * ca * stroke
                xi = round((mx + half) / step) + np.arange(-reach, reach + 1)
                yi = round((my + half) / step) + np.arange(-reach, reach + 1)
                dx, dy = (xi[None, :] * step - half - X), (yi[:, None] * step - half - Y)
                s = sat((dx * sa + dy * ca) / stroke)
                t = (dx * ca - dy * sa) - R(-18, 18) * s * (1 - s) * 4
                section = np.maximum(
                    0, (4 * s * (1 - s)) ** 0.81 - (t / ww) ** 2 * (0.68 + 0.72 * s)
                )
                ramp = section**1.49 * (0.68 + 0.51 * s)
                mark = R(0.68, 1.09) * amplitude * ramp
                idx = np.ix_(yi % K, xi % K)
                f = relief[idx]
                # Solape suave de los hombros de las hojas. Evitar saltos en la normal.
                alpha = smo((mark - f + 0.94) / 1.88)
                relief[idx] = f + alpha * (mark - f)
                c = R(-0.062, 0.129) + pigment + 0.208 * s - 0.118
                value[idx] = patch(value[idx], c, alpha * smo(mark / 0.6))
                glint[idx] = patch(
                    glint[idx],
                    0.049 * np.exp(-(((t - 0.05 * ww) / (0.24 * ww)) ** 2)),
                    alpha * smo(mark / 0.73),
                )
    z = np.clip(bed + relief + 0.082 * ripple(-24, 28) + 0.037 * ripple(56, 27, 1.9), 0.43, 11.45)
    val = 1 + 0.106 * hue + 0.045 * field + value + glint + 0.182 * (relief - 2.85) / 4
    col = srgb([113, 151, 53]) * val[..., None]
    col[:, :, 0] *= 1 + 0.11 * hue + 0.14 * (relief - 2.85) / 4
    col[:, :, 2] *= 1 - 0.23 * hue
    gr = 0.824 - 0.071 * (relief / 8) - 0.023 * hue
    w = np.linspace(-half, half, K + 1)
    X, Y = np.meshgrid(w, w)
    cycle = lambda f: np.pad(f, [(0, 1), (0, 1)] + [(0, 0)] * (f.ndim - 2), mode="wrap")
    # Extensión especular, en cuatro zonas por celda. El trazo de la pintura es fino.
    # Las pinceladas grandes las aportan las matas modeladas.
    attr = {
        "Veta": cycle(col),
        "Intensidad": np.broadcast_to([0.755, 0.797, 0.905], (*X.shape, 3)),
        "Grano": cycle(gr),
    }
    # Cortes coincidentes para poder trabajar por sectores y proyectar solo los visibles.
    dx = (np.roll(z, -1, 1) - np.roll(z, 1, 1)) / (2 * step)
    dy = (np.roll(z, -1, 0) - np.roll(z, 1, 0)) / (2 * step)
    length = np.sqrt(dx * dx + dy * dy + 1)
    normals = cycle(np.stack([-dx / length, -dy / length, 1 / length], axis=2))
    zz = cycle(z)
    sector = K // 8
    for j in range(8):
        for i in range(8):
            idx = np.s_[j * sector : (j + 1) * sector + 1, i * sector : (i + 1) * sector + 1]
            a, b = X[idx], Y[idx]
            cx, cy = float(a.mean()), float(b.mean())
            u = (
                1.09
                + 2 * a / period
                + 0.036 * np.sin(TAU * (3 * a - 2 * b) / period)
                + 0.017 * np.cos(TAU * 5 * b / period)
            )
            v = (
                0.77
                + 2 * b / period
                + 0.035 * np.cos(TAU * (a + 2 * b) / period)
                + 0.021 * np.sin(TAU * 4 * a / period)
            )
            masks = {
                "Contrafase U": 1 - smo((abs(u - np.round(u)) - 0.01) / 0.11),
                "Contrafase V": 1 - smo((abs(v - np.round(v)) - 0.01) / 0.11),
            }
            obj = attach(
                "%02d.%02d · Tapiz de hierba baja" % (j + 1, i + 1),
                stone,
                cx,
                cy,
                a - cx,
                b - cy,
                zz[idx],
                dict({k: v[idx] for k, v in attr.items()}, **masks),
                {"Pincel": (u, v), "U": (u + 0.5, v), "V": (u, v + 0.5), "UV": (u + 0.5, v + 0.5)},
                -14,
                False,
            )
            obj.data.normals_split_custom_set_from_vertices(normals[idx].reshape(-1, 3).astype("f"))
            obj["Cota máxima (mm)"] = float(zz[idx].max())
            tiles.append(obj)
    S["Matas"] = 22 * 23
    S["Briznas"] = count
    log("hierba", count, "cotas", np.percentile(z, [0, 2, 50, 98, 100]))


if D:
    turf()

# Vecindad evaluable para proyección volumétrica. Cada pieza se edita una vez en la colección central.
for iy in (-1, 0, 1):
    for ix in (-1, 0, 1):
        if ix == iy == 0:
            continue
        inst = bpy.data.objects.new("Paño   /   %+.1f · %+.1f" % (ix * P, iy * P), None)
        inst.empty_display_type = "PLAIN_AXES"
        inst.empty_display_size = 0.06
        inst.instance_type = "COLLECTION"
        inst.instance_collection = core
        inst.location = (P * ix, P * iy, 0)
        sur.objects.link(inst)


def daylight(s, who):
    s.world = bpy.data.worlds.new("Aire · " + s.name[:2])
    s.world.use_nodes = True
    bg = s.world.node_tree.nodes.get("Background")
    bg.inputs[0].default_value = (0.737, 0.852, 1.0, 1)
    bg.inputs[1].default_value = 0.514
    lamp = bpy.data.lights.new("Sol filtrado", "SUN")
    lamp.angle = 0.09
    lamp.energy = 3.15
    lamp.color = (1, 0.914, 0.773)
    sun = bpy.data.objects.new("Sol filtrado", lamp)
    who.objects.link(sun)
    sun.location = (0.05, -0.05, 2.6)
    sun.rotation_euler = Vector((0.56, -0.92, -0.55)).to_track_quat("-Z", "Y").to_euler()
    cd = bpy.data.cameras.new("Vista de baldosa")
    cam = bpy.data.objects.new("Cámara · detalle", cd)
    who.objects.link(cam)
    s.camera = cam
    cam.location = (0.62, -1.57, 1.56)
    cam.rotation_euler = (Vector((0, 0.12, 0)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    cd.lens = 48
    cd.clip_start = 0.01
    s.render.resolution_x = 1800
    s.render.resolution_y = 1270
    s.render.resolution_percentage = 100
    s.view_settings.view_transform = "AgX"
    s.view_settings.look = "AgX - Medium High Contrast"


daylight(S, studio)
S["Suelo"] = code + " · " + name
S["Módulo"] = str(P) + " m, +Z arriba, U en +X, V en +Y"
S["Cotas"] = "Negro 0 mm · blanco " + str(mm) + " mm"
S["Autoría"] = "El juego usa las texturas. La geometría permanece en Blender."
S["Pauta"] = (
    "UV con giro de 45 grados"
    if B
    else "Onda a lo largo de U"
    if C
    else "Perfil bajo en zonas verdes"
)
for k, o in enumerate(tiles):
    o.select_set(False)
bpy.context.view_layer.objects.active = tiles[0]
studio.hide_viewport = True
for scr in bpy.data.screens:
    for area in scr.areas:
        if area.type == "VIEW_3D":
            sp = area.spaces.active
            sp.overlay.show_overlays = False
            sp.clip_start = 0.003
            sp.region_3d.view_rotation = Vector((-0.20, 0.57, -1)).to_track_quat("-Z", "Y")
            sp.region_3d.view_location = (0, 0, 0)
            sp.region_3d.view_distance = 2.69
            sp.shading.type = "SOLID"
            sp.shading.color_type = "TEXTURE"
            sp.shading.show_cavity = True
            sp.shading.cavity_type = "WORLD"
            sp.shading.cavity_ridge_factor = 1.1
            sp.shading.cavity_valley_factor = 1.3
            sp.shading.show_specular_highlight = False
            sp.shading.light = "STUDIO"
bpy.context.view_layer.update()
total = sum(len(obj.data.polygons) for obj in core.objects)
log(
    "triángulos",
    total,
    "originales",
    len(core.objects),
    "cota máxima",
    round(max(o["Cota máxima (mm)"] for o in tiles), 5),
)
bpy.ops.wm.save_as_mainfile(
    filepath=str(work / (code + ".blend")), compress=True, relative_remap=False
)
log("maestro listo")
