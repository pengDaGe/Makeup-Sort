#!/usr/bin/env python3
"""生成 App Store 产品页标题和搜索结果的创意图。

尺寸和安全区来自 Apple《Creative assets specifications》：
- 通用图 5244 × 2950，安全区 1402 × 962，原点 (1921, 660)
- 标题 3840 × 1646，安全区 1646 × 661，原点 (1097, 493)
- 搜索结果 3840 × 2560 与 1920 × 1280，最大尺寸的安全区 2168 × 1030，原点 (836, 765)

画面用游戏里的收纳盒和化妆品贴图。关键内容放在安全区内。输出 PNG，不含透明通道。
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "MakeupSort/Assets/MakeupSort/Art"
OUT = ROOT / "store/creative"

TOP = (248, 226, 219)
BOTTOM = (232, 190, 182)
PATTERNS = {
    1: "heart",
    2: "bar",
    3: "dot",
    4: "triangle",
    5: "diamond",
    6: "square",
    7: "double_line",
    8: "star",
}
# 贴图像素。与 BoxView、ItemView 的 3 倍图一致。
BOX = (288, 582)
ITEM = (186, 114)
MARGIN, PADDING, SLOT = 36, 15, 120


def background(width, height):
    canvas = Image.new("RGB", (width, height))
    draw = ImageDraw.Draw(canvas)
    for y in range(height):
        t = y / max(height - 1, 1)
        color = tuple(round(TOP[i] + (BOTTOM[i] - TOP[i]) * t) for i in range(3))
        draw.line((0, y, width, y), fill=color)
    glow = Image.new("L", (width, height), 0)
    ImageDraw.Draw(glow).ellipse(
        (width * 0.18, height * 0.08, width * 0.82, height * 0.78), fill=70
    )
    canvas.paste((255, 246, 240), mask=glow.filter(ImageFilter.GaussianBlur(width * 0.04)))
    return canvas


def sprite(name):
    return Image.open(ART / name).convert("RGBA")


def scaled(image, scale):
    size = (max(1, round(image.width * scale)), max(1, round(image.height * scale)))
    return image.resize(size, Image.LANCZOS)


def item_image(kind, shade, hidden=False):
    if hidden:
        return sprite(f"{kind}_hidden.png")
    return sprite(f"{kind}_{PATTERNS[shade]}.png")


def paste(canvas, image, x, y):
    canvas.paste(image, (round(x), round(y)), image)


def draw_box(canvas, x, y, scale, slots, kind="lipstick"):
    """slots 从盒底到盒顶。None 是空格，整数是色号，'?' 是隐藏色号。"""
    back = scaled(sprite("box_back.png"), scale)
    front = scaled(sprite("box_front.png"), scale)
    shadow = Image.new("RGBA", back.size, (0, 0, 0, 0))
    shadow.paste((96, 48, 52, 70), mask=back.getchannel("A"))
    paste(canvas, shadow.filter(ImageFilter.GaussianBlur(10 * scale)), x, y + 8 * scale)
    paste(canvas, back, x, y)
    item_w, item_h = round(ITEM[0] * scale), round(ITEM[1] * scale)
    for index, slot in enumerate(slots):
        if slot is None:
            continue
        hidden = slot == "?"
        shade = 1 if hidden else slot
        piece = scaled(item_image(kind, shade, hidden), scale)
        cx = x + BOX[0] * scale / 2
        cy = y + (BOX[1] - (MARGIN + PADDING + (index + 0.5) * SLOT)) * scale
        paste(canvas, piece, cx - item_w / 2, cy - item_h / 2)
    paste(canvas, front, x, y)


def fit_scale(safe, count, lifted):
    """盒子和上方那支口红都留在安全区里，四周再空出一点。"""
    _, _, sw, sh = safe
    usable_w, usable_h = sw - 48, sh - 36
    lift = ITEM[1] * 0.85 if lifted else 0
    by_height = usable_h / (BOX[1] + lift)
    by_width = usable_w / (count * BOX[0] + (count - 1) * 28)
    return min(by_height, by_width)


def board(canvas, safe, boxes, lifted=None):
    """把一排盒子放进安全区。lifted 是 (盒子序号, 色号)，画在盒子上方。"""
    sx, sy, sw, sh = safe
    scale = fit_scale(safe, len(boxes), lifted)
    gap = 28 * scale
    box_w, box_h = BOX[0] * scale, BOX[1] * scale
    lift = ITEM[1] * scale * 0.85 if lifted else 0
    total = len(boxes) * box_w + (len(boxes) - 1) * gap
    left = sx + (sw - total) / 2
    top = sy + (sh - box_h - lift) / 2 + lift
    for i, slots in enumerate(boxes):
        draw_box(canvas, left + i * (box_w + gap), top, scale, slots)
    if lifted:
        index, shade = lifted
        piece = scaled(item_image("lipstick", shade), scale)
        cx = left + index * (box_w + gap) + box_w / 2
        paste(canvas, piece, cx - piece.width / 2, top - piece.height * 0.82)


def decorate(canvas, placements):
    """安全区外的陪衬。裁切后可以不完整。"""
    for name, x, y, scale, angle in placements:
        piece = scaled(sprite(name), scale).rotate(angle, expand=True, resample=Image.BICUBIC)
        paste(canvas, piece, x, y)


def save(canvas, path):
    path.parent.mkdir(parents=True, exist_ok=True)
    canvas.convert("RGB").save(path, "PNG")
    print(path, canvas.size)


def universal():
    width, height = 5244, 2950
    canvas = background(width, height)
    decorate(canvas, [
        ("lipstick_triangle.png", 180, 980, 3.4, 18),
        ("lipstick_star.png", 4300, 1680, 3.6, -16),
        ("eyeshadow_heart.png", 420, 1900, 3.2, -12),
        ("foundation_bar.png", 4480, 720, 3.0, 14),
    ])
    board(
        canvas,
        (1921, 660, 1402, 962),
        [
            [1, 1, 4, 2],
            [4, 4, None, None],
            [1, 1, None, None],
        ],
        lifted=(2, 1),
    )
    save(canvas, OUT / "universal-5244x2950.png")


def header():
    width, height = 3840, 1646
    canvas = background(width, height)
    decorate(canvas, [
        ("lipstick_diamond.png", 620, 280, 2.2, 20),
        ("lipstick_star.png", 2920, 980, 2.3, -18),
        ("eyeshadow_dot.png", 680, 1080, 2.0, -8),
        ("foundation_triangle.png", 2860, 300, 2.0, 10),
    ])
    board(
        canvas,
        (1097, 493, 1646, 661),
        [
            [1, 4, 2, 1],
            [4, 4, 2, None],
            [1, 1, 1, None],
            [2, 2, None, None],
        ],
        lifted=(2, 1),
    )
    save(canvas, OUT / "header-3840x1646.png")


def search(width, height, name):
    canvas = background(width, height)
    ratio = width / 3840
    safe = tuple(round(v * ratio) for v in (836, 765, 2168, 1030))
    decorate(canvas, [
        ("lipstick_star.png", 520 * ratio, 460 * ratio, 2.6 * ratio, 16),
        ("eyeshadow_heart.png", 2920 * ratio, 1680 * ratio, 2.4 * ratio, -14),
        ("foundation_triangle.png", 560 * ratio, 1820 * ratio, 2.3 * ratio, 8),
        ("lipstick_hidden.png", 2880 * ratio, 400 * ratio, 2.4 * ratio, -10),
    ])
    board(
        canvas,
        safe,
        [
            [8, 5, "?", 3],
            [4, 4, 6, None],
            [1, 1, 1, None],
            [2, None, None, None],
        ],
        lifted=(2, 1),
    )
    save(canvas, OUT / name)


def main():
    universal()
    header()
    search(3840, 2560, "search-3840x2560.png")
    search(1920, 1280, "search-1920x1280.png")


if __name__ == "__main__":
    main()
