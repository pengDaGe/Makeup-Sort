"""用 Blender 渲染关卡背景的原始图，存到 renders/，再由 generate.py 校色并导出。

    Blender -b -P tools/placeholder-assets/render_background.py

一面竖直的哑光墙，左上柔光箱打光，右下有一道很软的斜影。
"""
import math
from pathlib import Path

import bpy
from mathutils import Vector

OUT = Path(__file__).resolve().parent / "renders"
WIDTH, HEIGHT = 10.0, 21.72
PIXELS = (1080, 2346)


# 灰褐到冷沙，线性色值。
TOP, BOTTOM = (0.67, 0.63, 0.58), (0.56, 0.52, 0.47)


def link(name, data):
    o = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(o)
    return o


def build_wall():
    columns, rows, w, h = 60, 120, WIDTH * 1.5, HEIGHT * 1.3
    verts, colors = [], []
    for j in range(rows + 1):
        for i in range(columns + 1):
            x, z = (i / columns - 0.5) * w, (j / rows - 0.5) * h
            verts.append((x, 0, z))
            # 颜色沿左上到右下缓慢过渡。
            t = min(max(0.5 + z / HEIGHT * 0.9 - x / WIDTH * 0.18, 0), 1)
            t = t * t * (3 - 2 * t)
            colors += [b + (a - b) * t for a, b in zip(TOP, BOTTOM)] + [1]
    step = columns + 1
    faces = [(j * step + i, j * step + i + 1, (j + 1) * step + i + 1, (j + 1) * step + i)
             for j in range(rows) for i in range(columns)]
    mesh = bpy.data.meshes.new("wall")
    mesh.from_pydata(verts, [], faces)
    mesh.color_attributes.new("tint", "FLOAT_COLOR", "POINT").data.foreach_set("color", colors)
    for p in mesh.polygons:
        p.use_smooth = True

    m = bpy.data.materials.new("matte")
    m.use_nodes = True
    tree = m.node_tree
    shader = tree.nodes["Principled BSDF"]
    shader.inputs["Roughness"].default_value = 0.95
    shader.inputs["Specular IOR Level"].default_value = 0.1
    shader.inputs["Sheen Weight"].default_value = 0.25
    tint, noise, bump = (tree.nodes.new(n) for n in ("ShaderNodeVertexColor", "ShaderNodeTexNoise", "ShaderNodeBump"))
    tint.layer_name = "tint"
    noise.inputs["Scale"].default_value = 55
    noise.inputs["Detail"].default_value = 4
    bump.inputs["Strength"].default_value = 0.035
    bump.inputs["Distance"].default_value = 0.05
    tree.links.new(tint.outputs["Color"], shader.inputs["Base Color"])
    tree.links.new(noise.outputs[0], bump.inputs["Height"])
    tree.links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    mesh.materials.append(m)
    link("wall", mesh)


def aim(o, target):
    o.rotation_euler = (Vector(target) - o.location).to_track_quat("-Z", "Y").to_euler()


def render():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    build_wall()

    data = bpy.data.lights.new("softbox", "AREA")
    data.shape, data.size, data.size_y, data.energy = "RECTANGLE", 7, 7, 1700
    key = link("softbox", data)
    key.location = (-9, -13, 13)
    aim(key, (0.5, 0, -1))
    # 画外的一块挡板，在右下投出一道边缘很软的斜影。
    bpy.ops.mesh.primitive_plane_add(size=1, location=(-1.2, -5.2, 1.2))
    board = bpy.context.object
    board.scale, board.rotation_euler = (3.2, 30, 1), (math.pi / 2, math.radians(38), 0)
    board.visible_camera = False
    world = bpy.data.worlds.new("world")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.96, 0.98, 1, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.55

    camera = bpy.data.cameras.new("camera")
    camera.type, camera.sensor_fit, camera.ortho_scale = "ORTHO", "VERTICAL", HEIGHT
    holder = link("camera", camera)
    holder.location = (0, -40, 0)
    aim(holder, (0, 0, 0))
    scene.camera = holder

    preferences = bpy.context.preferences.addons["cycles"].preferences
    preferences.compute_device_type = "METAL"
    preferences.get_devices()
    for device in preferences.devices:
        device.use = True
    r = scene.render
    r.engine, r.resolution_x, r.resolution_y = "CYCLES", *PIXELS
    r.image_settings.file_format, r.image_settings.color_mode, r.image_settings.color_depth = "PNG", "RGB", "8"
    r.filepath = str(OUT / "background.png")
    scene.cycles.device, scene.cycles.samples, scene.cycles.use_denoising = "GPU", 128, True
    scene.view_settings.view_transform = "Standard"
    bpy.ops.render.render(write_still=True)


OUT.mkdir(exist_ok=True)
render()
