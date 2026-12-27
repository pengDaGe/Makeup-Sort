# Makeup Sort

美妆收纳排序小游戏仓库。Unity 工程在 `MakeupSort/`，当前已完成到开发计划里程碑 11 的代码部分：规则引擎、关卡工具、30 关数据、带动画音效的关卡页、第一版页面，以及存档、金币账本、iCloud 备份、文案表、隐藏色号、撤回、提示和加空盒续关、眼影盘和粉底液主题关、里程碑解锁，可以换外观的梳妆台、卖金币包的商店，以及英语、简体中文、德语、法语和日语界面。真实购买、iCloud 找回、求解时的流畅度和三种物品的听感还要在真机上验收，其中购买要先在 App Store Connect 建好商品和沙盒账号。德语、法语和日语译文是初稿，上架前要由母语者校对。下一段是里程碑 12：内容与验收。

产品范围与验收以产品文档为准。30 关全部免费，收入来自金币包；金币、解锁物品和内购的规则见产品文档第 11 节。目前通关能拿到金币，可以花在撤回、提示、加空盒和外观上，不够时会打开商店。编辑器里用的是内购 SDK 自带的假商店，价格固定显示 $0.01，点购买会弹出 Buy / Cancel。调试包的设置页可以直接加金币。界面跟随系统语言，不支持的语言显示英文。

## 文档入口

- [产品文档](product/美妆收纳-产品文档.md)：产品需求原文，作为范围与验收依据
- [开发技术文档](docs/开发技术文档.md)：工程、规则、关卡、存档、金币与内购、验收
- [Design.md](Design.md)：视觉、UI、动效、音效与无障碍
- [商店资料](docs/商店资料.md)：五种语言的 App Store 文字和金币包名称
- [Agent.md](Agent.md)：编码代理说明
- [开发计划](docs/开发计划.md)：实现顺序与每段通过标准

## 工程

- 编辑器：Unity `6000.7.1f1`
- 打开 `MakeupSort/`
- 启动场景：`Assets/MakeupSort/Scenes/Boot.unity`，点 Play 即可玩。进度会保存，用菜单 `Makeup Sort/Clear Save` 清除
- 金币数值和金币包商品 ID：`Assets/MakeupSort/Config/economy.json`
- 分析事件：还没接分析服务，调试包写进日志，搜 `[analytics]` 可以看到
- 界面文字：`Assets/MakeupSort/Config/strings.json`，代码里不写死文字。菜单 `Makeup Sort/Language/` 可以在编辑器里切换五种语言。中文和日文要在译文里用 `\n` 写好换行
- 中文和日文字体：只含文案表用到的字。改了中文或日文文案后，跑 `python3 tools/fonts/build_fonts.py`（需要 fontTools，首次运行会下载 Noto 原字体）重新生成，漏跑时测试会报缺字
- 关卡文件：`Assets/MakeupSort/Levels/`，由 `Assets/MakeupSort/Config/level_table.json` 生成
- 关卡工具：菜单 `Makeup Sort/` 下，可预览、改盘、重新生成和校验
- 美术和音效：`Art/` 与 `Audio/` 由脚本导出。改图案、投影，或更换 `tools/placeholder-assets/recordings/` 里的音效录音后，跑 `python3 tools/placeholder-assets/generate.py`（需要 numpy 和 Pillow）；改色值或造型，先用 Blender 5.3 跑 `Blender -b -P tools/placeholder-assets/render_3d.py` 重新渲染 `renders/`，梳妆台的台面、托盘和物品对应同目录的 `render_vanity.py`，背景对应 `render_background.py`。眼影盘、粉底液、刷具筒和金币到账的声音，以及商店的三档金币图，暂由 `generate.py` 合成。换正式资源时覆盖同名文件
- 真机工程：用 `-executeMethod MakeupSort.Editor.ProjectSetup.BuildIosDevice` 导出到 `MakeupSort/Builds/iOS-Device/`，再用 Xcode 打开 `Unity-iPhone.xcodeproj` 签名运行。每次导出都会覆盖整个目录，不要在里面手工改代码。iCloud 能力、内购能力和支持的语言在导出时自动写入
- 测试：Edit Mode 覆盖规则、求解器、关卡数据、存档、金币账本和备份合并，Play Mode 覆盖页面流、购买流程、关卡页点击、动画、声音和震动时机，并按五种语言逐页检查版面。设置环境变量 `MAKEUPSORT_SHOTS` 为一个目录再跑 `LanguageLayoutTests`，会存下每种语言每一页的截图，可以交给译文校对。测试使用临时存档，不影响试玩进度
