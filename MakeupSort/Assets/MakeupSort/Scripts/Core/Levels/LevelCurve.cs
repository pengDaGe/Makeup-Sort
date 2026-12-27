using System;
using System.Collections.Generic;

namespace MakeupSort.Core
{
    /// <summary>某一关锁定的规模。</summary>
    public readonly struct LevelSpec
    {
        public LevelSpec(int levelId, int shadeCount, int emptyBoxCount, int hiddenCount)
        {
            LevelId = levelId;
            ShadeCount = shadeCount;
            EmptyBoxCount = emptyBoxCount;
            HiddenCount = hiddenCount;
        }

        public int LevelId { get; }

        public int ShadeCount { get; }

        public int EmptyBoxCount { get; }

        public int BoxCount => ShadeCount + EmptyBoxCount;

        /// <summary>开局被 “?” 遮住的件数。没有遮盖的关为 0。</summary>
        public int HiddenCount { get; }
    }

    /// <summary>
    /// 产品文档第 10.9 节锁定的 30 关曲线。配置和热更都不能改这张表。
    /// </summary>
    public static class LevelCurve
    {
        public const int LevelCount = 30;
        public const int Capacity = 4;
        public const int ItemsPerShade = 4;
        public const int MaxShadeCount = 8;

        /// <summary>产品文档第 10.9 节的隐藏件数。下标 0 是第 1 关。</summary>
        static readonly int[] HiddenCounts =
        {
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 2, 0, 0, 3, 0, 4, 0, 0, 4,
            0, 6, 0, 5, 0, 0, 6, 0, 8, 0
        };

        static readonly LevelSpec[] Specs = Build();

        public static IReadOnlyList<LevelSpec> All => Specs;

        public static LevelSpec Get(int levelId)
        {
            if (levelId < 1 || levelId > LevelCount)
            {
                throw new ArgumentOutOfRangeException(nameof(levelId), levelId, "关号必须在 1 到 30 之间。");
            }

            return Specs[levelId - 1];
        }

        static LevelSpec[] Build()
        {
            var specs = new List<LevelSpec>();

            void Add(int lastLevelId, int shadeCount, int emptyBoxCount)
            {
                while (specs.Count < lastLevelId)
                {
                    var levelId = specs.Count + 1;
                    specs.Add(new LevelSpec(levelId, shadeCount, emptyBoxCount, HiddenCounts[levelId - 1]));
                }
            }

            Add(1, 2, 1);
            Add(3, 3, 1);
            Add(5, 3, 2);
            Add(7, 4, 2);
            Add(9, 5, 2);
            Add(10, 5, 1);
            Add(14, 5, 2);
            Add(18, 6, 2);
            Add(22, 6, 1);
            Add(26, 7, 1);
            Add(29, 8, 1);
            Add(30, 8, 2);
            return specs.ToArray();
        }
    }
}
