"""A1 · Lonja clara. Esculpir huellas, mortero y cantos en milímetros. Guardar a escala SI."""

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
t0 = time.time()


def log(*a):
    print("A1", round(time.time() - t0, 2), *a, flush=True)


bpy.ops.wm.read_factory_settings(use_empty=True)
S = bpy.context.scene
S.name = "01 · A1   /   Piedra tallada"
S.unit_settings.system = "METRIC"
S.unit_settings.length_unit = "METERS"
S.render.engine = "CYCLES"
S.render.use_stamp_filename = False
S.render.filepath = "//A1-Maestro.png"
S.cycles.samples = 24
bpy.context.preferences.filepaths.save_version = 0


def coll(n):
    c = bpy.data.collections.new(n)
    S.collection.children.link(c)
    return c


core = coll("01 · Originales   /   32 losas y 1 lecho")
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


chalk = source("Pigments/Caliza.png")
sand = source("Pigments/Mortero.png")
original = source("Pigments/Fossils.png")


def srgb(a):
    a = np.asarray(a, dtype=np.float64) / 255
    return np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)


def paint(stone):
    m = bpy.data.materials.new("MER-02 · Calcarenita" if stone else "MER-10 · Mortero de cal")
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
    bs = n("BsdfPrincipled", "Caliza" if stone else "Mortero", 665, 350, 260)
    L(bs.outputs[0], out.inputs[0])
    bs.inputs["Specular IOR Level"].default_value = 0.30
    m.diffuse_color = (*srgb([245, 221, 184] if stone else [182, 158, 129]), 1)

    def tex(im, name, uv, y):
        un = n("UVMap", uv, -1450, y)
        un.uv_map = uv
        a = n("TexImage", name, -1190, y, 258)
        a.image = im
        a.extension = "MIRROR" if not stone else "REPEAT"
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

    t = tex(chalk if stone else sand, "Pincel seco" if stone else "Arena fina", "Pincel", 465)
    if stone:
        # Ajustar la calcarenita rubia a cada muestra cálida. La estampa no entra en altura o rugosidad.
        tint = attr("Veta", -885, 684)
        mean = srgb([252, 226, 183])
        paint = vec("Pincelada local", -860, 445, "SUBTRACT", t, mean)
        paint = vec("Veladura de cal", -600, 480, "MULTIPLY_ADD", paint, (2.01, 1.23, 1.03), tint)
        ref = tex(original, "Huellas del concepto", "Estampa", 76)
        ref = vec("Afinar al MER-02", -848, 65, "MULTIPLY", ref, (0.993, 0.978, 0.955))
        fac = attr("Reserva", -600, 96, 2)
        mix = n("MixRGB", "Pigmento y conchas", -313, 476)
        L(fac, mix.inputs[0])
        L(paint, mix.inputs[1])
        L(ref, mix.inputs[2])
        v = attr("Desgaste", 15, 95)
        c = vec("Pigmento local", -32, 548, "SUBTRACT", mix.outputs[0], tint)
        c = vec("Trazos de gubia", 214, 580, "MULTIPLY_ADD", c, (1.39, 1.51, 1.46), tint)
        c = vec("Canto pulido", 465, 505, "MULTIPLY", c, v)
        f = vec("Reserva de luces", 735, 602, "SUBTRACT", c, (0.946, 0.946, 0.946))
        f = vec("Luces de tiza", 984, 630, "MAXIMUM", f, (0, 0, 0))
        col = vec(
            "Comprimir las altas luces", 1230, 465, "MULTIPLY_ADD", f, (-0.63, -0.63, -0.63), c
        )
        bs.location = (1500, 365)
        out.location = (1830, 365)
        rough = attr("Grano", -352, -126, 2)
    else:
        mean = srgb([205, 171, 132])
        target = srgb([182, 158, 129])
        paint = vec("Veladura de albero", -815, 424, "SUBTRACT", t, mean)
        col = vec("Mortero MER-10", -580, 415, "MULTIPLY_ADD", paint, (1.11, 1.06, 1.04), target)
        rough = attr("Grano", -336, -10, 2)
    L(col, bs.inputs["Base Color"])
    yc = n("RGBToBW", "Trazo", -830, -324)
    L(t, yc.inputs[0])
    rm = n("MapRange", "Calidad del grano", -568, -338)
    L(yc.outputs[0], rm.inputs[0])
    for i, p in enumerate(
        ([0.65, 0.91, 0.048, -0.043] if stone else [0.33, 0.57, 0.047, -0.034]), 1
    ):
        rm.inputs[i].default_value = p
    rr = n("Math", "Rugosidad mate", 10, -108)
    rr.operation = "ADD"
    rr.use_clamp = True
    L(rough, rr.inputs[0])
    L(rm.outputs[0], rr.inputs[1])
    L(rr.outputs[0], bs.inputs["Roughness"])
    # Micrograno del pincel. Los dos usos de esta señal comparten la misma cota física.
    v0 = float(np.dot(mean, [0.2126, 0.7152, 0.0722]))
    ofs = n("Math", "Cota del trazo", -558, -750)
    ofs.operation = "SUBTRACT"
    ofs.inputs[1].default_value = v0
    L(yc.outputs[0], ofs.inputs[0])
    disp = n("Math", "Grano en metros", -290, -755)
    disp.operation = "MULTIPLY"
    disp.inputs[1].default_value = 0.00089 if stone else 0.00045
    L(ofs.outputs[0], disp.inputs[0])
    bump = n("Bump", "Microrrelieve", 25, -649)
    bump.inputs["Distance"].default_value = 1.0
    bump.inputs["Strength"].default_value = 1.0
    L(disp.outputs[0], bump.inputs["Height"])
    L(bump.outputs[0], bs.inputs["Normal"])
    return m


stone = paint(True)
mortar = paint(False)
# Controles extraídos de la lámina A1. Centro de conchas y oquedades en píxeles desde arriba.
SHELLS = ((92, 63, 40), (862, 256, 37), (228, 727, 36), (868, 1034, 29))
CHIPS = (
    (581, 118, 11, 8),
    (384, 254, 12, 8),
    (1009, 224, 7, 5),
    (1162, 194, 9, 7),
    (269, 405, 11, 8),
    (1195, 424, 9, 6),
    (121, 572, 11, 7),
    (1213, 536, 7, 5),
    (526, 663, 7, 5),
    (371, 744, 10, 7),
    (1135, 712, 7, 6),
    (284, 886, 10, 6),
    (1067, 867, 9, 6),
    (350, 1029, 10, 8),
    (750, 1005, 8, 6),
    (1147, 1059, 6, 5),
    (65, 1176, 11, 8),
    (682, 1139, 10, 7),
)
# Medianas interiores de las 32 piezas del arte en sRGB. Un par por fila modula la cal.
tones = [
    [(246, 225, 193), (243, 216, 178), (247, 228, 196), (246, 220, 176)],
    [(247, 226, 192), (244, 224, 193), (247, 226, 192), (244, 217, 179)],
    [(245, 222, 189), (248, 222, 179), (244, 216, 178), (246, 226, 194)],
    [(246, 227, 196), (247, 226, 192), (248, 223, 182), (246, 225, 194)],
    [(247, 222, 182), (244, 217, 180), (245, 224, 193), (247, 225, 191)],
    [(246, 225, 193), (248, 224, 183), (245, 218, 179), (245, 225, 193)],
    [(247, 220, 174), (246, 226, 196), (245, 220, 186), (248, 226, 190)],
    [(244, 216, 179), (247, 226, 192), (246, 221, 180), (245, 225, 193)],
]
# Mellas grandes, distancias desde la esquina teórica a la intersección con el canto.
notches = {
    (0, 2, 1, 1): 54,
    (0, 0, -1, -1): 17,
    (0, 3, 1, -1): 21,
    (1, 0, -1, 1): 40,
    (2, 0, 1, -1): 24,
    (2, 1, 1, 1): 29,
    (3, 0, -1, 1): 27,
    (3, 2, -1, 1): 56,
    (5, 1, -1, 1): 45,
    (6, 0, 1, 1): 42,
    (7, 3, -1, 1): 24,
    (7, 1, 1, -1): 39,
}
profiles = [
    ("Rodado", 6.5, 2.38, 4.35),
    ("Cincel", 4.5, 1.55, 4.12),
    ("Bisel ancho", 7.4, 1.77, 4.35),
    ("Desgaste", 5.55, 2.56, 4.26),
]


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
    t = (x[:-1, :-1] * y[:-1, :-1]).ravel() >= 0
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
        v = np.vstack((v, np.column_stack([v[rim, :2], np.full(len(rim), depth)]), [0, 0, depth]))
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


def tile(r, c):
    rng = random.Random(22241 + r * 97 + c * 491)
    R = rng.uniform
    p = (r * 3 + c * 5 + (r // 2) * 2) % 4
    kind, wide, exp, level = profiles[p]
    cx = (c * 600 - 900) + (r % 2) * 300
    cy = 1050 - r * 300
    ax = 300 - R(3.28, 4.21)
    ay = 150 - R(3.23, 3.93)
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
            count = (r, c, sx, sy)
            cut = count in notches
            C = notches[count] if cut else R(5.5, 11.8)
            radius = R(5.1, 10.75) if cut else C
            # Bisectriz recta entre dos empalmes parabólicos.
            positive = np.maximum(C - diff + radius, 0)
            k = np.where(positive > 2 * radius, positive - radius, positive**2 / (4 * radius))
            weight = (gx * sx > 0) & (gy * sy > 0)
            corner += 0.5 * weight * k * (1 - smo(d / 115))
            reach += weight * sat(positive / (2 * radius))
            if cut:
                crack += weight * sat(positive / (2 * radius))
    u = gx - np.sign(gx) * corner
    v = gy - np.sign(gy) * corner

    def wave(t, scales):
        return sum(
            R(0.67, 1) * amp * np.sin(2 * np.pi * t / R(lam * 0.82, lam * 1.17) + R(-3.14, 3.14))
            for lam, amp in scales
        )

    wav = [(221, 0.91), (84, 0.50), (48, 0.36), (22, 0.207), (13, 0.121), (9, 0.087)]
    x = u + R(-0.36, 0.36) + patch(wave(v, wav), wave(v, wav), smo(0.5 + u / 290))
    y = v + R(-0.29, 0.29) + patch(wave(u, wav), wave(u, wav), smo(0.5 + v / 205))
    # El perfil real se afina hacia el inglete y se ensancha en los bordes más gastados.
    width = (
        wide
        + wave(u, [(185, 0.38), (55, 0.35), (16, 0.24)])
        + wave(v, [(114, 0.42), (31, 0.22), (17, 0.22)])
        + 0.8 * crack
    )
    d = d * (1 + 0.412 * reach)
    rim = (1 - sat(d / width)) ** exp
    irregular = wave(0.79 * x + 0.633 * y, [(87, 0.026), (27, 0.019), (14, 0.012)]) + wave(
        -0.54 * x + 0.56 * y, [(72, 0.029), (31, 0.017), (17, 0.012)]
    )
    crown = level + R(-0.092, 0.15) + x * R(-0.00032, 0.00032) + y * R(-0.0006, 0.0006)
    crown += (
        wave(u + 0.15 * v, [(168, 0.068), (340, 0.066)])
        + wave(v - 0.25 * u, [(193, 0.057), (107, 0.029)])
        + irregular
    )
    crown += 0.08 * (1 - (u / ax) ** 2) * (1 - (v / ay) ** 2)
    # Pequeñas picadas pintadas y surcos de erosión, nunca el dibujo de la concha.
    wx = x + cx
    wy = y + cy
    pic = 0 * d
    shell = 0 * d

    def delta(px, py):
        return ((wx + 1200 - px * 2400 / 1254 + 1200) % 2400) - 1200, wy - 1200 + py * 2400 / 1254

    for px, py, sz in SHELLS:
        X, Y = delta(px, py)
        shell = np.maximum(shell, 1 - smo((np.hypot(X, Y) * 1254 / 2400 - sz * 0.90) / (sz * 0.48)))
    for px, py, ww, hh in CHIPS:
        X, Y = delta(px, py)
        if (X**2 + Y**2).min() > 58**2:
            continue
        t = R(-0.85, 0.85)
        P = (X * math.cos(t) - Y * math.sin(t)) / (ww * 1.91)
        Q = (X * math.sin(t) + Y * math.cos(t)) / (hh * 1.91)
        T = np.arctan2(Q, P)
        k = np.hypot(P, Q) * (1 + 0.08 * np.cos(5 * T + 1) + 0.047 * np.cos(9 * T - 1))
        pic += R(0.48, 0.97) * (1 - smo((k - 0.47) / 0.65))
    # Suaves poros diminutos distribuidos en grupos irregulares.
    pin = 0 * d
    for i in range(10):
        XX = R(-273, 273)
        YY = R(-122, 122)
        size = R(2.4, 6.6)
        for j in range(1 + (i % 4 == 0)):
            mask = (abs(x - XX) < 14) & (abs(y - YY) < 14)
            pin[mask] += R(0.094, 0.335) * np.exp(
                -(((x[mask] - XX) / size) ** 2 + ((y[mask] - YY) / (0.74 * size)) ** 2)
            )
            XX += R(-14, 12)
            YY += R(7, 11)
            size *= 0.65
    relief = crown - pic - pin
    z = patch(relief, 0.028 + 0.035 * irregular, rim)
    assert z.min() >= 0 and z.max() < 5.001, (r, c, z.min(), z.max())
    # La lámina conserva sus trazos interiores. La franja exterior recibe solo pigmento continuo.
    # Anular toda junta pintada y proteger también los cortes de esquina.
    reserve = smo((d - 9) / 20)
    reserve *= smo((np.minimum(abs(wx - 1200), abs(wx + 1200)) - 4) / 25)
    alpha = reserve * (0.575 + 0.229 * shell)
    tint = np.ones((*d.shape, 3)) * srgb(np.array(tones[r][c]) - [1.15, 2.05, 3.8])
    tint *= (1 + 0.012 * np.sin((x + y * 0.6) / 59 + R(-2, 2)))[..., None]
    factor = (
        1
        + 0.040 * np.exp(-(((d - width * 0.78) / 2.45) ** 2))
        - 0.102 * rim
        - 0.057 * pic
        - 0.074 * pin
    )
    attr = {
        "Veta": tint,
        "Desgaste": np.broadcast_to(factor[..., None], tint.shape),
        "Reserva": alpha,
        "Grano": R(0.688, 0.758)
        + 0.054 * rim
        + 0.031 * pic
        + 0.078 * pin
        + 0.020 * np.sin(x / 39 + y / 108)
        + 0.028 * irregular,
    }
    phi = R(-0.27, 0.27) + ([0, math.pi][(c + r) % 2])
    ca, sa = math.cos(phi), math.sin(phi)
    scale = R(760, 946)
    flip = 1 if (r + c * 2) % 3 else -1
    uv = {
        "Pincel": (
            R(0.46, 0.54) + (ca * x - sa * y) / scale,
            R(0.39, 0.61) + flip * (sa * x + ca * y) / scale,
        ),
        "Estampa": (0.5 + wx / 2400, 0.5 + wy / 2400),
    }
    obj = attach("%02d.%02d · %s" % (r + 1, c + 1, kind), stone, cx, cy, x, y, z, attr, uv, -18)
    obj["Pieza"] = "600 × 300 mm · módulo nominal"
    obj["Canto"] = kind
    obj["Ancho de bisel (mm)"] = wide
    obj["Cota máxima (mm)"] = float(z.max())
    obj["Concha · solo color"] = bool(shell.max() > 0.95)
    return obj


tiles = [tile(r, c) for r in range(8) for c in range(4)]
log("losas", len(tiles), "conchas", sum(o["Concha · solo color"] for o in tiles))


def bed():
    a = np.linspace(-1200, 1200, 241)
    x, y = np.meshgrid(a, a)
    # Campo C¹ periódico. Bases colindantes no se solapan sobre el plano.
    h = np.full_like(x, 0.213)
    gr = np.full_like(x, 0.88)
    for i, (l, k, e) in enumerate(
        [(7, 16, 0.049), (37, -2, 0.033), (15, 19, 0.028), (48, 57, 0.019), (-34, 73, 0.012)]
    ):
        h += e * np.cos(2 * np.pi * (l * x + k * y) / 2400 + 0.81 * i)
        gr += 0.0065 * np.sin(2 * np.pi * (l * x - k * y) / 2400 - 1.6 * i)
    return attach(
        "00 · Cama de mortero",
        mortar,
        0,
        0,
        x,
        y,
        h,
        {"Grano": gr},
        {"Pincel": (2 + x / 600, 2 + y / 600)},
        -22,
        closed=False,
    )


floor = bed()
# Vecindad evaluable para proyección volumétrica. Cada pieza se edita una vez en la colección central.
for iy in (-1, 0, 1):
    for ix in (-1, 0, 1):
        if ix == iy == 0:
            continue
        inst = bpy.data.objects.new("Paño   /   %+.1f · %+.1f" % (ix * 2.4, iy * 2.4), None)
        inst.empty_display_type = "PLAIN_AXES"
        inst.empty_display_size = 0.06
        inst.instance_type = "COLLECTION"
        inst.instance_collection = core
        inst.location = (2.4 * ix, 2.4 * iy, 0)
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
    cam = bpy.data.objects.new("Cámara · piedra", cd)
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
S["A1 · Módulo"] = "2,400 × 2,400 m · 4 piezas por 8 hileras · +Z arriba · U en +X · V en +Y"
S["A1 · Cotas"] = "Negro 0 mm · blanco 5 mm. La junta real no es completamente plana."
S["A1 · Autoría"] = "Solo Blender. El material para la plaza usa una superficie ya existente."
S["A1 · Reservas"] = "Cuatro conchas en el color. Ninguna en la normal, altura o rugosidad."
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
for mat in (stone, mortar):
    nt = mat.node_tree
    nt.nodes.active = next(n for n in nt.nodes if n.type == "TEX_IMAGE")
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
bpy.ops.wm.save_as_mainfile(filepath=str(work / "A1.blend"), compress=True, relative_remap=False)
log("maestro listo")
