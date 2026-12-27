#!/usr/bin/env python3
"""生成简体中文和日文界面字体，写到 Assets/MakeupSort/Fonts/。

每种语言一套 Medium 和 SemiBold。拉丁字母、数字和货币符号取自 Montserrat，
其余只保留 strings.json 里用到的字，取自 Noto Sans SC / JP。改过文案后要重新运行。
依赖：pip install fonttools。Noto 原字体约 27 MB，首次运行时下载到 .cache/，不入库。
"""
import json
import urllib.parse
import urllib.request
from pathlib import Path

from fontTools import merge, subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "MakeupSort/Assets/MakeupSort"
FONTS = ASSETS / "Fonts"
CACHE = Path(__file__).resolve().parent / ".cache"
SOURCE = "https://raw.githubusercontent.com/google/fonts/{commit}/ofl/{folder}/{file}"

LANGUAGES = {
    "zh-Hans": ("SC", "a85815a42757630ce188fdad368c2dfc444d4773", "notosanssc", "NotoSansSC[wght].ttf"),
    "ja": ("JP", "66a36c8c94b1a5d992ee4e7f392fccfe4945767c", "notosansjp", "NotoSansJP[wght].ttf"),
}
WEIGHTS = {"Medium": 500, "SemiBold": 600}

# 价格由商店给出，拉丁字母、标点和货币符号整段保留。全角 ￥ 只有 Noto 有。
LATIN = [*range(0x20, 0x250), *range(0x2010, 0x2050), *range(0x20A0, 0x20C0)]
ALWAYS_CJK = "￥"

# 行高比 Montserrat 的 1.219 多 15%，上下按汉字字面居中。
ASCENT, DESCENT = 1061, -341


def download(commit, folder, file):
    path = CACHE / f"{commit[:8]}-{file}"
    if not path.exists():
        CACHE.mkdir(exist_ok=True)
        url = SOURCE.format(commit=commit, folder=folder, file=urllib.parse.quote(file))
        path.write_bytes(urllib.request.urlopen(url).read())
    return path


def keep(font, codepoints):
    """只留这些字。Unity 的文本组件不用字距和替换表，连同微调指令一起去掉。"""
    options = subset.Options(layout_features=[], hinting=False, notdef_outline=True, name_IDs=[], drop_tables=[
        "GSUB", "GPOS", "GDEF", "BASE", "STAT", "vhea", "vmtx", "VORG", "DSIG", "gasp", "meta"])
    subsetter = subset.Subsetter(options)
    subsetter.populate(unicodes=codepoints)
    subsetter.subset(font)
    return font


def build(language, texts):
    suffix, commit, folder, file = LANGUAGES[language]
    source = download(commit, folder, file)
    for style, weight in WEIGHTS.items():
        latin = TTFont(FONTS / f"Montserrat-{style}.ttf")
        latin_codes = set(LATIN) & set(latin.getBestCmap())
        cjk = instancer.instantiateVariableFont(TTFont(source), {"wght": weight})
        needed = {ord(c) for c in texts + ALWAYS_CJK if not c.isspace()} - latin_codes
        missing = needed - set(cjk.getBestCmap())
        if missing:
            raise SystemExit(f"{language} 缺字：{''.join(map(chr, sorted(missing)))}")

        parts = []
        for name, font, codes in (("latin", latin, latin_codes), ("cjk", cjk, needed)):
            parts.append(CACHE / f"{suffix}-{style}-{name}.ttf")
            keep(font, codes).save(parts[-1])

        merged = merge.Merger().merge([str(part) for part in parts])
        family = f"Makeup Sort Sans {suffix}"
        name = merged["name"]
        name.names = []
        for name_id, value in {
            0: "Copyright 2011 The Montserrat Project Authors. (c) 2014-2021 Adobe (http://www.adobe.com/).",
            1: f"{family} {style}", 2: "Regular", 4: f"{family} {style}", 6: f"MakeupSortSans{suffix}-{style}",
            13: "This Font Software is licensed under the SIL Open Font License, Version 1.1.",
            14: "https://openfontlicense.org", 16: family, 17: style,
        }.items():
            name.setName(value, name_id, 3, 1, 0x409)

        hhea, os2 = merged["hhea"], merged["OS/2"]
        hhea.ascent = os2.sTypoAscender = os2.usWinAscent = ASCENT
        hhea.descent = os2.sTypoDescender = DESCENT
        hhea.lineGap = os2.sTypoLineGap = 0
        os2.usWinDescent = -DESCENT
        os2.usWeightClass = weight
        merged["head"].created = merged["head"].modified = 0
        merged.recalcTimestamp = False
        output = FONTS / f"MakeupSortSans{suffix}-{style}.ttf"
        merged.save(output)
        for part in parts:
            part.unlink()
        print(f"{output.name}：{len(needed)} 个汉字和假名等，{output.stat().st_size // 1024} KB")


def main():
    strings = json.loads((ASSETS / "Config/strings.json").read_text(encoding="utf-8"))
    for language in LANGUAGES:
        build(language, "".join(entry[language] for entry in strings.values()))


if __name__ == "__main__":
    main()
