using System;
using System.Collections.Generic;

namespace MakeupSort.Core
{
    /// <summary>某一关锁定的规模和付费属性。</summary>
    public readonly struct LevelSpec
    {
        public LevelSpec(int levelId, int shadeCount, int emptyBoxCount)
        {
            LevelId = levelId;
            ShadeCount = shadeCount;
            EmptyBoxCount = emptyBoxCount;
        }

        public int LevelId { get; }

        public int ShadeCount { get; }

        public int EmptyBoxCount { get; }

        public int BoxCount => ShadeCount + EmptyBoxCount;

        public bool RequiresPurchase => LevelId > LevelCurve.FreeLevelCount;
    }

    /// <summary>
    /// 产品文档第 10.9 节锁定的 30 关曲线。配置和热更都不能改这张表。
    /// </summary>
    public static class LevelCurve
    {
        public const int LevelCount = 30;
        public const int FreeLevelCount = 10;
        public const int Capacity = 4;
        public const int ItemsPerShade = 4;
        public const int MaxShadeCount = 8;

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
                    specs.Add(new LevelSpec(specs.Count + 1, shadeCount, emptyBoxCount));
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
