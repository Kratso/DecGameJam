"""Neutral studio for comparing meshes. Not part of either export."""

import bpy
from mathutils import Vector as V


def photo(path, pigeon, view, pixels, samples):
    path.parent.mkdir(exist_ok=True, parents=True)
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.samples = samples
    s.cycles.use_denoising = True
    s.cycles.max_bounces = 4
    s.cycles.transparent_max_bounces = 2
    s.cycles.use_adaptive_sampling = True
    devices = bpy.context.preferences.addons["cycles"].preferences
    try:
        devices.compute_device_type = "OPTIX"
        devices.refresh_devices()
        for d in devices.devices:
            d.use = d.type == "OPTIX"
        if any(d.use for d in devices.devices):
            s.cycles.device = "GPU"
    except (TypeError, RuntimeError):
        pass
    s.view_settings.view_transform = "AgX"
    s.view_settings.look = "AgX - Medium High Contrast"
    s.render.resolution_y = pixels
    s.render.resolution_x = int(pixels * (1.28 if pigeon else 1.15 if view == "bind" else 0.75))
    s.render.resolution_percentage = 100
    s.render.image_settings.file_format = "PNG"
    s.render.filepath = str(path)
    f = 0.2 if pigeon else 1.0
    focus = V((0, 0, 0.865 if pigeon else 0.94)) * f
    direction = V(
        {
            "front": (0, -1, 0.035),
            "side": (1, 0, 0.04),
            "back": (-0.48, 1, 0.16),
            "rear": (0, 1, 0.06),
            "open": (0.77, -1, 0.21),
            "sit": (1, -0.95, 0.28),
            "detail": (0.43, -1, 0.12),
        }.get(view, (0.52, -1, 0.145))
    )
    if view == "detail":
        focus.z = 1.44 * f
    if view == "sit":
        focus.y = -0.15
        focus.z = 1.01
    if not s.camera:
        s.world = bpy.data.worlds.new("Studio")
        s.world.color = (0.48, 0.46, 0.44)
        bpy.ops.object.camera_add()
        s.camera = bpy.context.object
        s.camera.data.type = "ORTHO"
        s.camera.data.clip_start = 0.005
        bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, -0.00015))
        floor = bpy.data.materials.new("Ivory")
        floor.use_nodes = True
        bs = floor.node_tree.nodes.get("Principled BSDF")
        bs.inputs["Base Color"].default_value = (0.51, 0.435, 0.34, 1.0)
        bs.inputs["Roughness"].default_value = 0.93
        bs.inputs["Emission Color"].default_value = (0.56, 0.46, 0.34, 1.0)
        bs.inputs["Emission Strength"].default_value = 0.66
        bpy.context.object.data.materials.append(floor)
        for pos, energy, size, col in [
            ((-3, -4, 5), 440, 3.8, (1, 0.85, 0.66)),
            ((3, -2, 3), 200, 3, (0.8, 0.89, 1)),
            ((1, 2.4, 4.7), 480, 2.5, (1, 0.9, 0.78)),
        ]:
            bpy.ops.object.light_add(type="AREA", location=V(pos) * f)
            l = bpy.context.object
            l.data.shape = "DISK"
            l.data.size = size * f
            l.data.energy = energy * f * f
            l.data.color = col
            l.rotation_euler = (focus - l.location).to_track_quat("-Z", "Y").to_euler()
    s.camera.location = focus + direction.normalized() * 5 * f
    s.camera.rotation_euler = (-direction).to_track_quat("-Z", "Y").to_euler()
    scale = 2.65 if pigeon else 2.26 if view == "bind" else 2.095
    if view == "detail":
        scale = 1.03
    s.camera.data.ortho_scale = scale * f
    bpy.ops.render.render(write_still=True)
