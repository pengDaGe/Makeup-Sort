#!/usr/bin/env python3
"""生成第一版素材：口红、亚克力盒、特效贴图和音效。

口红和盒子的立体图来自 renders/，由 render_3d.py 用 Blender 渲染，背景由 render_background.py 渲染；本脚本叠加图案和投影并缩到切图尺寸。
音效从 recordings/ 的原始录音裁剪而来，换录音后要核对 CUTS 里的取用范围。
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


def draw_lipstick(shade):
    rgb, alpha = load_render(f"lipstick_{shade['shadeId']}", LIP_W, LIP_H)
    c = Canvas(LIP_W, LIP_H)
    c.paint(INK, 0.42 * soften(offset(alpha, 1.2, 2.4), 1.3))
    c.paint(rgb, alpha)

    # 图案：白色主体加深色描边，灰度和浅色号上都能看清。
    mark = pattern_distance(c, shade["patternId"], 20.6, 19.4, 18)
    c.paint(INK, 0.5 * fill(mark - 1.1, 0.9) * alpha)
    c.paint((1.0, 0.99, 0.97), fill(mark))
    c.save(f"lipstick_{shade['patternId'][len('pattern_'):]}")


def draw_lipstick_mask():
    c = Canvas(LIP_W, LIP_H)
    c.paint(WHITE, load_render("lipstick_1", LIP_W, LIP_H)[1])
    c.save("lipstick_mask")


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


def draw_box():
    """盒框画在口红前面，格子内壁、底色和投影画在口红后面。"""
    rgb, alpha = load_render("box", BOX_W + 2 * MARGIN, BOX_H + 2 * MARGIN)
    c, d, facing = box_canvas()
    slots = np.minimum.reduce([round_rect(c, MARGIN + 4, y + 1, MARGIN + BOX_W - 4, y + SLOT - 1, 7)
                               for y in (MARGIN + PADDING + i * SLOT for i in range(4))])
    frame = 1 - fill(slots)

    shape = fill(d)
    c.paint(INK, 0.36 * soften(offset(shape, 2, 4), 2.2) * (1 - shape))
    c.paint(WHITE, 0.34 * shape)
    c.paint(rgb, alpha * (1 - frame))
    c.save("box_back")

    # 盒框略微提白，10 盒同屏时线条不抢口红。
    c, d, facing = box_canvas()
    c.paint(rgb * 0.72 + 0.28, alpha * frame)
    rim = fill(np.abs(d + 0.9) - 0.7)
    c.paint(WHITE, 0.75 * rim * np.clip(facing, 0, 1))
    c.paint(INK, 0.22 * rim * np.clip(-facing, 0, 1))
    c.save("box_front")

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

    c = Canvas(16, 16)
    x, y = np.abs(c.x - 8) / 8, np.abs(c.y - 8) / 8
    star = np.clip(1 - (np.sqrt(x) + np.sqrt(y)), 0, 1) * 3
    c.paint(WHITE, star + 0.55 * np.exp(-(x * x + y * y) * 9))
    c.save("sparkle")

    c = Canvas(40, 40)
    c.paint(WHITE, fill(round_rect(c, 0, 0, 40, 40, 16)))
    c.save("rounded")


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
    for shade in json.loads((ASSETS / "Config/shade_table.json").read_text())["shades"]:
        draw_lipstick(shade)
    draw_lipstick_mask()
    draw_box()
    draw_effects()
    draw_background()
    cut_recordings()


if __name__ == "__main__":
    main()
