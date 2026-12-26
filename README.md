# Makeup Sort

美妆收纳排序小游戏仓库。Unity 工程在 `MakeupSort/`，当前已完成到开发计划里程碑 5：规则引擎、关卡工具、30 关数据，以及带动画、音效和震动的关卡页。

产品范围与验收以产品文档为准。

## 文档入口

- [产品文档](product/美妆收纳-产品文档.md)：产品需求原文，作为范围与验收依据
- [开发技术文档](docs/开发技术文档.md)：工程、规则、关卡、存档、买断与验收
- [Design.md](Design.md)：视觉、UI、动效、音效与无障碍
- [Agent.md](Agent.md)：编码代理说明
- [开发计划](docs/开发计划.md)：实现顺序与每段通过标准

## 工程

- 编辑器：Unity `6000.7.1f1`
- 打开 `MakeupSort/`
- 启动场景：`Assets/MakeupSort/Scenes/Boot.unity`，点 Play 即可玩。从哪一关开始由 `LevelPage` 的 `Start Level Id` 决定
- 音效、震动和更快移动的开关暂时在 `LevelPage` 的 `Settings` 里，正式设置页在里程碑 6
- 关卡文件：`Assets/MakeupSort/Levels/`，由 `Assets/MakeupSort/Config/level_table.json` 生成
- 关卡工具：菜单 `Makeup Sort/` 下，可预览、改盘、重新生成和校验
- 美术和音效：`Art/` 与 `Audio/` 由脚本导出。改图案、投影，或更换 `tools/placeholder-assets/recordings/` 里的音效录音后，跑 `python3 tools/placeholder-assets/generate.py`（需要 numpy 和 Pillow）；改色值或造型，先用 Blender 5.3 跑 `Blender -b -P tools/placeholder-assets/render_3d.py` 重新渲染 `renders/`，背景对应的是同目录的 `render_background.py`。换正式资源时覆盖同名文件
- 测试：Edit Mode 覆盖规则、求解器和关卡数据，Play Mode 覆盖关卡页点击、动画、声音和震动时机
