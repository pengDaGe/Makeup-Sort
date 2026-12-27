#!/usr/bin/env python3
"""生成第一版素材：三种物品、亚克力盒、梳妆台、特效贴图和音效。

物品和盒子的立体图来自 renders/，由 render_3d.py 用 Blender 渲染，梳妆台由 render_vanity.py、背景由 render_background.py 渲染；
本脚本叠加图案和投影并缩到切图尺寸。
口红的音效从 recordings/ 的原始录音裁剪而来，换录音后要核对 CUTS 里的取用范围。眼影盘、粉底液、刷具筒和金币的声音暂由本脚本合成。
依赖 numpy 和 Pillow。改图案、投影或音效后重跑本脚本即可，改色值或造型要先重跑 render_3d.py：
    python3 tools/placeholder-assets/generate.py
正式美术和音频入库后，用同名文件覆盖 Art/ 和 Audio/ 下的产物。
"""
import json
import math
import wave
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

ASSETS = Path(__file__).resolve().parents[2] / "MakeupSort/Assets/MakeupSort"
ART = ASSETS / "Art"
AUDIO = ASSETS / "Audio"
RENDERS = Path(__file__).resolve().parent / "renders"
RECORDINGS = Path(__file__).resolve().parent / "recordings"

SCALE = 3          # 每 pt 的像素数，与导入设置的 300 PPU 对应
WHITE = (1.0, 1.0, 1.0)
INK = (0.17, 0.13, 0.13)


# ---------- 绘图基础。坐标单位都是 pt，原点在左上，y 向下 ----------

class Canvas:
    def __init__(self, width, height):
        self.w, self.h = width, height
        ys, xs = np.mgrid[0:round(height * SCALE), 0:round(width * SCALE)]
        self.x = (xs + 0.5) / SCALE
        self.y = (ys + 0.5) / SCALE
        self.rgb = np.zeros(self.x.shape + (3,))
        self.a = np.zeros(self.x.shape)

    def paint(self, color, alpha):
        """按普通 alpha 混合叠一层。color 可以是 RGB，也可以是逐像素数组。"""
        alpha = np.clip(alpha, 0, 1)
        color = np.broadcast_to(np.asarray(color, float), self.rgb.shape)
        out = alpha + self.a * (1 - alpha)
        weight = np.divide(alpha, out, out=np.zeros_like(out), where=out > 0)[..., None]
        self.rgb = color * weight + self.rgb * (1 - weight)
        self.a = out

    def save(self, name):
        data = np.dstack([np.clip(self.rgb, 0, 1), np.clip(self.a, 0, 1)])
        path = ART / f"{name}.png"
        Image.fromarray((data * 255 + 0.5).astype(np.uint8)).save(path, optimize=True)


def round_rect(c, left, top, right, bottom, radius):
    """圆角矩形的有符号距离，内部为负。"""
    qx = np.abs(c.x - (left + right) / 2) - (right - left) / 2 + radius
    qy = np.abs(c.y - (top + bottom) / 2) - (bottom - top) / 2 + radius
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - radius


def fill(distance, soft=0.0):
    """距离转覆盖率。soft 为 0 时只做抗锯齿。"""
    width = max(soft, 1 / SCALE)
    t = np.clip(0.5 - distance / width, 0, 1)
    return t * t * (3 - 2 * t) if soft else t


def band(value, center, width):
    return np.exp(-((value - center) / width) ** 2)


def polygon(c, points):
    """凸多边形的有符号距离近似：到各边距离的最大值。points 顺时针（屏幕坐标）。"""
    result = np.full(c.x.shape, -1e9)
    for (x0, y0), (x1, y1) in zip(points, points[1:] + points[:1]):
        length = math.hypot(x1 - x0, y1 - y0)
        result = np.maximum(result, ((y1 - y0) * (c.x - x0) - (x1 - x0) * (c.y - y0)) / length)
    return result


# ---------- 图案。与 Design.md 第 8.4 节对应 ----------

def pattern_distance(c, pattern, cx, cy, size):
    def pts(*xy):
        return [(cx + (xy[i] - 0.5) * size, cy + (xy[i + 1] - 0.5) * size) for i in range(0, len(xy), 2)]

    def circle(x, y, r):
        return np.hypot(c.x - cx - (x - 0.5) * size, c.y - cy - (y - 0.5) * size) - r * size

    def box(x0, y0, x1, y1, r=0.04):
        return round_rect(c, cx + (x0 - 0.5) * size, cy + (y0 - 0.5) * size,
                          cx + (x1 - 0.5) * size, cy + (y1 - 0.5) * size, r * size)

    if pattern == "pattern_heart":
        return np.minimum.reduce([circle(0.29, 0.33, 0.25), circle(0.71, 0.33, 0.25),
                                  polygon(c, pts(0.5, 0.2, 0.9, 0.49, 0.5, 0.96, 0.1, 0.49))])
    if pattern == "pattern_bar":
        return box(0.1, 0.38, 0.9, 0.62)
    if pattern == "pattern_dot":
        return circle(0.5, 0.5, 0.3)
    if pattern == "pattern_triangle":
        return polygon(c, pts(0.5, 0.1, 0.92, 0.84, 0.08, 0.84))
    if pattern == "pattern_diamond":
        return polygon(c, pts(0.5, 0.02, 0.84, 0.5, 0.5, 0.98, 0.16, 0.5))
    if pattern == "pattern_square":
        return box(0.18, 0.18, 0.82, 0.82)
    if pattern == "pattern_double_line":
        return np.minimum(box(0.2, 0.08, 0.4, 0.92), box(0.6, 0.08, 0.8, 0.92))
    if pattern == "pattern_star":
        result = np.full(c.x.shape, 1e9)
        for i in range(5):
            def at(turn, r):
                angle = turn / 5 * 2 * math.pi
                return 0.5 + math.sin(angle) * r, 0.54 - math.cos(angle) * r
            result = np.minimum(result, polygon(c, pts(0.5, 0.54, *at(i - 0.5, 0.21), *at(i, 0.52), *at(i + 0.5, 0.21))))
        # 各瓣外扩一点互相重叠，盖住拼接处的抗锯齿缝。
        return result - 0.35
    raise ValueError(f"不认识图案 {pattern}")


# ---------- 口红。横放：左边是带图案的色号管身，中间金属环，右边斜切膏体 ----------

LIP_W, LIP_H = 62, 38


def load_render(name, width, height):
    """读取 render_3d.py 的渲染图并缩到 width×height pt 的切图，返回 RGB 和不透明度。"""
    image = Image.open(RENDERS / f"{name}.png").convert("RGBa")
    image = image.resize((width * SCALE, height * SCALE), Image.LANCZOS)
    data = np.asarray(image.convert("RGBA")) / 255
    return data[..., :3], data[..., 3]


def soften(alpha, radius):
    """高斯模糊，radius 单位为 pt。"""
    image = Image.fromarray((alpha * 255).astype(np.uint8))
    return np.asarray(image.filter(ImageFilter.GaussianBlur(radius * SCALE))) / 255


def offset(alpha, dx, dy):
    """平移，单位为 pt。移出画布的部分丢弃。"""
    dx, dy = round(dx * SCALE), round(dy * SCALE)
    return np.pad(alpha, ((dy, 0), (dx, 0)))[:alpha.shape[0], :alpha.shape[1]]


# 三种物品的图案中心和大小。口红印在管身，眼影盘印在粉面，粉底液印在瓶盖。
MARKS = {"lipstick": (20.6, 19.4, 18), "eyeshadow": (30.2, 19.6, 18), "foundation": (15.2, 19.4, 18)}


def draw_item(item, shade, render=None, name=None):
    """色盲辅助开启时，图案带深色描边，灰度和浅色号上都能看清；关闭时去掉描边，图案变淡。"""
    rgb, alpha = load_render(render or f"{item}_{shade['shadeId']}", LIP_W, LIP_H)
    name = name or f"{item}_{shade['patternId'][len('pattern_'):]}"
    for suffix, outline, body in (("", 0.5, 1.0), ("_soft", 0.0, 0.78)):
        c = Canvas(LIP_W, LIP_H)
        c.paint(INK, 0.42 * soften(offset(alpha, 1.2, 2.4), 1.3))
        c.paint(rgb, alpha)
        mark = pattern_distance(c, shade["patternId"], *MARKS[item])
        c.paint(INK, outline * fill(mark - 1.1, 0.9) * alpha)
        c.paint((1.0, 0.99, 0.97), body * fill(mark))
        c.save(name + suffix)


def draw_item_mask(item):
    """闪光遮罩：物品外形的纯白图。"""
    c = Canvas(LIP_W, LIP_H)
    c.paint(WHITE, load_render(f"{item}_1", LIP_W, LIP_H)[1])
    c.save(f"{item}_mask")


def draw_hidden_lipstick():
    """问号遮盖：沿用口红外形，换成中性暖灰，正中一个 “?”。8 个色号共用这一张。"""
    from PIL import ImageDraw, ImageFont

    rgb, alpha = load_render("lipstick_1", LIP_W, LIP_H)
    shade = rgb.mean(axis=2, keepdims=True)
    grey = np.array([0xA7, 0x9F, 0x96]) / 255
    body = grey * (0.72 + 0.28 * shade)
    c = Canvas(LIP_W, LIP_H)
    c.paint(INK, 0.42 * soften(offset(alpha, 1.2, 2.4), 1.3))
    c.paint(body, alpha)
    c.save("lipstick_hidden")

    image = Image.open(ART / "lipstick_hidden.png").convert("RGBA")
    draw = ImageDraw.Draw(image)
    font = ImageFont.truetype(str(ASSETS / "Fonts/Montserrat-SemiBold.ttf"), 22 * SCALE)
    text = "?"
    box = draw.textbbox((0, 0), text, font=font)
    x = (image.width - (box[2] - box[0])) / 2 - box[0]
    y = (image.height - (box[3] - box[1])) / 2 - box[1] - SCALE
    draw.text((x, y), text, font=font, fill=(0xFF, 0xFC, 0xF8, 255))
    image.save(ART / "lipstick_hidden.png", optimize=True)


# ---------- 亚克力盒。四周留 12 pt 给投影和光晕 ----------

MARGIN, BOX_W, BOX_H, BOX_R = 12, 72, 170, 14
PADDING, SLOT = 5, 40


def box_canvas():
    c = Canvas(BOX_W + 2 * MARGIN, BOX_H + 2 * MARGIN)
    d = round_rect(c, MARGIN, MARGIN, MARGIN + BOX_W, MARGIN + BOX_H, BOX_R)
    # 边框法线与左上光源的夹角：左上为正，右下为负。
    gy, gx = np.gradient(d, 1 / SCALE)
    facing = -(gx + gy) / math.sqrt(2)
    return c, d, facing


# 金边两款的亮部和暗部。
CHAMPAGNE = ((0xF8, 0xE6, 0xBE), (0xA8, 0x7C, 0x40))
ROSE_GOLD = ((0xF6, 0xCF, 0xC6), (0xA0, 0x58, 0x5C))


def draw_box():
    """盒框画在物品前面，格子内壁、底色和投影画在物品后面。金边款只换盒框，高透款两张都换。"""
    draw_box_back("box_back", 0.34, 1.0)
    draw_box_back("box_back_clear", 0.12, 0.6)
    draw_box_front("box_front")
    draw_box_front("box_front_clear", clear=True)
    draw_box_front("box_front_champagne", trim=CHAMPAGNE)
    draw_box_front("box_front_rose_gold", trim=ROSE_GOLD)


def box_slots(c):
    return np.minimum.reduce([round_rect(c, MARGIN + 4, y + 1, MARGIN + BOX_W - 4, y + SLOT - 1, 7)
                              for y in (MARGIN + PADDING + i * SLOT for i in range(4))])


def draw_box_back(name, tint, wall):
    rgb, alpha = load_render("box", BOX_W + 2 * MARGIN, BOX_H + 2 * MARGIN)
    c, d, _ = box_canvas()
    shape = fill(d)
    c.paint(INK, 0.36 * soften(offset(shape, 2, 4), 2.2) * (1 - shape))
    c.paint(WHITE, tint * shape)
    c.paint(rgb, wall * alpha * fill(box_slots(c)))
    c.save(name)


def draw_box_front(name, clear=False, trim=None):
    """盒框略微提白，10 盒同屏时线条不抢物品。"""
    rgb, alpha = load_render("box", BOX_W + 2 * MARGIN, BOX_H + 2 * MARGIN)
    c, d, facing = box_canvas()
    slots = box_slots(c)
    c.paint(rgb * 0.72 + 0.28, (0.5 if clear else 1.0) * alpha * (1 - fill(slots)))
    if clear:
        # 盒身更透，靠亮边撑住外形和格子线。
        c.paint(WHITE, 0.8 * fill(np.abs(slots - 0.4) - 0.4) * fill(d + 1))
    if trim:
        light, dark = (np.array(tone) / 255 for tone in trim)
        c.paint(dark + (light - dark) * np.clip(0.5 + 0.5 * facing, 0, 1)[..., None], fill(np.abs(d + 1.5) - 1.5))
        c.paint(light, 0.8 * fill(np.abs(d + 1.2) - 0.3) * np.clip(facing, 0, 1))
        c.paint(dark, 0.45 * fill(np.abs(slots - 0.3) - 0.3) * fill(d + 3))
    rim = fill(np.abs(d + 0.9) - 0.7)
    if not trim:
        c.paint(WHITE, (1.0 if clear else 0.75) * rim * np.clip(facing, 0, 1))
        c.paint(INK, 0.22 * rim * np.clip(-facing, 0, 1))
    c.save(name)


def draw_box_overlays():
    c, d, _ = box_canvas()
    c.paint(WHITE, fill(np.abs(d) - 1.0))
    c.save("box_ring")

    c, d, _ = box_canvas()
    c.paint(WHITE, np.exp(-np.abs(d) / 3.0) * fill(d - 11, 4) * 0.95 + 0.22 * fill(d))
    c.save("box_glow")


def draw_effects():
    c = Canvas(66, 22)
    r = np.hypot((c.x - 33) / 33, (c.y - 11) / 11)
    c.paint(INK, 0.42 * np.clip(1 - r, 0, 1) ** 1.2)
    c.save("item_shadow")

    c = Canvas(60, 170)
    t = (c.x - 30 + (c.y - 85) * 0.18) / 13
    edge = np.clip(np.minimum(c.x, 60 - c.x) / 6, 0, 1)
    c.paint(WHITE, 0.8 * np.exp(-t ** 2) * edge)
    c.save("sweep")

    # 解锁弹层里物品背后的柔光。
    c = Canvas(128, 128)
    c.paint(WHITE, np.clip(1 - np.hypot(c.x - 64, c.y - 64) / 64, 0, 1) ** 1.8)
    c.save("halo")

    c = Canvas(16, 16)
    x, y = np.abs(c.x - 8) / 8, np.abs(c.y - 8) / 8
    star = np.clip(1 - (np.sqrt(x) + np.sqrt(y)), 0, 1) * 3
    c.paint(WHITE, star + 0.55 * np.exp(-(x * x + y * y) * 9))
    c.save("sparkle")

    c = Canvas(40, 40)
    c.paint(WHITE, fill(round_rect(c, 0, 0, 40, 40, 16)))
    c.save("rounded")

    c = Canvas(40, 40)
    c.paint(WHITE, fill(np.abs(round_rect(c, 0.9, 0.9, 39.1, 39.1, 15.1)) - 0.8))
    c.save("rounded_ring")

    # 按钮和面板的投影，四周留 12 pt 给模糊。
    c = Canvas(64, 64)
    c.paint(WHITE, fill(round_rect(c, 12, 12, 52, 52, 16), 14))
    c.save("soft_shadow")


# ---------- 图标。24×24 pt 白色线条，颜色在客户端里给。金币自带颜色 ----------

def segment(c, x0, y0, x1, y1, half_width):
    """圆头线段的有符号距离。"""
    dx, dy = x1 - x0, y1 - y0
    t = np.clip(((c.x - x0) * dx + (c.y - y0) * dy) / (dx * dx + dy * dy), 0, 1)
    return np.hypot(c.x - x0 - t * dx, c.y - y0 - t * dy) - half_width


def draw_icons():
    def save(name, shape):
        c = Canvas(24, 24)
        c.paint(WHITE, fill(shape(c)))
        c.save(f"icon_{name}")

    def polar(c):
        return np.hypot(c.x - 12, c.y - 12), np.arctan2(c.y - 12, c.x - 12)

    def settings(c):
        radius, angle = polar(c)
        teeth = 7.6 + 1.9 * np.clip(0.5 + 1.6 * np.cos(8 * angle), 0, 1)
        return np.maximum(radius - teeth, 3.4 - radius)

    def restart(c):
        radius, angle = polar(c)
        # 右上留一个缺口，缺口处接箭头。
        gap = np.abs((angle + math.pi / 4 + math.pi) % (2 * math.pi) - math.pi) * radius
        ring = np.maximum(np.abs(radius - 7.2) - 1.05, 3.4 - gap)
        return np.minimum(ring, polygon(c, [(12.6, 0.9), (18.4, 4.9), (12.6, 8.9)]))

    def lock(c):
        shackle = np.maximum(np.abs(np.hypot(c.x - 12, c.y - 9.2) - 4.1) - 1.05, c.y - 9.2)
        legs = np.minimum(segment(c, 7.9, 9.2, 7.9, 12, 1.05), segment(c, 16.1, 9.2, 16.1, 12, 1.05))
        return np.minimum.reduce([round_rect(c, 5, 11, 19, 21, 2.6), shackle, legs])

    def gift(c):
        bow = np.minimum(np.abs(np.hypot((c.x - 8.6) / 1.25, c.y - 5.4) - 2.3), np.abs(np.hypot((c.x - 15.4) / 1.25, c.y - 5.4) - 2.3)) - 0.85
        gap = 0.7 - np.abs(c.x - 12)
        lid = np.maximum(round_rect(c, 3, 8.2, 21, 12.2, 1.2), gap)
        box = np.maximum(round_rect(c, 4.4, 13.2, 19.6, 21.4, 1.6), gap)
        return np.minimum.reduce([bow, lid, box])

    save("back", lambda c: np.minimum(segment(c, 14.8, 5.5, 8.6, 12, 1.2), segment(c, 8.6, 12, 14.8, 18.5, 1.2)))
    save("check", lambda c: np.minimum(segment(c, 5.5, 12.6, 10.2, 17.2, 1.5), segment(c, 10.2, 17.2, 18.8, 7.2, 1.5)))
    save("settings", settings)
    save("restart", restart)
    save("lock", lock)
    save("gift", gift)
    # 撤回：向左的回转箭头。提示：化妆镜。
    save("undo", lambda c: np.minimum(
        np.maximum(np.abs(np.hypot(c.x - 12.4, c.y - 12.6) - 6.2) - 1.05, 8.2 - c.x),
        polygon(c, [(4.2, 8.4), (10.4, 4.6), (10.4, 12.2)])))
    save("hint", lambda c: np.minimum(
        np.abs(np.hypot(c.x - 12, c.y - 10.4) - 6.4) - 1.05,
        round_rect(c, 10.6, 16.2, 13.4, 21.4, 1.2)))
    # 梳妆台：圆镜立在带抽屉的台子上。
    save("vanity", lambda c: np.minimum.reduce([
        np.abs(np.hypot(c.x - 12, c.y - 7.6) - 5.0) - 0.95,
        segment(c, 3.4, 14.6, 20.6, 14.6, 1.05), segment(c, 5.2, 14.6, 5.2, 21.2, 1.0), segment(c, 18.8, 14.6, 18.8, 21.2, 1.0),
        segment(c, 10.4, 17.8, 13.6, 17.8, 0.85)]))
    # 商店：购物袋。加号：实心圆里镂空。
    save("shop", lambda c: np.minimum(
        np.maximum(round_rect(c, 4, 8, 20, 21.4, 2.8), 1.0 - np.abs(np.maximum(np.abs(np.hypot(c.x - 12, c.y - 11.4) - 3.4), 11.4 - c.y))),
        np.maximum(np.abs(np.hypot(c.x - 12, c.y - 7.4) - 3.9) - 1.0, c.y - 8)))
    save("plus", lambda c: np.maximum(np.hypot(c.x - 12, c.y - 12) - 11.4,
                                      -np.minimum(segment(c, 6.8, 12, 17.2, 12, 1.35), segment(c, 12, 6.8, 12, 17.2, 1.35))))
    draw_coin()


GOLD, GOLD_EDGE = (0xD4 / 255, 0xAF / 255, 0x77 / 255), (0x8C / 255, 0x5A / 255, 0x62 / 255)
GOLD_LIGHT = (0.98, 0.91, 0.76)
PACK_W, PACK_H = 124, 92


def draw_coin():
    """Design.md 的 coin.gold：香槟金主体加深玫瑰描边，中间压一颗心。"""
    gold, edge = GOLD, GOLD_EDGE
    c = Canvas(24, 24)
    radius = np.hypot(c.x - 12, c.y - 12)
    c.paint(edge, fill(radius - 11))
    c.paint(gold, fill(radius - 9.6))
    c.paint((0.98, 0.91, 0.76), fill(np.abs(radius - 8) - 0.45) * 0.9)
    c.paint(edge, fill(pattern_distance(c, "pattern_heart", 12, 12.2, 4.6)))
    c.save("icon_coin")


def coin_stack(c, cx, base, count, radius=15.0):
    """斜俯视的一摞金币，光从左上来。base 是最下面一枚的底边。"""
    tilt, thick = 0.42, 4.6
    shadow = np.hypot((c.x - cx - 2) / (radius + 4), (c.y - base + radius * tilt) / (radius * tilt + 3.5))
    c.paint(INK, np.clip(1.35 - shadow, 0, 0.35) * 0.55)
    for i in range(count):
        # 上下错开一点，不像一根柱子。
        x = cx + (0.0, 1.1, -0.8, 0.5, -0.3)[i % 5]
        y = base - radius * tilt - i * thick

        def ellipse(r, dy=0.0):
            return (np.hypot(c.x - x, (c.y - y - dy) / tilt) - r) * 0.7

        side = np.minimum(np.minimum(ellipse(radius), ellipse(radius, -thick)),
                          np.maximum(np.abs(c.x - x) - radius, np.maximum(y - thick - c.y, c.y - y)))
        light = np.clip(0.95 - 0.5 * np.abs((c.x - x) / radius + 0.35), 0.35, 1)[..., None]
        c.paint(GOLD_EDGE, fill(side - 0.5))
        c.paint(np.array(GOLD) * (0.62 + 0.5 * light), fill(side + 0.35))
        top = y - thick
        face = (np.hypot(c.x - x, (c.y - top) / tilt) - radius) * 0.7
        c.paint(np.array(GOLD) * 1.08, fill(face + 0.5))
        c.paint(GOLD_LIGHT, fill(np.abs(face + 2.4) - 0.45) * 0.9)


def coin_front(c, cx, cy, radius):
    """正面朝外、靠在前面的一枚，和余额图标同款。"""
    distance = np.hypot(c.x - cx, c.y - cy)
    c.paint(INK, np.clip(1.3 - np.hypot((c.x - cx - 1.5) / (radius + 2), (c.y - cy - radius) / 4.5), 0, 0.35) * 0.55)
    c.paint(GOLD_EDGE, fill(distance - radius))
    c.paint(np.array(GOLD) * np.clip(1.12 - 0.012 * (c.x - cx + c.y - cy), 0.8, 1.2)[..., None], fill(distance - radius * 0.88))
    c.paint(GOLD_LIGHT, fill(np.abs(distance - radius * 0.74) - 0.55) * 0.9)
    c.paint(GOLD_EDGE, fill(pattern_distance(c, "pattern_heart", cx, cy + 0.3, radius * 0.42)))


def draw_coin_packs():
    """商店三档：金币越来越多，后两档加上化妆盒。"""
    def add_palette(c, left, top, width):
        source = Image.open(ART / "vanity_eyeshadow.png")
        source = source.crop(source.getchannel("A").point(lambda a: 255 if a > 8 else 0).getbbox()).convert("RGBa")
        size = (round(width * SCALE), round(width * SCALE * source.height / source.width))
        data = np.asarray(source.resize(size, Image.LANCZOS).convert("RGBA")) / 255
        rgb, alpha = np.zeros(c.rgb.shape), np.zeros(c.a.shape)
        x, y = round(left * SCALE), round(top * SCALE)
        h, w = min(size[1], alpha.shape[0] - y), min(size[0], alpha.shape[1] - x)
        rgb[y:y + h, x:x + w], alpha[y:y + h, x:x + w] = data[:h, :w, :3], data[:h, :w, 3]
        c.paint(rgb, alpha)

    c = Canvas(PACK_W, PACK_H)
    coin_stack(c, 52, 74, 3, 18)
    coin_front(c, 80, 62, 14)
    c.save("coins_1")

    c = Canvas(PACK_W, PACK_H)
    add_palette(c, 28, 4, 70)
    coin_stack(c, 30, 76, 5)
    coin_stack(c, 95, 78, 3)
    coin_front(c, 62, 70, 12.5)
    c.save("coins_2")

    c = Canvas(PACK_W, PACK_H)
    add_palette(c, 25, 2, 74)
    coin_stack(c, 24, 70, 8, 13)
    coin_stack(c, 99, 70, 7, 13)
    coin_stack(c, 41, 82, 5, 13)
    coin_stack(c, 84, 84, 4, 13)
    coin_front(c, 63, 74, 12.5)
    c.save("coins_3")


# ---------- 梳妆台。由 render_vanity.py 渲染 ----------

SCENE_W, SCENE_H = 358, 240
VANITY_ITEMS = ("lipstick", "brush_holder", "eyeshadow", "foundation")


def save_image(name, rgb, alpha):
    data = np.dstack([np.clip(rgb, 0, 1), np.clip(alpha, 0, 1)])
    Image.fromarray((data * 255 + 0.5).astype(np.uint8)).save(ART / f"{name}.png", optimize=True)


def clean_shadow(rgb, alpha, solid):
    """投影层在画布边缘留有一点底灰，减掉并向四周淡出，拼到台面上看不出方框。solid 是物品本身的不透明度。"""
    h, w = alpha.shape
    ys, xs = np.mgrid[0:h, 0:w]
    edge = np.minimum.reduce([xs / w, 1 - xs / w, ys / h, 1 - ys / h])
    shadow = np.clip(alpha - 0.16, 0, 1) / 0.84 * np.clip(edge / 0.16, 0, 1)
    out = solid * alpha + (1 - solid) * shadow
    weight = solid[..., None]
    return rgb * weight + np.array(INK) * (1 - weight), out


def read_render(name):
    data = np.asarray(Image.open(RENDERS / f"{name}.png").convert("RGBA")) / 255
    return data[..., :3], data[..., 3]


def draw_vanity():
    """物品按 2 倍精度导出，解锁弹层里放大也清楚。shape 是未解锁时的剪影，颜色在客户端里给。"""
    for name in VANITY_ITEMS:
        rgb, alpha = read_render(f"vanity_{name}")
        solid = np.clip(read_render(f"vanity_{name}_shape")[1] * 4, 0, 1)
        save_image(f"vanity_{name}", *clean_shadow(rgb, alpha, solid))
        save_image(f"vanity_{name}_shape", np.ones_like(rgb), solid)

    c = Canvas(SCENE_W, SCENE_H)
    corners = fill(round_rect(c, 0, 0, SCENE_W, SCENE_H, 20))
    for name in ("table_classic", "table_marble"):
        save_image(name, read_render(name)[0], corners)
    rgb, alpha = read_render("tray_velvet")
    save_image("tray_velvet", *clean_shadow(rgb, alpha, np.clip((alpha - 0.9) * 20, 0, 1)))


THUMB = 84


def draw_style_thumbs():
    """外观列表里的缩略图。盒子放 4 件物品，看得出边框和格子线。"""
    def fit(image, width):
        return image.convert("RGBa").resize((width, round(image.height * width / image.width)), Image.LANCZOS).convert("RGBA")

    size = THUMB * SCALE
    for style, back, front in (("classic", "", ""), ("clear", "_clear", "_clear"), ("champagne", "", "_champagne"),
                               ("rose_gold", "", "_rose_gold")):
        box = Image.open(ART / f"box_back{back}.png").convert("RGBA")
        for i, pattern in enumerate(("bar", "heart", "heart")):
            item = Image.open(ART / f"lipstick_{pattern}.png").convert("RGBA")
            box.alpha_composite(item, ((MARGIN + 5) * SCALE, (MARGIN + PADDING + (3 - i) * SLOT + 1) * SCALE))
        box.alpha_composite(Image.open(ART / f"box_front{front}.png").convert("RGBA"))
        small = fit(box, round(box.width * 0.44))
        thumb = Image.new("RGBA", (size, size))
        thumb.alpha_composite(small.crop((0, max(0, (small.height - size) // 2), small.width, (small.height + size) // 2)),
                              ((size - small.width) // 2, max(0, (size - small.height) // 2)))
        thumb.save(ART / f"style_box_{style}.png", optimize=True)

    c = Canvas(THUMB, THUMB)
    marble = Image.open(ART / "table_marble.png").convert("RGB").crop((730, 300, 1070, 640)).resize((size, size), Image.LANCZOS)
    c.paint(np.asarray(marble) / 255, fill(round_rect(c, 8, 8, 76, 76, 14)))
    c.save("style_table_marble")
    tray = Image.open(ART / "tray_velvet.png").convert("RGBA").crop((15, 390, 813, 690))
    small = fit(tray, size)
    thumb = Image.new("RGBA", (size, size))
    thumb.alpha_composite(small, (0, (size - small.height) // 2))
    thumb.save(ART / "style_tray_velvet.png", optimize=True)


# ---------- How to Play 插图。直接用上面导出的口红和盒子拼成 ----------

GUIDE_W, GUIDE_H = 326, 236
ACCENT = (0xB7 / 255, 0x6E / 255, 0x79 / 255)
LIFT = 16


class Guide:
    def __init__(self, zoom=1.0):
        # zoom 小于 1 时画布按比例放大，最后整体缩小。
        self.zoom = zoom
        self.w, self.h = round(GUIDE_W / zoom), round(GUIDE_H / zoom)
        self.image = Image.new("RGBA", (self.w * SCALE, self.h * SCALE))

    def paste(self, name, x, y, alpha=1.0, tint=None):
        art = Image.open(ART / f"{name}.png").convert("RGBA")
        if tint:
            solid = Image.new("RGBA", art.size, tuple(round(v * 255) for v in tint) + (0,))
            solid.putalpha(art.getchannel("A"))
            art = solid
        if alpha < 1:
            art.putalpha(art.getchannel("A").point(lambda v: round(v * alpha)))
        self.image.alpha_composite(art, (round(x * SCALE), round(y * SCALE)))

    def box(self, x, y, content, raised=0, ghosts=(), ring=False):
        """左上角在 (x, y) 的一盒。raised 为顶部上浮件数，ghosts 为将要落入的位置。"""
        def slot(i):
            return x + 5, y + PADDING + (3 - i) * SLOT + 1
        self.paste("box_back", x - MARGIN, y - MARGIN)
        for i, pattern in enumerate(content[:len(content) - raised]):
            self.paste(f"lipstick_{pattern}", *slot(i))
        for i, pattern in enumerate(ghosts):
            left, top = slot(len(content) + i)
            self.paste(f"lipstick_{pattern}", left, top, 0.38)
        self.paste("box_front", x - MARGIN, y - MARGIN)
        if ring:
            self.paste("box_ring", x - MARGIN, y - MARGIN, tint=ACCENT)
        for i in range(len(content) - raised, len(content)):
            left, top = slot(i)
            self.paste(f"lipstick_{content[i]}", left, top - LIFT)

    def arrow(self, start, control, end):
        """二次贝塞尔箭头，与游戏里的移动弧线同方向。"""
        c = Canvas(self.w, self.h)
        points = [tuple((1 - t) ** 2 * a + 2 * t * (1 - t) * b + t * t * e for a, b, e in zip(start, control, end))
                  for t in np.linspace(0, 1, 25)]
        dx, dy = end[0] - control[0], end[1] - control[1]
        length = math.hypot(dx, dy)
        dx, dy = dx / length, dy / length
        shape = np.minimum.reduce([segment(c, *a, *b, 1.7) for a, b in zip(points[:-2], points[1:-1])])
        head = polygon(c, [(end[0] + dx * 5, end[1] + dy * 5),
                           (end[0] - dx * 6 - dy * 7, end[1] - dy * 6 + dx * 7),
                           (end[0] - dx * 6 + dy * 7, end[1] - dy * 6 - dx * 7)])
        c.paint(WHITE, 0.9 * fill(np.minimum(shape, head) - 1.6))
        c.paint(ACCENT, fill(np.minimum(shape, head)))
        layer = (np.dstack([c.rgb, c.a]) * 255 + 0.5).astype(np.uint8)
        self.image.alpha_composite(Image.fromarray(layer))

    def save(self, name):
        image = self.image.convert("RGBa").resize((GUIDE_W * SCALE, GUIDE_H * SCALE), Image.LANCZOS)
        image.convert("RGBA").save(ART / f"{name}.png", optimize=True)


def draw_guides():
    # 1：先拿起左盒顶部的两支，再落到右盒同色上。
    g = Guide()
    g.box(56, 52, ["diamond", "heart", "heart"], raised=2, ring=True)
    g.box(198, 52, ["bar", "heart"], ghosts=["heart", "heart"])
    g.arrow((132, 60), (170, 2), (218, 46))
    g.save("guide_1")

    # 2：裸色挡住了红色，先移到中间的空盒，右边的红色就能接上。
    g = Guide()
    g.box(26, 52, ["heart", "heart", "bar"], raised=1, ring=True)
    g.box(127, 52, [], ghosts=["bar"])
    g.box(228, 52, ["heart", "heart"])
    g.arrow((102, 76), (150, 10), (163, 156))
    g.save("guide_2")

    # 3：左边是移动前，右边是移动后。只过去一支，另一支留下。
    g = Guide(0.8)
    top = 74
    g.box(20, top, ["dot", "bar", "bar"], raised=2, ring=True)
    g.box(104, top, ["heart", "bar", "bar"], ghosts=["bar"])
    g.arrow((84, top + 4), (112, top - 46), (138, top - 4))
    g.arrow((190, top + 85), (203, top + 85), (216, top + 85))
    g.box(232, top, ["dot", "bar"])
    g.box(316, top, ["heart", "bar", "bar", "bar"])
    g.save("guide_3")


# 背景的平均色和明暗保留比例。整体偏亮，保证深色文字可读、透明盒子不发闷。
BACKGROUND_TONE, BACKGROUND_CONTRAST = (0xD3, 0xCD, 0xC5), 0.72


def draw_background():
    """给 render_background.py 的渲染图校色，并加极细颗粒，避免大面积渐变出现色带。"""
    image = np.asarray(Image.open(RENDERS / "background.png").convert("RGB")).astype(float)
    image = np.array(BACKGROUND_TONE) + (image - image.mean(axis=(0, 1))) * BACKGROUND_CONTRAST
    image += np.random.default_rng(7).normal(0, 1.1, image.shape[:2])[..., None]
    Image.fromarray(np.clip(image + 0.5, 0, 255).astype(np.uint8)).save(ART / "background.png", optimize=True)


# ---------- 音效 ----------

# recordings/ 里每段录音的取用范围（秒）、柔和限幅的力度和导出峰值。
# 限幅只压最尖的瞬间，让短促的声音整体更响；0 为不处理。
# 只留一次完整的声响，并裁掉开头空白，让声音和落入、震动对齐。
CUTS = {
    "pickup": (1.082, 1.200, 0, 0.80),        # 录音里有三声，取最后一声低而圆的「啵」
    "land": (0.006, 0.230, 0, 0.70),
    "box_complete": (0.284, 0.460, 3.0, 0.90),  # 跳过前面的轻触，从扣合开始
    "reject": (0.018, 0.260, 1.6, 0.90),
    "level_complete": (0.000, 1.200, 0, 0.55),
}


def save_wav(name, samples, peak, rate):
    samples = samples / np.abs(samples).max() * peak
    with wave.open(str(AUDIO / f"{name}.wav"), "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(rate)
        f.writeframes((samples * 32767).astype("<i2").tobytes())


def make_reveal():
    """揭晓：很轻的一声亮音。没有对应录音，先用短音顶上。"""
    rate = 48000
    t = np.arange(round(0.09 * rate)) / rate
    tone = np.sin(2 * math.pi * 1480 * t) * np.exp(-t / 0.028) + 0.35 * np.sin(2 * math.pi * 2220 * t) * np.exp(-t / 0.018)
    save_wav("reveal", tone * np.minimum(t / 0.001, 1), 0.28, rate)


def make_from_land():
    """撤回和加空盒没有对应录音，都从落入声变出来：前者倒放并压轻，后者放慢，听起来更沉。"""
    with wave.open(str(AUDIO / "land.wav")) as f:
        rate = f.getframerate()
        land = np.frombuffer(f.readframes(f.getnframes()), "<i2").astype(float)
    fade = round(0.01 * rate)
    back = land[:round(0.14 * rate)][::-1].copy()
    back[-fade:] *= np.linspace(1, 0, fade)
    save_wav("undo", back, 0.4, rate)
    slow = np.interp(np.arange(0, land.size - 1, 0.62), np.arange(land.size), land)
    save_wav("add_box", slow, 0.7, rate)


def modal(seconds, hits, rate=48000):
    """敲击声：每一下由几个衰减的音和一小段噪声叠成。hits 为 (起点秒, [(频率, 音量, 衰减秒)], 噪声音量, 噪声衰减, 噪声平滑)。"""
    total = np.zeros(round(seconds * rate))
    noise = np.random.default_rng(11)
    for start, tones, noise_level, noise_decay, smooth in hits:
        first = round(start * rate)
        t = np.arange(total.size - first) / rate
        attack = np.minimum(t / 0.0006, 1)
        for frequency, level, decay in tones:
            total[first:] += level * attack * np.sin(2 * math.pi * frequency * t) * np.exp(-t / decay)
        hiss = np.convolve(noise.normal(0, 1, t.size), np.ones(smooth) / math.sqrt(smooth), "same")
        total[first:] += noise_level * attack * hiss * np.exp(-t / noise_decay)
    return total * np.minimum((np.arange(total.size)[::-1]) / (0.01 * rate), 1)


def make_theme_sounds():
    """眼影盘、粉底液和刷具筒。三种落入声的音高、长短和亮度都拉开，闭眼也能分。"""
    rate = 48000
    # 眼影盘：又短又脆的两小声，像磁吸扣吸住。
    save_wav("eyeshadow_pickup", modal(0.05, [(0, [(2300, 0.6, 0.005), (3900, 0.3, 0.003)], 0.12, 0.002, 1)]), 0.45, rate)
    save_wav("eyeshadow_land", modal(0.1, [
        (0, [(2750, 0.8, 0.006), (4300, 0.55, 0.004), (6100, 0.3, 0.003)], 0.22, 0.0018, 1),
        (0.034, [(1850, 0.7, 0.008), (3300, 0.4, 0.005)], 0.12, 0.002, 1)]), 0.7, rate)
    save_wav("eyeshadow_box_complete", modal(0.2, [
        (0, [(1250, 0.45, 0.012), (2400, 0.3, 0.008)], 0.1, 0.004, 3),
        (0.07, [(980, 0.8, 0.018), (2100, 0.7, 0.012), (3700, 0.45, 0.007)], 0.25, 0.003, 1)]), 0.85, rate)
    # 粉底液：厚底玻璃放下，低而沉，只带一点玻璃亮音。
    save_wav("foundation_pickup", modal(0.09, [(0, [(1320, 0.4, 0.022), (3150, 0.22, 0.014)], 0.04, 0.003, 4)]), 0.4, rate)
    save_wav("foundation_land", modal(0.26, [
        (0, [(196, 1.0, 0.055), (392, 0.75, 0.042), (587, 0.4, 0.026), (1240, 0.24, 0.022), (2480, 0.2, 0.034)], 0.22, 0.006, 24)]), 0.8, rate)
    save_wav("foundation_box_complete", modal(0.34, [
        (0, [(1700, 0.12, 0.004)], 0.1, 0.006, 5), (0.045, [(1800, 0.14, 0.004)], 0.12, 0.006, 5),
        (0.09, [(1900, 0.16, 0.004)], 0.14, 0.006, 5),
        (0.15, [(262, 0.9, 0.05), (524, 0.7, 0.036), (1180, 0.35, 0.02), (2640, 0.12, 0.035)], 0.2, 0.005, 12)]), 0.85, rate)
    # 刷具筒：厚亚克力的一声磕碰。
    save_wav("brush_holder", modal(0.2, [
        (0, [(640, 0.8, 0.03), (1180, 0.7, 0.024), (2260, 0.35, 0.014)], 0.15, 0.003, 3),
        (0.055, [(700, 0.25, 0.02), (1290, 0.2, 0.016)], 0.04, 0.003, 3)]), 0.75, rate)


def make_coins():
    """金币到账：四枚小硬币依次落下，一声比一声亮。"""
    hits = [(i * 0.055, [(f, 0.5, 0.05), (f * 1.52, 0.32, 0.035), (f * 2.41, 0.16, 0.02)], 0.05, 0.002, 1)
            for i, f in enumerate((2050, 2300, 2580, 3070))]
    save_wav("coins", modal(0.42, hits), 0.5, 48000)


def make_click():
    """按钮点击：很轻、很短的一声「嗒」，比拿起声更高、更薄。"""
    rate = 48000
    t = np.arange(round(0.045 * rate)) / rate
    tap = np.sin(2 * math.pi * 1900 * t) * np.exp(-t / 0.005) + 0.5 * np.sin(2 * math.pi * 950 * t) * np.exp(-t / 0.009)
    save_wav("click", tap * np.minimum(t / 0.0008, 1) * np.linspace(1, 0, t.size), 0.35, rate)


def cut_recordings():
    for name, (start, end, drive, peak) in CUTS.items():
        with wave.open(str(RECORDINGS / f"{name}.wav")) as f:
            rate = f.getframerate()
            samples = np.frombuffer(f.readframes(f.getnframes()), "<i2").reshape(-1, f.getnchannels()).mean(axis=1)
        samples = samples[round(start * rate):round(end * rate)].copy()
        if drive:
            samples = np.tanh(samples / np.abs(samples).max() * drive)
        fade_in, fade_out = round(0.002 * rate), round(0.2 * samples.size)
        samples[:fade_in] *= np.linspace(0, 1, fade_in)
        samples[-fade_out:] *= np.linspace(1, 0, fade_out) ** 2
        save_wav(name, samples, peak, rate)


def main():
    ART.mkdir(exist_ok=True)
    AUDIO.mkdir(exist_ok=True)
    shades = json.loads((ASSETS / "Config/shade_table.json").read_text())["shades"]
    for item in MARKS:
        for shade in shades:
            draw_item(item, shade)
        draw_item_mask(item)
    draw_item("lipstick", shades[0], "collector", "lipstick_collector")
    draw_hidden_lipstick()
    draw_box()
    draw_box_overlays()
    draw_vanity()
    draw_style_thumbs()
    draw_effects()
    draw_icons()
    draw_coin_packs()
    draw_guides()
    draw_background()
    cut_recordings()
    make_theme_sounds()
    make_coins()
    make_click()
    make_reveal()
    make_from_land()


if __name__ == "__main__":
    main()
