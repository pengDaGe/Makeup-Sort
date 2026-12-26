using System;
using System.IO;
using System.Linq;
using MakeupSort.Core;
using UnityEditor;
using UnityEngine;

namespace MakeupSort.LevelTools
{
    /// <summary>
    /// 关卡工具窗口：预览、单关重新生成、手工改盘和审核。
    /// 保存一定经过重新求解和审核，未通过的盘不会写入 Levels。
    /// </summary>
    public sealed class LevelToolsWindow : EditorWindow
    {
        int levelId = 1;
        PreviewMode mode;
        LevelTable table;
        ShadeTable shades;
        LevelData level;
        string boardText = "";
        string message = "";
        Vector2 scroll;

        [MenuItem("Makeup Sort/Level Tools")]
        static void Open() => GetWindow<LevelToolsWindow>("Level Tools");

        void OnEnable() => Run(Reload);

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            var selected = EditorGUILayout.IntSlider("关号", levelId, 1, LevelCurve.LevelCount);
            if (selected != levelId)
            {
                levelId = selected;
                Run(Reload);
            }

            mode = (PreviewMode)EditorGUILayout.EnumPopup("预览方式", mode);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("重新读取"))
                {
                    Run(Reload);
                }

                if (GUILayout.Button("按关卡表重新生成"))
                {
                    Run(() => Save(LevelFactory.Generate(levelId, table, shades)));
                }
            }

            if (level != null)
            {
                DrawLevel();
            }

            if (message.Length > 0)
            {
                EditorGUILayout.HelpBox(message, MessageType.Info);
            }

            EditorGUILayout.EndScrollView();
        }

        void DrawLevel()
        {
            EditorGUILayout.Space();
            BoardPreview.Draw(level.Boxes, shades, mode);
            EditorGUILayout.LabelField("难度", $"{level.Difficulty}，见证解 {level.Witness.Length} 步，种子 {level.Seed}");
            EditorGUILayout.LabelField("手工改盘：每行一盒，从底到顶，用逗号分隔，空盒留空行");
            boardText = EditorGUILayout.TextArea(boardText, GUILayout.MinHeight(level.Boxes.Length * 16f));
            if (GUILayout.Button("重新求解并保存"))
            {
                Run(() => Save(LevelFactory.Rebuild(level, ParseBoard(boardText), table, shades)));
            }
        }

        void Reload()
        {
            level = null;
            table = LevelLibrary.LoadLevelTable();
            shades = LevelLibrary.LoadShadeTable();
            if (!File.Exists(LevelLibrary.GetLevelPath(levelId)))
            {
                message = "这一关还没有入库。";
                return;
            }

            Show(LevelLibrary.LoadLevel(levelId));
            var errors = LevelAudit.Check(level, table);
            message = errors.Count == 0 ? "已通过审核。" : string.Join("\n", errors);
        }

        void Save(LevelData next)
        {
            LevelLibrary.SaveLevel(next, table);
            AssetDatabase.Refresh();
            Show(next);
            message = "已通过审核并保存。";
        }

        void Show(LevelData next)
        {
            level = next;
            boardText = string.Join("\n", next.Boxes.Select(box => string.Join(",", box)));
            GUI.FocusControl(null);
        }

        void Run(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                message = e.Message;
                Debug.LogException(e);
            }
        }

        static int[][] ParseBoard(string text)
        {
            return text.Replace("\r", "").Split('\n')
                .Select(line => line.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray())
                .ToArray();
        }
    }
}
