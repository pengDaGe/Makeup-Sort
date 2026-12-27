"""用 Blender 渲染 App 图标，直接写到 AppIcon/app_icon.png（1024 × 1024，不带透明通道）。

    Blender -b -P tools/placeholder-assets/render_icon.py -- [采样数，默认 256]

三支竖放的口红插在亚克力收纳盒里。缩到 60 像素时只剩轮廓和颜色，所以物品少、对比大、不放文字。
圆角由系统裁切，画面铺满整个方形。
"""
import math
import sys
from pathlib import Path

import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))
from render_3d import area_light, build_lipstick, linear, link, look_at, material, plate, use_metal  # noqa: E402
from render_vanity import group, heart  # noqa: E402

OUT = Path(__file__).resolve().parents[2] / "MakeupSort/Assets/MakeupSort/AppIcon/app_icon.png"
SIZE = 1024


def lipstick(x, color, scale):
    """竖放在盒底上，管身比游戏里的横放版拉长一点。"""
    before = set(bpy.data.objects)
    build_lipstick(color)
    length = scale * 1.28
    group(before, (x, 0, 0.5 + 3 * length), (0, -math.pi / 2, 0), scale)
    bpy.data.objects["group"].scale.x = length
    bpy.data.objects["group"].name = "placed"


def tray():
    """前后两块透明板加一个厚底，口红从里面探出来。"""
    acrylic = material("acrylic", (0.98, 0.985, 1, 1), Roughness=0.02, IOR=1.3, Transmission_Weight=1.0)
    edge = material("edge", linear("#FFFFFF"), Roughness=0.15, Emission_Strength=0.35)
    edge.node_tree.nodes["Principled BSDF"].inputs["Emission Color"].default_value = (1, 1, 1, 1)
    plate("front", [(13.2, 4.6, 0.9, 2.3)], 0.35, 0.12, -2.5, acrylic)
    plate("front edge", [(13.2, 4.6, 0.9, 2.3), (12.8, 4.2, 0.72, 2.3)], 0.16, 0.05, -2.7, edge)
    plate("back", [(13.2, 5.6, 0.9, 2.8)], 0.35, 0.12, 2.4, acrylic)
    base = material("base", linear("#FFF6F2"), Roughness=0.25, Coat_Weight=1.0)
    floor = plate("floor", [(13.0, 4.9, 0.6, 0)], 0.5, 0.14, 0, base)
    floor.rotation_euler.x, floor.location.z = 0, 0.25


def backdrop():
    """从台面弯到墙面的整块背景，上浅下深。"""
    blush = material("blush", linear("#F1CFC8"), Roughness=0.85)
    profile = [(-30, 0), (9, 0)] + [(9 + 8 * math.sin(math.radians(a)), 8 - 8 * math.cos(math.radians(a))) for a in range(6, 91, 6)] + [(17, 60)]
    mesh = bpy.data.meshes.new("backdrop")
    verts = [(x, y, z) for y, z in profile for x in (-60, 60)]
    mesh.from_pydata(verts, [], [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(profile) - 1)])
    mesh.materials.append(blush)
    for polygon in mesh.polygons:
        polygon.use_smooth = True
    link("backdrop", mesh)


def main():
    samples = int(sys.argv[sys.argv.index("--") + 1]) if "--" in sys.argv else 256
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    backdrop()
    tray()
    # 口红自带的长条灯会照到旁边的口红上，先建物体再把它们删掉，统一布光。
    lipstick(-4.05, "#E07A5F", 1.27)
    lipstick(0.0, "#C41E3A", 1.5)
    lipstick(4.05, "#8E3A4D", 1.27)
    for o in [o for o in bpy.data.objects if o.type == "LIGHT"]:
        bpy.data.objects.remove(o)
    heart(2.5, material("mark", linear("#FFF9F2"), Roughness=0.4)).location = (0, -2.3, 6.05)

    area_light((-14, -18, 24), (0, 0, 5), 12, 9, 7500, (1, 0.97, 0.94))
    area_light((0, -34, 9), (0, 0, 5), 22, 22, 3800, glossy=False)
    area_light((-10, -16, 8), (0, 0, 6), 2.2, 16, 1500)
    area_light((15, -8, 14), (0, 0, 6), 5, 12, 1800, (1, 0.92, 0.9))
    world = bpy.data.worlds.new("world")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (1, 0.93, 0.91, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.45

    camera = bpy.data.cameras.new("camera")
    holder = link("camera", camera)
    holder.location = (0, -60, 17)
    look_at(holder, (0, 0, 6.0))
    camera.angle = 2 * math.atan(8.0 / 60)
    scene.camera = holder
    use_metal()
    r = scene.render
    r.engine, r.resolution_x, r.resolution_y = "CYCLES", SIZE, SIZE
    r.image_settings.file_format, r.image_settings.color_mode = "PNG", "RGB"
    r.filepath = str(OUT)
    cycles = scene.cycles
    cycles.device, cycles.samples, cycles.use_denoising = "GPU", samples, True
    cycles.max_bounces, cycles.transmission_bounces, cycles.transparent_max_bounces = 24, 20, 20
    scene.view_settings.view_transform = "Khronos PBR Neutral"
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    main()
