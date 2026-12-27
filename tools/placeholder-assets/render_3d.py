"""用 Blender 渲染三种物品和亚克力盒的原始图，存到 renders/，再由 generate.py 合成切图。

只有改造型、材质或色值时才需要重跑：
    Blender -b -P tools/placeholder-assets/render_3d.py -- [lipstick、eyeshadow、foundation、collector、box，或加色号如 eyeshadow_1，不写则全部]

单位：1 = 10 pt。物品沿 X 横放，盒子沿 Z 竖放，镜头在 -Y 一侧，主光在左上。
"""
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
SHADES = HERE.parents[1] / "MakeupSort/Assets/MakeupSort/Config/shade_table.json"
OUT = HERE / "renders"

# 切图尺寸（像素）与渲染倍数，对应 generate.py 的 62×38 pt 和 96×194 pt 画布。
ITEM_PX, ITEM_ZOOM = (186, 114), 4
BOX_PX, BOX_ZOOM = (288, 582), 2


def linear(hex_color):
    channels = [int(hex_color[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in channels] + [1]


def material(name, color, **inputs):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    shader = m.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = color
    for key, value in inputs.items():
        shader.inputs[key.replace("_", " ")].default_value = value
    return m


def link(name, data):
    o = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(o)
    return o


def look_at(o, target):
    o.rotation_euler = (Vector(target) - o.location).to_track_quat("-Z", "Y").to_euler()


def cylinder(name, x0, x1, radius, round_off, mat, steps=10, segments=160):
    """沿 X 轴的圆柱，两端倒圆。"""
    turns = [math.pi / 2 * i / steps for i in range(steps + 1)]
    profile = [(x0 + round_off * (1 - math.cos(t)), radius - round_off * (1 - math.sin(t))) for t in turns]
    profile += [(x1 - round_off * (1 - math.sin(t)), radius - round_off * (1 - math.cos(t))) for t in turns]
    verts = [(x, r * math.cos(2 * math.pi * i / segments), r * math.sin(2 * math.pi * i / segments))
             for x, r in profile for i in range(segments)]
    faces = []
    for j in range(len(profile) - 1):
        for i in range(segments):
            k = (i + 1) % segments
            faces.append((j * segments + i, j * segments + k, (j + 1) * segments + k, (j + 1) * segments + i))
    last = (len(profile) - 1) * segments
    faces += [tuple(reversed(range(segments))), tuple(range(last, last + segments))]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.materials.append(mat)
    o = link(name, mesh)
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.shade_auto_smooth(angle=math.radians(35))
    o.select_set(False)
    return o


def build_collector(color):
    """第 3 关解锁的典藏外壳：抛光金属管身，中段多一道金环。颜色、膏体和图案位置不变。"""
    casing = material("casing", linear(color), Metallic=0.95, Roughness=0.14, Coat_Weight=1.0, Coat_Roughness=0.02)
    build_lipstick(color, casing)
    gold = material("ring", linear("#F0CC88"), Metallic=1.0, Roughness=0.1)
    cylinder("ring left", -2.56, -2.42, 1.53, 0.05, gold)
    cylinder("ring right", 0.3, 0.44, 1.53, 0.05, gold)


def build_lipstick(color, casing=None):
    casing = casing or material("casing", linear(color), Metallic=0.2, Roughness=0.26, Coat_Weight=1.0, Coat_Roughness=0.05)
    gold = material("gold", linear("#E2B96F"), Metallic=1.0, Roughness=0.18)
    velvet = material("bullet", linear(color), Roughness=0.5, Specular_IOR_Level=0.25)
    # 管身左上的一道高光，以及三处金属环上的反光。镜头正对 X 轴，反光出现在灯的正前方。
    for x, width, power in ((-1.55, 1.9, 420), (-2.86, 0.5, 110), (1.15, 1.15, 260)):
        strip = area_light((x, 1.6, 10), (x, 0, 0), width, 1.1 if x == -1.55 else 2.6, power)
        strip.visible_diffuse = False
    cylinder("base", -3.0, -2.72, 1.52, 0.07, gold)
    cylinder("casing", -2.72, 0.62, 1.5, 0.16, casing)
    cylinder("band", 0.62, 0.84, 1.54, 0.07, gold)
    cylinder("collar", 0.84, 1.5, 1.2, 0.08, gold)
    cylinder("lip", 1.36, 1.56, 1.26, 0.06, gold)
    bullet = cylinder("bullet", 1.4, 3.15, 0.98, 0.3, velvet)

    # 膏体斜切面，朝右上并略偏向镜头。
    bpy.ops.mesh.primitive_cube_add(size=8)
    knife = bpy.context.object
    normal = Vector((0.72, -0.30, 0.62)).normalized()
    knife.rotation_euler = normal.to_track_quat("Z", "Y").to_euler()
    knife.location = Vector((2.42, 0, 0.1)) + normal * 4
    knife.hide_render = True
    cut = bullet.modifiers.new("cut", "BOOLEAN")
    cut.object, cut.operation, cut.solver = knife, "DIFFERENCE", "EXACT"
    soft = bullet.modifiers.new("soft", "BEVEL")
    soft.width, soft.segments, soft.limit_method, soft.angle_limit = 0.07, 5, "ANGLE", math.radians(40)


def plate(name, rects, depth, bevel, y, mat):
    """沿 Y 挤出的圆角板。rects 为 (宽, 高, 圆角, 中心高度)，第一个是外形，其余是洞。"""
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions, curve.fill_mode = "2D", "BOTH"
    for w, h, r, z in rects:
        points = [(cx + r * math.cos(math.radians(start + 7.5 * i)), z + cy + r * math.sin(math.radians(start + 7.5 * i)))
                  for cx, cy, start in ((w / 2 - r, h / 2 - r, 0), (r - w / 2, h / 2 - r, 90),
                                        (r - w / 2, r - h / 2, 180), (w / 2 - r, r - h / 2, 270))
                  for i in range(13)]
        spline = curve.splines.new("POLY")
        spline.points.add(len(points) - 1)
        spline.use_cyclic_u = True
        for p, (px, pz) in zip(spline.points, points):
            p.co = (px, pz, 0, 1)
    curve.extrude, curve.bevel_depth, curve.bevel_resolution, curve.offset = depth / 2 - bevel, bevel, 4, -bevel
    curve.materials.append(mat)
    o = link(name, curve)
    o.rotation_euler, o.location = (math.pi / 2, 0, 0), (0, y, 0)
    return o


def build_eyeshadow(color):
    """闭合的眼影盘：左侧金属合页，右侧磁吸扣，盖上开窗露出压粉。整体前倾，露出上沿厚度。"""
    shell = material("shell", linear("#DDBFAE"), Roughness=0.16, Coat_Weight=1.0, Coat_Roughness=0.04)
    gold = material("gold", linear("#E2B96F"), Metallic=1.0, Roughness=0.2)
    # 压粉正对补光，会比口红管身亮，先压暗一点；细颗粒让它看起来是粉，不是塑料。
    powder = material("powder", [c * 0.88 for c in linear(color)[:3]] + [1], Roughness=0.95, Specular_IOR_Level=0.1)
    tree = powder.node_tree
    grain, bump = tree.nodes.new("ShaderNodeTexNoise"), tree.nodes.new("ShaderNodeBump")
    grain.inputs["Scale"].default_value, bump.inputs["Strength"].default_value = 14, 0.35
    bump.inputs["Distance"].default_value = 0.05
    tree.links.new(grain.outputs[0], bump.inputs["Height"])
    tree.links.new(bump.outputs[0], tree.nodes["Principled BSDF"].inputs["Normal"])
    body = (5.7, 3.3, 0.5, 0)
    # 上沿的一道硬高光，让外壳看起来是亮面塑料。
    strip = area_light((-0.6, 0.5, 10), (-0.6, 0, 0), 4.2, 0.9, 320)
    strip.visible_diffuse = False
    parts = [plate("base", [body], 0.55, 0.12, 0.34, shell),
             plate("lid", [body, (5.0, 2.72, 0.3, 0)], 0.42, 0.1, -0.2, shell),
             plate("trim", [(5.1, 2.82, 0.34, 0), (4.88, 2.6, 0.24, 0)], 0.1, 0.03, -0.3, gold),
             plate("pan", [(5.0, 2.72, 0.3, 0)], 0.3, 0.08, -0.1, powder)]
    clasp = plate("clasp", [(0.42, 1.0, 0.16, 0)], 0.86, 0.08, -0.06, gold)
    clasp.location.x = 2.86
    parts.append(clasp)
    for z in (-0.95, 0.95):
        hinge = plate("hinge", [(0.26, 0.62, 0.1, 0)], 0.6, 0.06, 0.05, gold)
        hinge.location.x, hinge.location.z = -2.88, z
        parts.append(hinge)
    tilt = link("tilt", None)
    for part in parts:
        part.parent = tilt
    tilt.rotation_euler.x = math.radians(13)


def build_foundation(color):
    """横放的短瓶：左边彩色瓶盖，右边厚底磨砂玻璃。瓶身和液体都用中性浅色，不表示色号。"""
    cap = material("cap", linear(color), Metallic=0.2, Roughness=0.26, Coat_Weight=1.0, Coat_Roughness=0.05)
    gold = material("gold", linear("#E2B96F"), Metallic=1.0, Roughness=0.18)
    glass = material("glass", (0.97, 0.98, 0.98, 1), Roughness=0.22, IOR=1.45, Transmission_Weight=1.0)
    liquid = material("liquid", linear("#EADFD2"), Roughness=0.5)
    for x, width, power in ((-1.6, 2.0, 420), (1.5, 2.2, 260)):
        strip = area_light((x, 1.6, 10), (x, 0, 0), width, 1.1, power)
        strip.visible_diffuse = False
    cylinder("cap", -3.0, -0.2, 1.42, 0.16, cap)
    cylinder("collar", -0.2, 0.06, 1.2, 0.06, gold)
    cylinder("glass", 0.06, 3.12, 1.52, 0.4, glass)
    cylinder("liquid", 0.2, 2.5, 1.22, 0.3, liquid)


def build_box():
    acrylic = material("acrylic", (0.965, 0.985, 1, 1), Roughness=0.015, IOR=1.49, Transmission_Weight=1.0)
    # 阴影光线直接穿过，避免透明盒投出实心黑影。
    tree = acrylic.node_tree
    path, clear, mix = (tree.nodes.new(n) for n in ("ShaderNodeLightPath", "ShaderNodeBsdfTransparent", "ShaderNodeMixShader"))
    tree.links.new(path.outputs["Is Shadow Ray"], mix.inputs[0])
    tree.links.new(tree.nodes["Principled BSDF"].outputs[0], mix.inputs[1])
    tree.links.new(clear.outputs[0], mix.inputs[2])
    tree.links.new(mix.outputs[0], tree.nodes["Material Output"].inputs[0])
    slots = [(6.4, 3.8, 0.7, (i - 1.5) * 4) for i in range(4)]
    plate("frame", [(7.2, 17, 1.4, 0)] + slots, 3.6, 0.1, 0, acrylic)
    plate("back", [(7.2, 17, 1.4, 0)], 0.3, 0.08, 1.97, acrylic)


def area_light(location, target, width, height, power, color=(1, 1, 1), glossy=True):
    data = bpy.data.lights.new("area", "AREA")
    data.shape, data.size, data.size_y, data.energy, data.color = "RECTANGLE", width, height, power, color
    o = link("area", data)
    o.location = location
    look_at(o, target)
    o.visible_glossy = glossy
    return o


def light_scene(k, floor_tone):
    """k 为场景放大倍数。左上主光留高光，正面补光只提亮颜色、不留反光。"""
    area_light((-7 * k, -8 * k, 9 * k), (0, 0, 0), 5 * k, 3 * k, 950 * k * k, (1, 0.98, 0.95))
    area_light((0, -14 * k, 2 * k), (0, 0, 0), 8 * k, 8 * k, 900 * k * k, glossy=False)
    area_light((2 * k, 7 * k, 7 * k), (0, 0, 0), 6 * k, 6 * k, 260 * k * k, glossy=k > 1)
    world = bpy.data.worlds.new("world")
    bpy.context.scene.world = world
    world.use_nodes = True
    tree = world.node_tree
    coord, split, remap, ramp = (tree.nodes.new(n) for n in (
        "ShaderNodeTexCoord", "ShaderNodeSeparateXYZ", "ShaderNodeMapRange", "ShaderNodeValToRGB"))
    remap.inputs[1].default_value, remap.inputs[2].default_value = -1, 1
    tree.links.new(coord.outputs["Generated"], split.inputs[0])
    tree.links.new(split.outputs[2], remap.inputs[0])
    tree.links.new(remap.outputs[0], ramp.inputs[0])
    tree.links.new(ramp.outputs[0], tree.nodes["Background"].inputs[0])
    ramp.color_ramp.elements[0].color = (floor_tone, floor_tone, floor_tone * 1.05, 1)
    ramp.color_ramp.elements[1].color = (0.95, 0.95, 1, 1)
    tree.nodes["Background"].inputs[1].default_value = 0.8


def use_metal():
    preferences = bpy.context.preferences.addons["cycles"].preferences
    preferences.compute_device_type = "METAL"
    preferences.get_devices()
    for device in preferences.devices:
        device.use = True


def render(name, build, pixels, zoom, samples, camera_at, target, scale=1.0, floor_tone=0.3, ortho=None, angle=None, out=OUT):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    build()
    light_scene(scale, floor_tone)
    camera = bpy.data.cameras.new("camera")
    holder = link("camera", camera)
    holder.location = camera_at
    look_at(holder, target)
    scene.camera = holder
    if ortho:
        camera.type, camera.ortho_scale = "ORTHO", ortho
    else:
        camera.sensor_fit, camera.angle_y = "VERTICAL", angle

    use_metal()
    r = scene.render
    r.engine, r.film_transparent = "CYCLES", True
    r.resolution_x, r.resolution_y = pixels[0] * zoom, pixels[1] * zoom
    r.image_settings.file_format, r.image_settings.color_mode = "PNG", "RGBA"
    r.filepath = str(out / f"{name}.png")
    cycles = scene.cycles
    cycles.device, cycles.samples, cycles.use_denoising = "GPU", samples, True
    cycles.film_transparent_glass = True
    cycles.max_bounces, cycles.transmission_bounces, cycles.transparent_max_bounces = 24, 20, 20
    scene.view_settings.view_transform = "Khronos PBR Neutral"
    bpy.ops.render.render(write_still=True)


def main():
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    OUT.mkdir(exist_ok=True)
    builders = {"lipstick": build_lipstick, "eyeshadow": build_eyeshadow, "foundation": build_foundation}
    for shade in json.loads(SHADES.read_text())["shades"]:
        for item, build in builders.items():
            name = f"{item}_{shade['shadeId']}"
            if not wanted or item in wanted or name in wanted:
                render(name, lambda: build(shade["color"]), ITEM_PX, ITEM_ZOOM, 128,
                       (0.08, -30, 7), (0.08, 0, -0.05), ortho=6.6)
    if not wanted or "collector" in wanted:
        red = json.loads(SHADES.read_text())["shades"][0]["color"]
        render("collector", lambda: build_collector(red), ITEM_PX, ITEM_ZOOM, 128, (0.08, -30, 7), (0.08, 0, -0.05), ortho=6.6)
    if not wanted or "box" in wanted:
        # 轻微透视，露出格子内壁。盒口平面离镜头 60，正好对齐 72×170 pt。
        render("box", build_box, BOX_PX, BOX_ZOOM, 256, (0, -61.8, 0), (0, 0, 0),
               scale=2.6, floor_tone=0.45, angle=2 * math.atan(19.4 / 2 / 60))


if __name__ == "__main__":
    main()
