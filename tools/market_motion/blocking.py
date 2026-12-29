"""Stage the same FBX props, marker dimensions and delayed launches as the market driver."""

from math import cos, pi, sin, sqrt
from pathlib import Path

import bpy
from mathutils import Quaternion as Q, Vector as V

from author import curves
from moves import x, y, z
from physical import pt
from timing import LENGTH

WORLD = Path(__file__).resolve().parents[2] / "Assets" / "HumanosVsPalomas"
TOSS = (.95, 2.40, 3.92)


def ramp(a, b, t):
    u = min(1, max((t - a) / (b - a), 0))
    return u * u * (3 - 2 * u)


def model(name):
    code = {"Bench": "M02", "FoldedPaper": "R01", "OpenPaper": "R01A",
            "StampedLetter": "R02", "Crumb": "R03"}[name]
    asset = WORLD / "Market/Models" / (code + ".fbx")
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(asset), use_anim=False)
    imported = set(bpy.data.objects) - before
    # Blender suffixes repeated imports with .001 etc. Keep just the near mesh.
    obj, = [o for o in imported if o.type == "MESH" and o.name.split(".")[0] == code + "_D0"]
    world = obj.matrix_world.copy()
    obj.parent = None
    obj.data.transform(world)
    obj.data.update()
    obj.matrix_world.identity()
    obj.location = (0, 0, 0)
    obj.scale = (1, 1, 1)
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Q()
    obj.name = name
    obj["market_prop"] = name
    for other in imported - {obj}:
        bpy.data.objects.remove(other, do_unlink=True)
    return obj


def block(name, centre, size, colour, bevel=.016):
    # Compare reach against the socket heights without importing whole buildings.
    bpy.ops.mesh.primitive_cube_add(size=1, location=pt(*centre))
    o = bpy.context.object
    o.name = name
    o["market_prop"] = name
    o.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    attr = o.data.color_attributes.new(name="Finish", type="BYTE_COLOR", domain="CORNER")
    for item in attr.data:
        item.color = (*colour, 1)
    edge = o.modifiers.new("Painted rim", "BEVEL")
    edge.width = bevel
    edge.segments = 3


def centre(rig, side, target=None, weight=0, turns=None):
    shoulder, elbow, wrist = [rig.pose.bones[side + part].head.copy() for part in ("Upperarm", "Forearm", "Hand")]
    ball = wrist + (wrist - elbow).normalized() * .038
    if target is None:
        return ball
    turn = (wrist - shoulder).rotation_difference(target - shoulder)
    turn = Q().slerp(turn, weight)
    turns.append(turn)
    return shoulder + turn @ (ball - shoulder)


def show_reach(scene, rig, side, turns):
    # ErrandProps rotates an upper arm after Animator. Show that pass on a separate,
    # editable constraint and mute it on export so it is applied exactly once.
    helper = bpy.data.objects.new("Late reach", None)
    scene.collection.objects.link(helper)
    helper.empty_display_size = .02
    helper.rotation_mode = "QUATERNION"
    helper.hide_render = True
    for f, turn in enumerate(turns):
        helper.rotation_quaternion = turn
        helper.keyframe_insert(data_path="rotation_quaternion", frame=f)
    reach = rig.pose.bones[side + "Upperarm"].constraints.new("COPY_ROTATION")
    reach.target = helper
    reach.name = "ErrandProps reach"
    reach.mix_mode = "BEFORE"
    reach.target_space = reach.owner_space = "WORLD"


def place(obj, f, point, turn=None, scale=1):
    rot = (turn or Q()).copy()
    rot.make_compatible(obj.rotation_quaternion)
    obj.location, obj.rotation_quaternion = point, rot
    obj.scale = (scale,) * 3
    for path in ("location", "rotation_quaternion", "scale"):
        obj.keyframe_insert(data_path=path, frame=f)


def paper(scene, rig, key):
    turns = []
    prop = model({"H.ReadPaper": "OpenPaper", "H.BuyPaper": "FoldedPaper",
                  "H.PostLetter": "StampedLetter"}[key])
    for f in range(LENGTH[key] + 1):
        scene.frame_set(f)
        t = f / LENGTH[key]
        if key == "H.ReadPaper":
            left, right = centre(rig, "L_"), centre(rig, "R_")
            align = V((-1, 0, 0)).rotation_difference(right - left)
            rot = align @ x(24)
            place(prop, f, (left + right) * .5 + rot @ pt(0, .054, .041), rot)
        elif key == "H.BuyPaper":
            hand = centre(rig, "L_", pt(.13, .62, 1.10), ramp(.2, .38, t) * (1 - ramp(.52, .68, t)), turns)
            lift, fold = ramp(.41, .52, t), ramp(.53, .92, t)
            rot = x(90).slerp(z(-90) @ y(20), fold)
            across, corner, drop = ramp(.53, .68, t), ramp(.68, .78, t) * pi * .5, ramp(.78, .96, t)
            normal = .04 - .042 * ramp(.44, .52, t) - .05 * fold
            edge = sqrt(.073 ** 2 - normal ** 2)
            corner_hold = .13 * (1 - ramp(.53, .69, t))
            offset = pt(.134 * across + edge * sin(corner) - corner_hold, normal,
                        .1205 + edge * cos(corner) - .178 * drop)
            place(prop, f, pt(0, .766, 1.069).lerp(hand + rot @ offset, lift), rot)
        else:
            guide = ramp(.29, .56, t)
            hand = centre(rig, "R_", pt(-.1, .54, 1.43), guide * (1 - ramp(.63, .76, t)), turns)
            heading = x(6 + 84 * guide) @ y(-8 * (1 - guide))
            normal = .018 + (max(-.07, min(-.005, hand.z - 1.475)) - .018) * guide
            edge = sqrt(.073 ** 2 - normal ** 2)
            along = .6 * guide
            held = hand + heading @ pt(.133 + sqrt(1 - along ** 2) * edge, normal,
                                       .061 + .0215 * guide + along * edge)
            place(prop, f, held.lerp(pt(-.02, .83, 1.475), ramp(.56, .75, t)),
                  heading, float(t < .76))
    if turns:
        show_reach(scene, rig, "L_" if key == "H.BuyPaper" else "R_", turns)


def scatter(scene, rig):
    crumb = model("Crumb")
    pieces = [crumb]
    for _ in range(7):
        other = crumb.copy()
        scene.collection.objects.link(other)
        pieces.append(other)
    origins = []
    for seconds in TOSS:
        t = seconds * 60
        scene.frame_set(int(t), subframe=t - int(t))
        origins.append(rig.pose.bones["R_Hand"].head.copy())
    for f in range(LENGTH["H.Feed"] + 1):
        burst = max((i for i, t in enumerate(TOSS) if f >= 60 * t), default=0)
        for i, piece in enumerate(pieces):
            elapsed = max(0, f / 60 - TOSS[burst] - .013 * i)
            phase = (i + 3 * burst) * 2.4
            velocity = pt(.15 - 1.08 * sin(phase), 1.25 + .17 * (i % 5), 1.1 + .56 * cos(phase))
            pos = origins[burst] + elapsed * velocity + V((0, 0, -4.905 * elapsed ** 2))
            pos.z = max(pos.z, .025)
            size = (1 - ramp(.76, 1, elapsed)) * (1 + .21 * sin(phase))
            place(piece, f, pos, scale=size if elapsed > 0 else 0)


def stage(scene, rig, key):
    fps, base = scene.render.fps, scene.render.fps_base
    if key in ("H.Seated", "H.SitDown", "H.StandUp", "H.Feed"):
        bench = model("Bench")
        bench.location = (0, .52, 0)
        if key == "H.Feed":
            scatter(scene, rig)
    if key == "H.BuyPaper":
        block("Counter", (0, 1.24, .53), (3.8, 1.10, 1.06), (.056, .24, .25))
        block("Stack L", (.80, 1.24, 1.20), (1.30, .80, .28), (.58, .48, .34))
        block("Stack R", (-.80, 1.24, 1.14), (1.30, .80, .16), (.68, .59, .43))
    elif key == "H.PostLetter":
        block("Post", (0, 1, .5), (.28, .28, 1), (.065, .082, .106))
        block("Box", (0, 1, 1.28), (1.15, .78, 1), (.6, .11, .069), .038)
        block("Slot", (0, .60, 1.50), (.78, .06, .14), (.055, .061, .080), .008)
    elif key in ("H.WindowShop", "H.ChangeOutfit"):
        block("Display", (0, 1.35, 1.55), (6, .54, 3), (.053, .21, .23))
    if key in ("H.BuyPaper", "H.PostLetter", "H.ReadPaper"):
        paper(scene, rig, key)
    if key == "P.Peck":
        crumb = model("Crumb")
        for f, size in [(0, .64), (44, .64), (45, 0), (76, 0)]:
            place(crumb, f, pt(0, .136, .0142), scale=size)
    for o in scene.objects:
        if o.get("market_prop") and o.animation_data:
            for c in curves(o.animation_data.action):
                for k in c.keyframe_points:
                    k.interpolation = "CONSTANT" if c.data_path == "scale" else "LINEAR"
    bpy.ops.object.select_all(action="DESELECT")
    # The FBX importer applies the object's document clock, even with use_anim=False.
    scene.render.fps, scene.render.fps_base = fps, base
    bpy.context.view_layer.objects.active = rig
    scene.frame_set(0)
