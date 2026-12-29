"""Run via Blender 5.1 from the repository root. See the production guide."""

import argparse
import json
import sys
from math import pi
from pathlib import Path

import bpy
from mathutils import Matrix
from mathutils import Vector as V

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from pigeon import HINGE, MARKER, bird

ASSETS = HERE.parents[1] / "Assets/Characters"
CAST = ASSETS / "PaintedCast"
SURFACES = CAST / "Surfaces"
CAST_NAMES = [
    "Alba",
    "Bruno",
    "Dani",
    "Hugo",
    "Ines",
    "Iris",
    "Lena",
    "Leo",
    "Nico",
    "Paco",
    "Rosa",
    "Violeta",
]


def read_rig(pigeon):
    """Use only the skeleton or pivot coordinates of the original project."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ref = "Paloma01/Paloma01.fbx" if pigeon else "Neighbours/Models/Alba.fbx"
    bpy.ops.import_scene.fbx(filepath=str(ASSETS / ref), use_anim=False)
    reference = list(bpy.context.scene.objects)
    if pigeon:
        positions = {
            o.name: o.matrix_world.translation.copy() for o in reference if o.type == "MESH"
        }
        assert "WingLeft" in positions and "Head" in positions
        positions.update({"BeakLower": V(HINGE), "BeakSocket": V(MARKER)})
        rig = bpy.data.objects.new("PigeonRig", bpy.data.armatures.new("PigeonRig"))
        bpy.context.collection.objects.link(rig)
        bpy.context.view_layer.objects.active = rig
        rig.select_set(True)
        bpy.ops.object.mode_set(mode="EDIT")
        for name in ["Body"] + [n for n in positions if n != "Body"]:
            bone = rig.data.edit_bones.new(name)
            bone.head = positions[name]
            bone.tail = bone.head + V((0, 0, 0.027))
            bone.roll = 0
            if name != "Body":
                parent = "Head" if name.startswith("Beak") else "Body"
                bone.parent = rig.data.edit_bones[parent]
        bpy.ops.object.mode_set(mode="OBJECT")
    else:
        rig = next(o for o in reference if o.type == "ARMATURE")
    for o in reference:
        if o != rig:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.data.orphans_purge(do_recursive=True)
    rig.data.display_type = "STICK"
    rig.show_in_front = False
    rig.hide_render = True
    return rig


def material():
    m = bpy.data.materials.new("PaintedWood")
    m.use_nodes = True
    tree = m.node_tree

    def node(t, x, y):
        a = tree.nodes.new("ShaderNode" + t)
        a.location = (x, y)
        return a

    def link(a, out, b, dest):
        tree.links.new(a.outputs[out], b.inputs[dest])

    shader = tree.nodes.get("Principled BSDF")
    shader.location = (210, 290)
    tree.nodes.get("Material Output").location = (540, 290)
    paint = node("VertexColor", -910, 380)
    paint.layer_name = "Finish"
    albedo = node("TexImage", -950, 85)
    albedo.image = bpy.data.images.load(str(SURFACES / "Paint.png"))
    norm = node("TexImage", -950, -290)
    norm.image = bpy.data.images.load(str(SURFACES / "Relief.png"))
    norm.image.colorspace_settings.name = "Non-Color"
    normal = node("NormalMap", -315, -290)
    normal.inputs["Strength"].default_value = 0.74
    link(norm, 0, normal, "Color")
    link(normal, "Normal", shader, "Normal")
    mult = node("MixRGB", -300, 125)
    mult.blend_type = "MULTIPLY"
    mult.inputs[0].default_value = 1
    link(paint, "Color", mult, 1)
    link(albedo, "Color", mult, 2)
    link(mult, 0, shader, "Base Color")
    invert = node("Math", -580, 420)
    invert.operation = "SUBTRACT"
    invert.inputs[0].default_value = 1
    link(paint, "Alpha", invert, 1)
    link(invert, 0, shader, "Roughness")
    metal = node("Math", -580, 610)
    metal.operation = "GREATER_THAN"
    metal.inputs[1].default_value = 0.62
    link(paint, "Alpha", metal, 0)
    factor = node("Math", -300, 610)
    factor.operation = "MULTIPLY"
    factor.inputs[1].default_value = 0.58
    link(metal, 0, factor, 0)
    link(factor, 0, shader, "Metallic")
    return m


def pose(rig, pigeon, mode):
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    if mode == "bind":
        return

    def rotate(name, axis, angle):
        bone = rig.pose.bones[name]
        r = bone.bone.matrix_local.to_3x3()
        bone.rotation_quaternion = (
            r.inverted() @ Matrix.Rotation(angle, 3, axis) @ r
        ).to_quaternion()

    if pigeon:
        if mode == "open":
            rotate("BeakLower", "X", 0.52)
            rotate("Head", "Z", 0.16)
            for s, side in ((1, "Left"), (-1, "Right")):
                rotate("Wing" + side, "Z", -s * 1.14)
        return
    for s, side in ((1, "L_"), (-1, "R_")):
        rotate(side + "Upperarm", "Y", s * (1.34 if mode != "show" else 0.9))
        rotate(side + "Forearm", "Z", -s * 0.12)
        if mode == "sit":
            rotate(side + "Thigh", "X", -pi / 2)
            rotate(side + "Calf", "X", pi / 2)
    bpy.context.view_layer.update()


def save_master(path, rig, pigeon):
    path.parent.mkdir(exist_ok=True, parents=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.context.preferences.filepaths.file_preview_type = "NONE"
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = None
    rig.hide_set(True)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                space = area.spaces.active
                space.overlay.show_overlays = False
                view = space.region_3d
                view.view_location = (0, 0, 0.178 if pigeon else 0.90)
                view.view_distance = 0.69 if pigeon else 3.1
                view.view_rotation = V((-0.47, 1, -0.16)).to_track_quat("-Z", "Y")
                view.view_perspective = "ORTHO"
                space.shading.type = "MATERIAL"
    for im in bpy.data.images:
        if im.source == "FILE" and im.name in ("Paint.png", "Relief.png"):
            im.pack()
            im.filepath = "//" + im.name
    bpy.ops.wm.save_as_mainfile(filepath=str(path), compress=True, relative_remap=False)
    rig.hide_set(False)


def export(path):
    path.parent.mkdir(exist_ok=True, parents=True)
    bpy.ops.export_scene.fbx(
        filepath=str(path),
        check_existing=False,
        use_selection=False,
        object_types={"ARMATURE", "MESH"},
        use_tspace=False,
        axis_forward="-Z",
        axis_up="Y",
        apply_scale_options="FBX_SCALE_ALL",
        use_armature_deform_only=False,
        add_leaf_bones=False,
        colors_type="SRGB",
        prioritize_active_color=True,
        bake_anim=False,
        path_mode="STRIP",
        use_triangles=True,
    )


def process(name, args):
    pigeon = name == "Paloma"
    rig = read_rig(pigeon)
    mat = material()
    result = {}
    if not pigeon:
        from people import human
    for level in [0] if args.master else [1, 2, 3]:
        kit = bird(level, args.master) if pigeon else human(name, level, args.master, rig)
        meshes = kit.build(mat, rig, name + ("_Near", "_Mid", "_Far")[max(level - 1, 0)])
        total = sum(len(o.data.loop_triangles) for o in meshes)
        result[str(level)] = {"triangles": total, "meshes": len(meshes)}
        print(name, level, total, "triangles", len(meshes), "meshes", flush=True)
        for obj in meshes:
            if not args.master:
                obj.hide_render = level != args.lod
    bpy.context.view_layer.update()
    if args.master:
        pose(rig, pigeon, "idle")
        if not args.preview:
            save_master(args.output / "Blender" / (name + ".blend"), rig, pigeon)
    elif not args.preview:
        export(args.models_dir / (name + ".fbx"))
    if args.views:
        from studio import photo

        for view in args.views:
            mode = "idle" if view not in ("open", "sit", "show", "bind") else view
            pose(rig, pigeon, mode)
            tag = "Master" if args.master else "LOD" + str(args.lod - 1)
            photo(
                args.output / "Galeria" / f"{name}-{tag}-{view}.png",
                pigeon,
                view,
                args.size,
                args.samples,
            )
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("output", type=Path)
    parser.add_argument("models", nargs="+")
    parser.add_argument(
        "--models-dir",
        type=Path,
        default=CAST / "Models",
        help="Directory for optimized FBXs. Use a separate path for fitting tests.",
    )
    parser.add_argument("--master", action="store_true")
    parser.add_argument("--preview", action="store_true")
    parser.add_argument("--views", nargs="+")
    parser.add_argument("--samples", type=int, default=10)
    parser.add_argument("--size", type=int, default=900)
    parser.add_argument("--lod", type=int, choices=[1, 2, 3], default=1)
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1 :])
    stats = {}
    for name in args.models:
        stats[name] = process(name, args)
    args.output.mkdir(exist_ok=True, parents=True)
    if not args.preview:
        report = args.output / ("masters.json" if args.master else "exports.json")
        if report.exists():
            stats = {**json.loads(report.read_text()), **stats}
        report.write_text(json.dumps(stats, indent=2))
