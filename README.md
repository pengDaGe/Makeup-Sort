# Makeup Sort

美妆收纳排序小游戏仓库。Unity 工程在 `MakeupSort/`，当前已完成到开发计划里程碑 6：规则引擎、关卡工具、30 关数据、带动画音效的关卡页，以及首页、设置、How to Play 等第一版页面。下一段是里程碑 7：存档、金币账本、iCloud 备份和文案表，并取消旧的付费门。

产品范围与验收以产品文档为准。30 关全部免费，收入来自金币包；金币、解锁物品和内购的规则见产品文档第 11 节。第一版还包括问号隐藏色号和五种界面语言，目前代码里都还没有，界面只有英文。

## 文档入口

- [产品文档](product/美妆收纳-产品文档.md)：产品需求原文，作为范围与验收依据
- [开发技术文档](docs/开发技术文档.md)：工程、规则、关卡、存档、金币与内购、验收
- [Design.md](Design.md)：视觉、UI、动效、音效与无障碍
- [Agent.md](Agent.md)：编码代理说明
- [开发计划](docs/开发计划.md)：实现顺序与每段通过标准

## 工程

- 编辑器：Unity `6000.7.1f1`
- 打开 `MakeupSort/`
- 启动场景：`Assets/MakeupSort/Scenes/Boot.unity`，点 Play 即可玩。进度只在本次运行内保留
- 代码里还留着旧方案的付费锁定，里程碑 7 会删掉。在此之前要玩第 11 关以后，把场景里 `App` 的 `Owns Full Game` 打勾
- 关卡文件：`Assets/MakeupSort/Levels/`，由 `Assets/MakeupSort/Config/level_table.json` 生成
- 关卡工具：菜单 `Makeup Sort/` 下，可预览、改盘、重新生成和校验
- 美术和音效：`Art/` 与 `Audio/` 由脚本导出。改图案、投影，或更换 `tools/placeholder-assets/recordings/` 里的音效录音后，跑 `python3 tools/placeholder-assets/generate.py`（需要 numpy 和 Pillow）；改色值或造型，先用 Blender 5.3 跑 `Blender -b -P tools/placeholder-assets/render_3d.py` 重新渲染 `renders/`，背景对应的是同目录的 `render_background.py`。换正式资源时覆盖同名文件
- 真机工程：用 `-executeMethod MakeupSort.Editor.ProjectSetup.BuildIosDevice` 导出到 `MakeupSort/Builds/iOS-Device/`，再用 Xcode 打开 `Unity-iPhone.xcodeproj` 签名运行。每次导出都会覆盖整个目录，不要在里面手工改代码
- 测试：Edit Mode 覆盖规则、求解器和关卡数据，Play Mode 覆盖关卡页点击、动画、声音和震动时机
