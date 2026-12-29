"""Blender 5.1 background authoring. Metres, 60 Hz. No stock animation is imported."""

import argparse
import json
import sys
from pathlib import Path

import bpy
from mathutils import Matrix

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parent / "wood_motion"), str(HERE.parent)]
from author import Pose, as_unity, base, curves, frame_motion
from timing import CYCLES, LENGTH, MARKERS
from humans import human


def evaluate(rig, key, frame):
    pose = Pose(rig)
    if key.startswith("P."):
        from birds import pigeon
        pigeon(pose, key[2:], frame)
    else:
        human(pose, key[2:], frame)
    return pose


def sample(scene, rig, key, folder, direct):
    names = list(evaluate(rig, key, 0).rot)
    reaches = [c for b in rig.pose.bones for c in b.constraints if c.name == 'ErrandProps reach' and not c.mute]
    for c in reaches:
        c.mute = True
    frames = []
    for frame in range(LENGTH[key] + 1):
        chart = evaluate(rig, key, frame) if direct else None
        if not direct:
            scene.frame_set(frame)
        values = []
        for name in names:
            if direct:
                point, q = chart.head(name), chart.rotation(name).normalized()
            else:
                bone = rig.pose.bones[name]
                point = bone.head
                q = (bone.matrix.to_quaternion() @ bone.bone.matrix_local.to_quaternion().inverted()).normalized()
            values.append({"name": name, "p": as_unity(point),
                           "r": {"x": q.x, "y": -q.z, "z": q.y, "w": q.w}})
        frames.append({"bones": values})
    for c in reaches:
        c.mute = False
    scene.frame_set(0)
    data = {"fps": 60, "loop": key in CYCLES, "frames": frames}
    (folder / (key + ".json")).write_text(json.dumps(data, separators=(",", ":")), encoding="utf-8")
    print(key, len(frames), len(names), flush=True)


def open_actor(actor, masters, direct):
    if masters:
        bpy.ops.wm.open_mainfile(filepath=str(masters / (actor + ".blend")))
    elif not direct:
        # Build the same painted master in memory. Preview mode skips FBX and .blend writes.
        from painted_cast.build import process
        process(actor, argparse.Namespace(master=True, preview=True, views=None))
    else:
        base(actor == "Paloma")
        if actor == "Paloma":
            # The stock model has a fixed bill. Include the optional G1 hinge in the chart.
            rig = bpy.context.view_layer.objects.active
            bpy.ops.object.mode_set(mode="EDIT")
            jaw = rig.data.edit_bones.new("BeakLower")
            jaw.head, jaw.tail = (0, -.119, .279), (0, -.119, .306)
            jaw.parent = rig.data.edit_bones["Head"]
            bpy.ops.object.mode_set(mode="OBJECT")
    return bpy.context.scene


def new_scene(source, key):
    scene = bpy.data.scenes.new(key)
    scene.world = source.world
    scene.unit_settings.system = "METRIC"
    scene["market_take"] = key
    actors = {}
    for original in source.objects:
        if original.type not in ("ARMATURE", "MESH", "EMPTY"):
            continue
        actor = original.copy()
        actor.animation_data_clear()
        if actor.type == "ARMATURE":
            actor.data = original.data.copy()
            actor.name = key + " · Rig"
        actors[original] = actor
        scene.collection.objects.link(actor)
    for original, actor in actors.items():
        actor.parent = actors.get(original.parent)
        for mod in actor.modifiers:
            if mod.type == "ARMATURE":
                mod.object = actors[mod.object]
    return scene


def author(scene, rig, key):
    scene.render.fps = 60
    scene.render.fps_base = 1
    scene.frame_start = 0
    scene.frame_end = LENGTH[key] - int(key in CYCLES)
    scene.sync_mode = "FRAME_DROP"
    rig.hide_set(False)
    rig.show_in_front = False
    rig.data.display_type = "STICK"
    for b in rig.pose.bones:
        b.rotation_mode = "QUATERNION"
        b.matrix_basis = Matrix.Identity(4)
    for f in range(LENGTH[key] + 1):
        chart = evaluate(rig, key, f)
        chart.apply(rig, f)
    action = rig.animation_data.action
    action.name = key
    action.use_fake_user = True
    for curve in curves(action):
        for k in curve.keyframe_points:
            k.interpolation = "BEZIER"
            k.handle_left_type = k.handle_right_type = "AUTO_CLAMPED"
        if key in CYCLES:
            curve.modifiers.new(type="CYCLES")
        curve.update()
    scene.timeline_markers.new("Start", frame=0)
    for f, name in MARKERS.get(key, ()):
        scene.timeline_markers.new(name, frame=f)
    scene.timeline_markers.new("Loop" if key in CYCLES else "Hold", frame=LENGTH[key])
    scene.frame_set(0)
    bpy.context.view_layer.objects.active = rig


def finish(path, bird, first):
    bpy.context.window.scene = first
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.preferences.filepaths.save_version = 0
    bpy.context.preferences.filepaths.file_preview_type = "NONE"
    frame_motion(bird)
    for area in bpy.context.screen.areas:
        if area.type == "VIEW_3D":
            space = area.spaces.active
            space.overlay.show_overlays = False
            space.shading.type = "SOLID"
            space.shading.color_type = "VERTEX"
            space.shading.light = "STUDIO"
            space.clip_start = .002
            space.region_3d.view_distance = 1.04 if bird else 3.82
            space.region_3d.view_location = (0, 0, .262 if bird else 1.0)
    bpy.ops.wm.save_as_mainfile(filepath=str(path), compress=True, relative_remap=False)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--masters", type=Path, help="Painted cast .blend masters (optional)")
    parser.add_argument("--only", nargs="+", choices=sorted(LENGTH), default=list(LENGTH))
    parser.add_argument("--direct", action="store_true", help="Fast chart diagnostics without the editable files")
    parser.add_argument("--resample", action="store_true", help="Export edited scenes from --out")
    parser.add_argument("--no-props", action="store_true", help="Omit the object blocking pass")
    parser.add_argument("--files", type=Path, help="Override the destination of the .blend libraries")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    args.out.mkdir(parents=True, exist_ok=True)
    for actor, prefix in [("Alba", "H."), ("Paloma", "P.")]:
        keys = [k for k in args.only if k.startswith(prefix)]
        if not keys:
            continue
        if args.direct and args.resample:
            parser.error("Choose either --direct or --resample")
        dest = args.files or args.out
        dest.mkdir(parents=True, exist_ok=True)
        bird = actor == "Paloma"
        path = dest / ("Paloma.blend" if bird else "Humanos.blend")
        if args.resample:
            bpy.ops.wm.open_mainfile(filepath=str(path))
        else:
            source = open_actor(actor, args.masters, args.direct)
            source.name = "Source"
        for key in keys:
            if args.direct:
                scene = source
            else:
                scene = bpy.data.scenes[key] if args.resample else new_scene(source, key)
                bpy.context.window.scene = scene
            rig = next(o for o in scene.objects if o.type == "ARMATURE")
            if not (args.direct or args.resample):
                author(scene, rig, key)
            sample(scene, rig, key, args.out, args.direct)
            if not (args.direct or args.resample or args.no_props):
                from blocking import stage
                stage(scene, rig, key)
            if not args.direct and (scene.render.fps != 60 or scene.render.fps_base != 1):
                raise ValueError(f"{key} must run at 60 fps")
        if not (args.direct or args.resample):
            bpy.data.scenes.remove(source)
            opening = "P.Peck" if bird else "H.ReadPaper"
            finish(path, bird, bpy.data.scenes[opening if opening in keys else keys[0]])


if __name__ == "__main__":
    main()
