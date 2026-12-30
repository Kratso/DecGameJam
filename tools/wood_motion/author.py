"""Blender 5.1. Author the shared Walk and TakeOff and export pose samples for Unity."""

import argparse
import json
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector as V, Quaternion as Q

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from moves import FPS, TAKEOFF, WALK, PACE, takeoff, walk


class Pose:
    """Absolute delta rotations in figure space. Child anchors follow the posed parent."""

    def __init__(self, rig):
        self.bones = rig.data.bones
        self.rest = {b.name: b.head_local.copy() for b in self.bones}
        self.rot = {}
        self.pos = {}

    def parent(self, name):
        b = self.bones[name].parent
        return b.name if b else None

    def head(self, name):
        if name in self.pos:
            return self.pos[name]
        p = self.parent(name)
        if p is None:
            return self.rest[name]
        return self.head(p) + self.rotation(p) @ (self.rest[name] - self.rest[p])

    def rotation(self, name):
        if name is None:
            return Q()
        if name in self.rot:
            return self.rot[name]
        return self.rotation(self.parent(name))

    def set(self, name, rotation, position=None):
        self.rot[name] = rotation
        if position is not None:
            self.pos[name] = position

    def apply(self, rig, frame):
        for name, rot in self.rot.items():
            bone = rig.pose.bones[name]
            b = bone.bone.matrix_local.to_quaternion()
            parent = self.parent(name)
            undo = self.rotation(parent).inverted()
            value = b.inverted() @ undo @ rot @ b
            value.make_compatible(bone.rotation_quaternion)
            bone.rotation_quaternion = value.normalized()
            bone.keyframe_insert(data_path="rotation_quaternion", frame=frame, group=name)
            if name in self.pos:
                origin = self.rest[name]
                if parent is not None:
                    origin = self.head(parent) + self.rotation(parent) @ (origin - self.rest[parent])
                bone.location = b.inverted() @ (undo @ (self.pos[name] - origin))
                bone.keyframe_insert(data_path="location", frame=frame, group=name)


def curves(action):
    for layer in action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                yield from bag.fcurves


def author(rig, bird):
    scene = bpy.context.scene
    total = TAKEOFF if bird else WALK
    rig.animation_data_clear()
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.matrix_basis = Matrix.Identity(4)
    for f in range(total + 1):
        chart = Pose(rig)
        (takeoff if bird else walk)(chart, f)
        chart.apply(rig, f)
    action = rig.animation_data.action
    action.name = "TakeOff" if bird else "Walk"
    action.use_fake_user = True
    for curve in curves(action):
        for key in curve.keyframe_points:
            key.interpolation = "BEZIER"
            key.handle_left_type = "AUTO_CLAMPED"
            key.handle_right_type = "AUTO_CLAMPED"
        if not bird:
            curve.modifiers.new(type="CYCLES")
        curve.update()
    scene.render.fps = FPS
    scene.render.fps_base = 1
    scene.frame_start = 0
    scene.frame_end = total if bird else total - 1
    scene.timeline_markers.clear()
    markers = (
        [(0, "Look"), (5, "Gather"), (8, "Crown"), (15, "Drive"), (20, "Hang"),
         (25, "Tuck L"), (29, "Tuck R"), (35, "Catch"), (45, "Join"), (48, "Flight")]
        if bird else
        [(0, "L heel"), (5, "Catch"), (16, "Pass"), (21, "Rise"), (27, "Push"),
         (32, "R heel"), (37, "Catch"), (48, "Pass"), (53, "Rise"), (59, "Push")]
    )
    for f, name in markers:
        scene.timeline_markers.new(name, frame=f)
    if not bird:
        scene["nominal_m_s"] = PACE
    scene.frame_set(0)
    return list(chart.rot)


def as_unity(v):
    return {"x": -v.x, "y": v.z, "z": -v.y}


def save_samples(rig, names, bird, path):
    """Send pose deltas in model space. FBX import mirrors the X axis."""
    scene = bpy.context.scene
    total = TAKEOFF if bird else WALK
    frames = []
    for frame in range(total + 1):
        scene.frame_set(frame)
        values = []
        for name in names:
            bone = rig.pose.bones[name]
            q = (bone.matrix.to_quaternion() @ bone.bone.matrix_local.to_quaternion().inverted()).normalized()
            values.append({
                "name": name, "p": as_unity(bone.head),
                "r": {"x": q.x, "y": -q.z, "z": q.y, "w": q.w},
            })
        frames.append({"bones": values})
    scene.frame_set(0)
    path.write_text(json.dumps({"fps": FPS, "frames": frames}, separators=(",", ":")), encoding="utf-8")


def base(bird):
    """Skeleton-only fallback for working from main without the separate art masters."""
    assets = HERE.parents[1] / "Assets/Characters"
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ref = "Paloma01/Paloma01.fbx" if bird else "Neighbours/Models/Alba.fbx"
    bpy.ops.import_scene.fbx(filepath=str(assets / ref), use_anim=False)
    if bird:
        points = {o.name: o.matrix_world.translation.copy() for o in bpy.context.scene.objects
                  if o.type == "MESH"}
        rig = bpy.data.objects.new("PigeonRig", bpy.data.armatures.new("PigeonRig"))
        bpy.context.collection.objects.link(rig)
        bpy.context.view_layer.objects.active = rig
        rig.select_set(True)
        bpy.ops.object.mode_set(mode="EDIT")
        for name in ["Body"] + [n for n in points if n != "Body"]:
            bone = rig.data.edit_bones.new(name)
            bone.head = points[name]
            bone.tail = bone.head + V((0, 0, .027))
            if name != "Body":
                bone.parent = rig.data.edit_bones["Body"]
        bpy.ops.object.mode_set(mode="OBJECT")
        for o in list(bpy.context.scene.objects):
            if o != rig:
                bpy.data.objects.remove(o, do_unlink=True)


def frame_motion(bird):
    """Leave room above the opening pose for the wings on widescreen displays."""
    if not bpy.context.screen:
        return
    for area in bpy.context.screen.areas:
        if area.type != "VIEW_3D":
            continue
        space = area.spaces.active
        space.lens = 50
        view = space.region_3d
        view.view_perspective = "ORTHO"
        view.view_rotation = V((-.47, 1, -.16)).to_track_quat("-Z", "Y")
        view.view_distance = .81 if bird else 3.10
        view.view_location = (0, 0, .234 if bird else .900)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--masters", type=Path)
    parser.add_argument("--actor", nargs="+", choices=("Alba", "Bruno", "Paloma"), default=["Alba", "Paloma"])
    parser.add_argument("--resample", action="store_true", help="Export edited actions in --out")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    if "Bruno" in args.actor and not (args.masters or args.resample):
        parser.error("Use --masters for the painted Bruno fitting. Alba generates the shared Walk.")
    args.out.mkdir(parents=True, exist_ok=True)
    for actor in args.actor:
        bird = actor == "Paloma"
        title = "TakeOff" if bird else "Walk"
        dest = args.out / (actor + "-" + title + ".blend")
        if args.resample:
            bpy.ops.wm.open_mainfile(filepath=str(dest))
        elif args.masters:
            bpy.ops.wm.open_mainfile(filepath=str(args.masters / (actor + ".blend")))
        else:
            base(bird)
        rig = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
        rig.hide_set(False)
        rig.show_in_front = True
        bpy.ops.object.select_all(action="DESELECT")
        rig.select_set(True)
        bpy.context.view_layer.objects.active = rig
        if args.resample:
            pose = Pose(rig)
            (takeoff if bird else walk)(pose, 0)
            names = list(pose.rot)
        else:
            names = author(rig, bird)
            frame_motion(bird)
            bpy.context.preferences.filepaths.save_version = 0
            bpy.context.preferences.filepaths.file_preview_type = "NONE"
            bpy.context.scene.sync_mode = "FRAME_DROP"
            bpy.ops.wm.save_as_mainfile(filepath=str(dest), compress=True, relative_remap=False)
        save_samples(rig, names, bird, args.out / (actor + "-" + title + ".json"))
        print(actor, title, "sampled", len(names), "bones")


if __name__ == "__main__":
    main()
