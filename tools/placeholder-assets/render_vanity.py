"""用 Blender 渲染梳妆台页的台面、托盘和 4 件物品，存到 renders/，再由 generate.py 导出。

    Blender -b -P tools/placeholder-assets/render_vanity.py -- [名称，不写则全部]

单位：1 = 10 pt。台面是 Z = 0 的水平面，镜头从正面俯视 25 度，用正交投影，物品摆在哪里大小都不变。
"""
import math
import sys
from pathlib import Path

import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))
from render_3d import area_light, cylinder, linear, link, material, plate, render  # noqa: E402

ELEVATION = math.radians(25)
DISTANCE = 60

# 场景和单件的画布，单位 pt。单件画布里台面接触点在 (55, 108)。
SCENE = (358, 240)
ITEM = (110, 140)
ITEM_BASE = 108


def screen_to_table(x, y):
    """场景画布上的一点（原点左上）对应的台面坐标。"""
    return (x - SCENE[0] / 2) / 10, (SCENE[1] / 2 - y) / 10 / math.sin(ELEVATION)


def shoot(name, build, size, samples, center_z=0.0, catcher=False):
    """center_z 是画面中心对准的高度。catcher 为 True 时，台面只留下物品的投影。"""
    def scene():
        build()
        if catcher:
            bpy.ops.mesh.primitive_plane_add(size=60)
            bpy.context.object.is_shadow_catcher = True

    offset = (0, -DISTANCE * math.cos(ELEVATION), DISTANCE * math.sin(ELEVATION) + center_z)
    render(name, scene, size, 6 if size == ITEM else 3, samples, offset, (0, 0, center_z), scale=2.2, floor_tone=0.5,
           ortho=max(size) / 10)


def group(before, location=(0, 0, 0), rotation=(0, 0, 0), scale=1.0):
    """把 before 之后新建的物体作为一组摆放。灯光不动。"""
    holder = link("group", None)
    for o in list(bpy.data.objects):
        if o not in before and o is not holder and o.parent is None and o.type != "LIGHT":
            o.parent = holder
    holder.location, holder.rotation_euler, holder.scale = location, rotation, (scale,) * 3


def heart(size, mat):
    curve = bpy.data.curves.new("heart", "CURVE")
    curve.dimensions, curve.fill_mode, curve.extrude = "2D", "BOTH", 0.03
    spline = curve.splines.new("POLY")
    points = [2 * math.pi * i / 80 for i in range(80)]
    spline.points.add(len(points) - 1)
    spline.use_cyclic_u = True
    for p, t in zip(spline.points, points):
        x = 16 * math.sin(t) ** 3
        y = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
        p.co = (x / 32 * size, y / 32 * size, 0, 1)
    curve.materials.append(mat)
    o = link("heart", curve)
    o.rotation_euler.x = math.pi / 2
    return o


# ---------- 4 件物品 ----------

def build_lipstick():
    from render_3d import build_collector
    before = set(bpy.data.objects)
    build_collector("#C41E3A")
    group(before, (0, 0, 4.2), (0, -math.pi / 2, 0), 1.4)
    heart(1.9, material("mark", linear("#FFF9F2"), Roughness=0.4)).location = (0, -2.14, 2.6)


def build_brush_holder():
    acrylic = material("acrylic", (0.97, 0.985, 1, 1), Roughness=0.02, IOR=1.49, Transmission_Weight=1.0)
    gold = material("gold", linear("#E2B96F"), Metallic=1.0, Roughness=0.2)
    before = set(bpy.data.objects)
    cylinder("cup", 0, 5.4, 2.5, 0.25, acrylic)
    hole = cylinder("hole", 0.7, 6.5, 2.1, 0.2, acrylic)
    hole.hide_render = True
    cut = bpy.data.objects["cup"].modifiers.new("cut", "BOOLEAN")
    cut.object, cut.operation, cut.solver = hole, "DIFFERENCE", "EXACT"
    group(before, rotation=(0, -math.pi / 2, 0))
    brushes = [(-1.0, 0.3, -9, 0, "#B76E79", "#6E4A43", 0.95, 1.5, 0), (0.9, 0.5, 8, 0, "#F3E6DA", "#D9A79C", 0.8, 1.35, 0.5),
               (0.0, -0.7, -1, 3, "#3A2A2C", "#8C5A4B", 0.55, 1.05, -0.8), (1.2, -0.6, 14, 2, "#B76E79", "#4A3330", 0.4, 0.8, -1.4)]
    for x, y, lean, tip, handle_color, hair_color, width, length, raise_by in brushes:
        handle = material("handle", linear(handle_color), Roughness=0.2, Coat_Weight=1.0)
        hair = material("hair", linear(hair_color), Roughness=0.9, Sheen_Weight=0.6)
        before = set(bpy.data.objects)
        cylinder("handle", 0, 5.6 + raise_by, 0.26, 0.12, handle, segments=48)
        cylinder("ferrule", 5.5 + raise_by, 6.7 + raise_by, 0.34, 0.04, gold, segments=48)
        bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=24, radius=1)
        head = bpy.context.object
        head.scale, head.location.x = (length, width, width), 6.6 + raise_by + length * 0.75
        head.data.materials.append(hair)
        bpy.ops.object.shade_smooth()
        group(before, (x * 0.7, y, 0.9), (math.radians(tip), math.radians(-90 + lean), 0))


def build_eyeshadow():
    shell = material("shell", linear("#DDBFAE"), Roughness=0.16, Coat_Weight=1.0, Coat_Roughness=0.04)
    gold = material("gold", linear("#E2B96F"), Metallic=1.0, Roughness=0.2)
    mirror = material("mirror", linear("#F3EEEA"), Metallic=0.85, Roughness=0.12)
    before = set(bpy.data.objects)
    plate("base", [(8.6, 6.4, 0.7, 0)], 0.7, 0.14, 0, shell)
    for i, color in enumerate(("#C41E3A", "#C4A484", "#C08081", "#E07A5F", "#8E3A4D", "#8B6B7A")):
        x, z = (i % 3 - 1) * 2.6, 1.35 - (i // 3) * 2.7
        for name, size, y, mat in (("rim", 2.4, -0.33, gold), ("pan", 2.2, -0.37, None)):
            mat = mat or material("powder", linear(color), Roughness=0.95, Specular_IOR_Level=0.1)
            pan = plate(name, [(size, size, 0.3, 0)], 0.1, 0.03, y, mat)
            pan.location.x, pan.location.z = x, z
    clasp = plate("clasp", [(1.3, 0.5, 0.16, -3.2)], 0.6, 0.08, 0, gold)
    group(before, (0, -2.4, 0.4), (-math.pi / 2, 0, 0))
    before = set(bpy.data.objects)
    plate("lid", [(8.6, 6.0, 0.7, 3.0)], 0.5, 0.12, 0, shell)
    plate("mirror trim", [(7.7, 5.1, 0.45, 3.0)], 0.1, 0.03, -0.24, gold)
    plate("mirror", [(7.4, 4.8, 0.36, 3.0)], 0.1, 0.03, -0.27, mirror)
    group(before, (0, 0.9, 0.7), (math.radians(-14), 0, 0))


def build_foundation():
    from render_3d import build_foundation as build
    before = set(bpy.data.objects)
    build("#B76E79")
    group(before, (0, 0, 4.4), (0, math.pi / 2, 0), 1.4)


# ---------- 台面和托盘 ----------

def table(mat, edge):
    """台面从墙根一直到画布底部上方，前沿露出厚度。"""
    wall = material("wall", linear("#DCCFC6"), Roughness=0.9)
    back, front = screen_to_table(0, 96)[1], screen_to_table(0, 226)[1]
    bpy.ops.mesh.primitive_plane_add(size=90, location=(0, back, 0), rotation=(math.pi / 2, 0, 0))
    bpy.context.object.data.materials.append(wall)
    top = plate("top", [(60, back - front, 0.3, 0)], 1.1, 0.16, 0, mat)
    top.rotation_euler.x, top.location = 0, (0, (back + front) / 2, -0.55)
    trim = plate("edge", [(60, 0.22, 0.1, -0.9)], 0.2, 0.05, front - 0.02, edge)
    trim.location.z = 0.2
    # 墙上的一面圆镜，给背景一点层次。
    gold = material("frame", linear("#D9B277"), Metallic=1.0, Roughness=0.25)
    glass = material("glass", linear("#EDE6E0"), Metallic=0.6, Roughness=0.25)
    for name, radius, y, m in (("frame", 5.6, 0.2, gold), ("glass", 5.25, 0.32, glass)):
        disc = plate(name, [(2 * radius, 2 * radius, radius - 0.001, 0)], 0.2, 0.05, 0, m)
        disc.location = (-4.4, back - y, 6.2)


def build_table_classic():
    table(material("lacquer", linear("#EADFD3"), Roughness=0.28, Coat_Weight=0.6, Coat_Roughness=0.1),
          material("edge", linear("#CBB6A3"), Roughness=0.4))


def build_table_marble():
    marble = material("marble", (0.9, 0.89, 0.88, 1), Roughness=0.12, Coat_Weight=1.0, Coat_Roughness=0.03)
    tree = marble.node_tree
    coord, warp, veins, ramp = (tree.nodes.new(n) for n in (
        "ShaderNodeTexCoord", "ShaderNodeTexNoise", "ShaderNodeTexWave", "ShaderNodeValToRGB"))
    warp.inputs["Scale"].default_value, warp.inputs["Detail"].default_value = 0.09, 6
    veins.inputs["Scale"].default_value, veins.inputs["Distortion"].default_value = 0.045, 14
    veins.inputs["Detail"].default_value, veins.inputs["Detail Scale"].default_value = 6, 0.8
    veins.bands_direction = "DIAGONAL"
    tree.links.new(coord.outputs["Object"], veins.inputs["Vector"])
    tree.links.new(veins.outputs["Fac"], ramp.inputs[0])
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = 0.0, (*linear("#8F8A88")[:3], 1)
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = 0.22, (*linear("#F1EEEA")[:3], 1)
    middle = ramp.color_ramp.elements.new(0.06)
    middle.color = (*linear("#C9C3BE")[:3], 1)
    tree.links.new(ramp.outputs[0], tree.nodes["Principled BSDF"].inputs["Base Color"])
    table(marble, material("edge", linear("#E2B96F"), Metallic=1.0, Roughness=0.2))


def build_tray():
    velvet = material("velvet", linear("#8E3A4D"), Roughness=1.0, Specular_IOR_Level=0.05, Sheen_Weight=1.0, Sheen_Roughness=0.35)
    gold = material("gold", linear("#E2B96F"), Metallic=1.0, Roughness=0.2)
    (_, back), (_, front) = screen_to_table(0, 138), screen_to_table(0, 222)
    width, depth = 25.2, back - front
    center = screen_to_table(138, 0)[0], (back + front) / 2
    outline = (width, depth, 1.6, 0)
    for name, rects, height, z, mat in (
            ("pad", [outline], 0.3, 0.15, velvet),
            ("rim", [outline, (width - 0.7, depth - 0.7, 1.3, 0)], 0.9, 0.45, gold)):
        o = plate(name, rects, height, 0.1, 0, mat)
        o.rotation_euler.x, o.location = 0, (*center, z)


def main():
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    lift = (ITEM_BASE - ITEM[1] / 2) / 10 / math.cos(ELEVATION)
    for name, build in (("lipstick", build_lipstick), ("brush_holder", build_brush_holder),
                        ("eyeshadow", build_eyeshadow), ("foundation", build_foundation)):
        if not wanted or name in wanted:
            shoot(f"vanity_{name}", build, ITEM, 160, lift, True)
            shoot(f"vanity_{name}_shape", build, ITEM, 16, lift)
    for name, build in (("table_classic", build_table_classic), ("table_marble", build_table_marble)):
        if not wanted or name in wanted:
            shoot(name, build, SCENE, 160)
    if not wanted or "tray" in wanted:
        shoot("tray_velvet", build_tray, SCENE, 160, 0, True)


if __name__ == "__main__":
    main()
