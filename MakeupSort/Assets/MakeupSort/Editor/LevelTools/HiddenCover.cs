using System;
using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;

namespace MakeupSort.LevelTools
{
    /// <summary>
    /// 给已生成的盘面挂遮盖。盘面和种子不变，只重求见证解；放不下或解不开就换一组位置。
    /// </summary>
    public static class HiddenCover
    {
        const int MaxAttempts = 80;

        public static void Apply(LevelData level, LevelTable table)
        {
            var count = LevelCurve.Get(level.LevelId).HiddenCount;
            if (count == 0)
            {
                level.HiddenMask = Array.Empty<int>();
                return;
            }

            var slots = EligibleSlots(level);
            if (slots.Count < count)
            {
                throw new InvalidOperationException($"第 {level.LevelId} 关没有足够的遮盖位置。");
            }

            var random = new StableRandom(level.Seed);
            for (var attempt = 0; attempt < MaxAttempts; attempt++)
            {
                var mask = Pick(slots, count, random);
                level.HiddenMask = mask;
                var board = level.CreateBoard();
                var solution = LevelSolver.FindShortest(board, table.Budget);
                if (!solution.IsSolved)
                {
                    continue;
                }

                var metrics = LevelAnalyzer.Analyze(board, table.Budget);
                if (metrics == null)
                {
                    continue;
                }

                level.Witness = metrics.ShortestSolution
                    .Select(move => new WitnessStep { From = move.From, To = move.To, K = move.Count })
                    .ToArray();
                level.TargetBand = FitBand(level.TargetBand, metrics);
                return;
            }

            throw new InvalidOperationException($"第 {level.LevelId} 关在预算内没有找到可解的遮盖。");
        }

        static List<int> EligibleSlots(LevelData level)
        {
            var slots = new List<int>();
            for (var box = 0; box < level.Boxes.Length; box++)
            {
                var length = level.Boxes[box].Length;
                for (var index = 0; index < length - 1; index++)
                {
                    if (level.LevelId != 12 || index == length - 2)
                    {
                        slots.Add(box * level.Capacity + index);
                    }
                }
            }

            return slots;
        }

        static int[] Pick(List<int> slots, int count, StableRandom random)
        {
            var pool = slots.ToArray();
            for (var i = pool.Length - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            return pool.Take(count).OrderBy(slot => slot).ToArray();
        }

        /// <summary>遮盖后的步数和难度分若超出原目标带，就把带子扩到刚好包住实测值。</summary>
        static TargetBand FitBand(TargetBand band, LevelMetrics metrics)
        {
            return new TargetBand
            {
                MinMoves = Math.Min(band.MinMoves, metrics.ShortestMoves),
                MaxMoves = Math.Max(band.MaxMoves, metrics.ShortestMoves),
                MinScore = Math.Min(band.MinScore, metrics.Score),
                MaxScore = Math.Max(band.MaxScore, metrics.Score)
            };
        }
    }
}
