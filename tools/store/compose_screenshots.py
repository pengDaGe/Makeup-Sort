#!/usr/bin/env python3
"""把游戏画面配上文字，做成 App Store 截图。

用法：compose_screenshots.py <画面目录> <输出目录>
画面由 Play Mode 测试 StoreScreenshots 截取，文字取自 docs/商店资料.md 第 5 节。
输出按“尺寸/语言/顺序.jpg”存放。依赖：pip install pillow。中文和日文字体沿用 tools/fonts/.cache/，
没有时先运行 tools/fonts/build_fonts.py。
"""
import re
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[2]
CAPTIONS = ROOT / "docs/商店资料.md"
SERIF = ROOT / "MakeupSort/Assets/MakeupSort/Fonts/PlayfairDisplay-SemiBold.ttf"
NOTO = ROOT / "tools/fonts/.cache"

LANGUAGES = ["en", "zh-Hans", "de", "fr", "ja"]
SIZES = {"iphone-1320x2868": (1320, 2868), "iphone-1206x2622": (1206, 2622), "duo-outer-1398x2034": (1398, 2034), "duo-inner-2007x2853": (2007, 2853)}
# iPhone Duo 外屏右侧、内屏顶部留给状态区，画面里这一条是空的，裁掉。数值与 BootScene.GetSafeArea 相同。
STATUS_STRIP = {1398: (252, 0), 2007: (0, 246)}
SCENES = [["move"], ["hidden"], ["eyeshadow", "foundation"], ["vanity"], ["hint"]]

TOP_COLOR, BOTTOM_COLOR = (248, 226, 219), (232, 190, 182)
TEXT_COLOR = (43, 37, 40)
CAPTION_SHARE, BOTTOM_SHARE, TEXT_WIDTH = 0.155, 0.03, 0.88


def read_captions():
    """返回 {语言: [五句文字]}。"""
    section = CAPTIONS.read_text(encoding="utf-8").split("## 5.")[1].split("\n## ")[0]
    rows = [re.findall(r"`([^`]+)`", line) for line in section.splitlines() if re.match(r"\| \d", line)]
    if len(rows) != len(SCENES) or any(len(row) != len(LANGUAGES) for row in rows):
        sys.exit(f"{CAPTIONS} 第 5 节的表格应为 {len(SCENES)} 行、{len(LANGUAGES)} 种语言。")
    return {language: [row[i] for row in rows] for i, language in enumerate(LANGUAGES)}


def load_font(language, size):
    if language in ("zh-Hans", "ja"):
        suffix = "SC" if language == "zh-Hans" else "JP"
        font = ImageFont.truetype(str(next(NOTO.glob(f"*NotoSans{suffix}*.ttf"))), size)
        font.set_variation_by_axes([700])
        return font
    return ImageFont.truetype(str(SERIF), size)


def fit_font(language, texts, width, size):
    """同一语言的五张用同一字号，以最长的一句为准。"""
    while max(load_font(language, size).getlength(text) for text in texts) > width:
        size -= 2
    return load_font(language, size)


def background(width, height):
    column = Image.new("RGB", (1, height))
    for y in range(height):
        t = y / (height - 1)
        column.putpixel((0, y), tuple(round(a + (b - a) * t) for a, b in zip(TOP_COLOR, BOTTOM_COLOR)))
    return column.resize((width, height))


def paste_card(canvas, card, x, y):
    radius = round(canvas.width * 0.045)
    mask = Image.new("L", (card.width * 2, card.height * 2))
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, mask.width - 1, mask.height - 1), radius * 2, fill=255)
    mask = mask.resize(card.size, Image.LANCZOS)
    shadow = Image.new("L", canvas.size)
    shadow.paste(mask.point(lambda v: v * 70 // 255), (x, y + radius // 3))
    canvas.paste((96, 48, 52), (0, 0), shadow.filter(ImageFilter.GaussianBlur(radius * 0.5)))
    canvas.paste(card, (x, y), mask)


def open_shot(path):
    shot = Image.open(path).convert("RGB")
    right, top = STATUS_STRIP.get(shot.width, (0, 0))
    return shot.crop((0, top, shot.width - right, shot.height))


def crop_board(shot):
    """只留盘面，去掉顶栏和道具栏。"""
    ratio = shot.height / shot.width
    top, bottom = (0.205, 0.71) if ratio > 2 else (0.125, 0.785) if ratio > 1.5 else (0.1, 0.77)
    return shot.crop((0, round(shot.height * top), shot.width, round(shot.height * bottom)))


def compose(shots, caption, font, size):
    width, height = size
    canvas = background(width, height)
    top, gap = round(height * CAPTION_SHARE), round(height * 0.016)
    ImageDraw.Draw(canvas).text((width / 2, top * 0.53), caption, font=font, fill=TEXT_COLOR, anchor="mm")
    if len(shots) > 1:
        shots = [crop_board(shot) for shot in shots]
    space = (height - top - round(height * BOTTOM_SHARE) - gap * (len(shots) - 1)) // len(shots)
    y = top
    for shot in shots:
        scale = min(space / shot.height, 0.86 * width / shot.width)
        card = shot.resize((round(shot.width * scale), round(shot.height * scale)), Image.LANCZOS)
        paste_card(canvas, card, (width - card.width) // 2, y + (space - card.height) // 2)
        y += space + gap
    return canvas


def main():
    source, target = Path(sys.argv[1]), Path(sys.argv[2])
    captions = read_captions()
    for name, size in SIZES.items():
        for language in LANGUAGES:
            folder = target / name / language
            folder.mkdir(parents=True, exist_ok=True)
            font = fit_font(language, captions[language], size[0] * TEXT_WIDTH, round(size[0] * 0.085))
            for i, (scenes, caption) in enumerate(zip(SCENES, captions[language]), 1):
                shots = [open_shot(source / f"{language}-{size[0]}-{scene}.png") for scene in scenes]
                compose(shots, caption, font, size).save(folder / f"{i}.jpg", quality=92, subsampling=0)
    print(f"已生成 {len(SIZES) * len(LANGUAGES) * len(SCENES)} 张，在 {target}")


if __name__ == "__main__":
    main()
