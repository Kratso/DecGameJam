"""Proyección vertical de la matriz 3 × 3 sobre un receptor con UV rectas.
Las tres pasadas de Cycles incluyen un testigo alrededor del recuadro de horneado.
"""

import sys
import time
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

assert bpy.app.background, "Usar una instancia nueva en segundo plano"
args = sys.argv[sys.argv.index("--") + 1 :]
root = Path(args[0])
work = root / "Samples"
code = args[1]
period, mm = {"A1": (2.4, 5), "B1": (1.8, 5), "C1": (2.4, 6), "D1": (2.0, 12)}[code]
work = work / code
work.mkdir(parents=True, exist_ok=True)
K = int(args[2])
pad = max(8, K // 128)
W = K + pad * 2
length = period * W / K
z_half = 0.5 * length
t0 = time.time()


def log(*a):
    print(code, round(time.time() - t0, 2), *a, flush=True)


input_file = root / (code + ".blend")
bpy.ops.wm.open_mainfile(filepath=str(input_file), load_ui=False, use_scripts=False)
S = next(s for s in bpy.data.scenes if s.name.startswith("01"))
bpy.context.window.scene = S
S.render.engine = "CYCLES"
S.cycles.samples = 1
S.cycles.use_denoising = False
S.cycles.max_bounces = 0
S.cycles.device = "CPU"
S.render.use_persistent_data = True
core = next(c for c in S.collection.children if c.name.startswith("01"))
sur = next(c for c in S.collection.children if c.name.startswith("02"))
sur.hide_viewport = False
bpy.ops.object.select_all(action="DESELECT")
bpy.context.view_layer.update()
# Evaluar cada instancia de la vecindad y filtrar las que quedan fuera de los rayos del receptor.
items = [Vector((0, 0, 0))] + [
    o.location.copy() for o in sur.objects if o.instance_type == "COLLECTION"
]
assert len(items) == 9
sur.hide_render = True
sur.hide_viewport = True
has = 0
for offset in items:
    for obj in core.objects:
        x, y, _ = obj.location + offset
        dx, dy, _ = obj.dimensions
        margin = 0.005 if code == "A1" else 0.18
        if abs(x) > z_half + dx / 2 + margin or abs(y) > z_half + dy / 2 + margin:
            continue
        if offset.length > 0.01:
            obj = obj.copy()
            obj.location += offset
            S.collection.objects.link(obj)
        obj.select_set(True)
        has += 1
bpy.context.view_layer.objects.active = next(o for o in core.objects if o.name.startswith("01."))
# La geometría de trabajo se junta en memoria solo durante el horneado.
bpy.ops.object.make_single_user(
    type="SELECTED_OBJECTS", object=True, obdata=True, material=False, animation=False
)
bpy.ops.object.join()
high = bpy.context.object
log("receptor", K, pad, "piezas bajo los rayos", has, "triángulos", len(high.data.polygons))
# Crear un plano XY con una única UV sin discontinuidades y tangente +X.
mesh = bpy.data.meshes.new(code + " · Receptor")
a = z_half
mesh.from_pydata([(-a, -a, 0), (a, -a, 0), (a, a, 0), (-a, a, 0)], [], [(0, 1, 2, 3)])
mesh.update()
uv = mesh.uv_layers.new(name="Plaza")
uv.data.foreach_set("uv", np.asarray([0, 0, 1, 0, 1, 1, 0, 1], dtype="f"))
target = bpy.data.objects.new("Receptor de horneado", mesh)
S.collection.objects.link(target)
dst = bpy.data.materials.new("Receptor")
dst.use_nodes = True
nt = dst.node_tree
tex = nt.nodes.new("ShaderNodeTexImage")
nt.nodes.active = tex
mesh.materials.append(dst)
bpy.ops.object.select_all(action="DESELECT")
target.select_set(True)
high.select_set(True)
bpy.context.view_layer.objects.active = target
for mat in high.data.materials:
    nt = mat.node_tree
    link = nt.links.new
    bs = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    emit = nt.nodes.new("ShaderNodeEmission")
    emit.name = "Bake"
    geom = nt.nodes.new("ShaderNodeNewGeometry")
    z = nt.nodes.new("ShaderNodeSeparateXYZ")
    link(geom.outputs["Position"], z.inputs[0])
    div = nt.nodes.new("ShaderNodeMath")
    div.operation = "DIVIDE"
    div.inputs[1].default_value = mm / 1000
    add = nt.nodes.new("ShaderNodeMath")
    add.operation = "ADD"
    link(z.outputs["Z"], add.inputs[0])
    link(nt.nodes["Grano en metros"].outputs[0], add.inputs[1])
    link(add.outputs[0], div.inputs[0])
    data = nt.nodes.new("ShaderNodeCombineXYZ")
    data.name = "Datos"
    link(div.outputs[0], data.inputs[0])
    link(bs.inputs["Roughness"].links[0].from_socket, data.inputs[1])
    data.inputs[2].default_value = float(("MER-02" if code == "A1" else "MER-") in mat.name)


def bake(key, passage):
    typ = "NORMAL" if key == "normal" else "EMIT"
    for mat in high.data.materials:
        nt = mat.node_tree
        link = nt.links.new
        bs = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
        emit = nt.nodes["Bake"]
        if typ == "NORMAL":
            link(bs.outputs[0], out.inputs[0])
        else:
            link(
                bs.inputs["Base Color"].links[0].from_socket
                if key == "color"
                else nt.nodes["Datos"].outputs[0],
                emit.inputs[0],
            )
            link(emit.outputs[0], out.inputs[0])
    im = bpy.data.images.new(
        code + " · " + key, width=W, height=W, alpha=False, float_buffer=True, is_data=True
    )
    im.colorspace_settings.name = "Non-Color"
    tex.image = im
    bpy.context.view_layer.update()
    log("hornear", key, passage + 1)
    done = bpy.ops.object.bake(
        type=typ,
        use_selected_to_active=True,
        margin=0,
        use_cage=False,
        cage_extrusion=0.012 if code == "A1" else 0.022,
        max_ray_distance=0.024 if code == "A1" else 0.039,
        normal_space="TANGENT",
        normal_r="POS_X",
        normal_g="POS_Y",
        normal_b="POS_Z",
        use_clear=True,
        target="IMAGE_TEXTURES",
    )
    assert "FINISHED" in done
    a = np.empty(4 * W * W, dtype="f")
    im.pixels.foreach_get(a)
    a = a.reshape(W, W, 4)[::-1, :, :3].copy()
    assert np.isfinite(a).all()
    f = work / (key + str(K) + ".npy")
    if passage == 0:
        np.save(f, a / len(positions))
    else:
        averaged = np.lib.format.open_memmap(f, mode="r+")
        for start in range(0, W, 128):
            averaged[start : start + 128] += a[start : start + 128] / len(positions)
        averaged.flush()
        del averaged
    log(
        "pasada",
        key,
        "medias",
        a.mean(axis=(0, 1), dtype=np.float64).round(5),
        "extremos",
        a.min(axis=(0, 1)),
        a.max(axis=(0, 1)),
    )
    for n, s in [("x", a), ("y", a.transpose(1, 0, 2))]:
        e = np.abs(s[:, : pad * 2] - s[:, K:])
        log("costura", key, n, "media", e.mean(), "p99", np.percentile(e, 99), "pico", e.max())
    tex.image = None
    bpy.data.images.remove(im)


# Muestreo girado. Se vuelve a proyectar el relieve, no se reescala una captura.
positions = ((-3, -1), (1, -3), (3, 1), (-1, 3)) if "rapido" not in args else ((0, 0),)
for j, (x, y) in enumerate(positions):
    target.location.x = x * period / (8 * K)
    target.location.y = y * period / (8 * K)
    bpy.context.view_layer.update()
    for key in ("datos", "normal", "color"):
        bake(key, j)
log("fin")
