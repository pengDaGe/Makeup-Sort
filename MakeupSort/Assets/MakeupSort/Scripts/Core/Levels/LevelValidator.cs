using System;
using System.Collections.Generic;
using System.Linq;

namespace MakeupSort.Core
{
    /// <summary>
    /// 入库校验：schema 取值、第 10.9 节曲线、开局状态和见证解重放。
    /// 不含需要搜索的检查，最短步数和难度分由关卡工具核对。
    /// </summary>
    public static class LevelValidator
    {
        static readonly string[] Difficulties = { "Normal", "Hard", "SuperHard" };

        /// <summary>返回全部问题。空列表表示通过。</summary>
        public static IReadOnlyList<string> Validate(LevelData level)
        {
            var errors = new List<string>();

            void Check(bool ok, string message)
            {
                if (!ok)
                {
                    errors.Add(message);
                }
            }

            Check(level.SchemaVersion == LevelData.CurrentSchemaVersion, $"schemaVersion 应为 {LevelData.CurrentSchemaVersion}");
            if (level.LevelId < 1 || level.LevelId > LevelCurve.LevelCount)
            {
                errors.Add($"levelId {level.LevelId} 不在 1..{LevelCurve.LevelCount}");
                return errors;
            }

            var spec = LevelCurve.Get(level.LevelId);
            var theme = LevelThemes.Get(level.LevelId);
            Check(level.Theme == theme, $"theme 应为 {theme}");
            Check(level.ShadeTable.All(s => s.MaterialSfx == LevelThemes.GetMaterialSfx(theme)),
                $"materialSfx 应为 {LevelThemes.GetMaterialSfx(theme)}");
            Check(level.Capacity == LevelCurve.Capacity, $"capacity 应为 {LevelCurve.Capacity}");
            Check(level.ShadeCount == spec.ShadeCount, $"shadeCount 应为 {spec.ShadeCount}");
            Check(level.EmptyBoxCount == spec.EmptyBoxCount, $"emptyBoxCount 应为 {spec.EmptyBoxCount}");
            Check(IsHiddenMaskValid(level, spec), "hiddenMask 的件数、位置或盒顶不符合这一关");
            Check(Difficulties.Contains(level.Difficulty), $"difficulty {level.Difficulty} 无效");
            Check(level.Reward.Type == LevelReward.Complete, "第一版 reward.type 应为 complete");
            Check(level.TargetBand.MinMoves <= level.TargetBand.MaxMoves
                && level.TargetBand.MinScore <= level.TargetBand.MaxScore, "targetBand 下限大于上限");
            Check(level.ShadeTable.Select(s => s.ShadeId).SequenceEqual(Enumerable.Range(1, spec.ShadeCount)),
                "shadeTable 应按顺序包含本关启用的全部色号");
            Check(level.ShadeTable.Select(s => s.PatternId).Distinct().Count() == level.ShadeTable.Length,
                "shadeTable 的 patternId 不能重复");

            Check(level.Boxes.Length == spec.BoxCount, $"总盒数应为 {spec.BoxCount}");
            Check(level.Boxes.Count(box => box.Length == 0) == spec.EmptyBoxCount, "开局空盒数与曲线不符");
            var counts = level.Boxes.SelectMany(box => box).GroupBy(shade => shade).OrderBy(g => g.Key).ToArray();
            Check(counts.Select(g => g.Key).SequenceEqual(Enumerable.Range(1, spec.ShadeCount))
                && counts.All(g => g.Count() == LevelCurve.ItemsPerShade), "每个启用的色号应恰好有 4 件");

            BoardState board;
            try
            {
                board = level.CreateBoard();
            }
            catch (ArgumentException e)
            {
                errors.Add("boxes 无效：" + e.Message);
                return errors;
            }

            Check(level.Boxes.Any(box => box.Distinct().Count() > 1), "开局至少要有一盒混色");
            Check(!level.Boxes.Any(box => SortRules.IsBoxComplete(box, level.Capacity)), "开局不能有已经完成的盒子");
            Check(SortRules.GetOutcome(board) == BoardOutcome.Playing, "开局必须未完成，且至少有一步合法移动");
            Check(level.Witness.Length > 0, "witness 不能为空");
            var replay = SortRules.ReplayWitness(board, level.GetWitnessMoves());
            Check(replay.IsSuccess, $"见证解重放失败：{replay.Status}，步骤 {replay.FailedStep}");
            return errors;
        }

        static bool IsHiddenMaskValid(LevelData level, LevelSpec spec)
        {
            if (level.HiddenMask.Length != spec.HiddenCount || level.HiddenMask.Distinct().Count() != spec.HiddenCount)
            {
                return false;
            }

            foreach (var slot in level.HiddenMask)
            {
                var box = slot / level.Capacity;
                var index = slot % level.Capacity;
                if (slot < 0 || box >= level.Boxes.Length || index >= level.Boxes[box].Length - 1)
                {
                    return false;
                }

                // 第 12 关教隐藏色号：两件 “?” 都压在盒顶物品的正下方。
                if (level.LevelId == 12 && index != level.Boxes[box].Length - 2)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
