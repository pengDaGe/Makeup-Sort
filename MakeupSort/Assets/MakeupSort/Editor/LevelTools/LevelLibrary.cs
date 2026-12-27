using System;
using System.IO;
using System.Linq;
using MakeupSort.Core;
using UnityEditor;
using UnityEngine;

namespace MakeupSort.LevelTools
{
    /// <summary>关卡和配置文件的读写，以及批处理入口。</summary>
    public static class LevelLibrary
    {
        const string LevelFolder = "Assets/MakeupSort/Levels";
        const string LevelTablePath = "Assets/MakeupSort/Config/level_table.json";
        const string ShadeTablePath = "Assets/MakeupSort/Config/shade_table.json";

        public static string GetLevelPath(int levelId) => $"{LevelFolder}/Level_{levelId:00}.json";

        public static LevelTable LoadLevelTable() => GameJson.Parse<LevelTable>(File.ReadAllText(LevelTablePath));

        public static ShadeTable LoadShadeTable() => GameJson.Parse<ShadeTable>(File.ReadAllText(ShadeTablePath));

        public static LevelData LoadLevel(int levelId) => GameJson.Parse<LevelData>(File.ReadAllText(GetLevelPath(levelId)));

        /// <summary>写入前强制审核，未通过的关不会落盘。</summary>
        public static void SaveLevel(LevelData level, LevelTable table)
        {
            var errors = LevelAudit.Check(level, table);
            if (errors.Count > 0)
            {
                throw new InvalidOperationException($"第 {level.LevelId} 关未通过审核：{string.Join("；", errors)}");
            }

            File.WriteAllText(GetLevelPath(level.LevelId), GameJson.Serialize(level));
        }

        /// <summary>重新生成 30 关。先全部生成并审核，再写文件，中途失败不会留下半套关卡。</summary>
        [MenuItem("Makeup Sort/Generate All Levels")]
        public static void GenerateAll()
        {
            var table = LoadLevelTable();
            var shades = LoadShadeTable();
            var levels = LevelCurve.All.Select(spec => LevelFactory.Generate(spec.LevelId, table, shades)).ToArray();
            foreach (var level in levels)
            {
                SaveLevel(level, table);
            }

            AssetDatabase.Refresh();
            Debug.Log($"已生成 {levels.Length} 关。");
        }

        /// <summary>给需要遮盖的关挂上问号。盘面和种子保持入库时的值。</summary>
        [MenuItem("Makeup Sort/Apply Hidden Covers")]
        public static void ApplyHiddenCovers()
        {
            var table = LoadLevelTable();
            foreach (var spec in LevelCurve.All.Where(item => item.HiddenCount > 0))
            {
                var level = LoadLevel(spec.LevelId);
                var boxes = level.Boxes;
                var seed = level.Seed;
                HiddenCover.Apply(level, table);
                if (level.Seed != seed || !level.Boxes.Select((box, i) => box.SequenceEqual(boxes[i])).All(same => same))
                {
                    throw new InvalidOperationException($"第 {spec.LevelId} 关的盘面或种子被改动了。");
                }

                SaveLevel(level, table);
            }

            AssetDatabase.Refresh();
            Debug.Log("遮盖已写入。");
        }

        /// <summary>审核已入库的 30 关，任何一关不通过都会抛出异常，可用来阻止出包。</summary>
        [MenuItem("Makeup Sort/Validate All Levels")]
        public static void ValidateAll()
        {
            var table = LoadLevelTable();
            var problems = LevelCurve.All
                .SelectMany(spec => LevelAudit.Check(LoadLevel(spec.LevelId), table).Select(e => $"第 {spec.LevelId} 关：{e}"))
                .ToArray();
            if (problems.Length > 0)
            {
                throw new InvalidOperationException(string.Join("\n", problems));
            }

            Debug.Log("30 关全部通过审核。");
        }
    }
}
