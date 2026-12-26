using System;
using System.Linq;
using MakeupSort.Core;
using Newtonsoft.Json;

namespace MakeupSort.LevelTools
{
    /// <summary>
    /// 关卡表：每关的难度标签、打乱下限和目标难度带，以及批量筛选参数。
    /// 色号数、空盒数和付费属性不在这里配置，由 LevelCurve 锁定。
    /// </summary>
    [JsonObject(ItemRequired = Required.Always)]
    public sealed class LevelTable
    {
        public int SchemaVersion { get; set; }

        /// <summary>每关收集多少个有效候选。</summary>
        public int CandidateCount { get; set; }

        /// <summary>按混乱度粗筛时，最低和最高两端各丢掉的比例。</summary>
        public double CheapTrimRatio { get; set; }

        public int SolverMaxNodes { get; set; }

        public int SolverTimeLimitMs { get; set; }

        public LevelTableEntry[] Levels { get; set; }

        [JsonIgnore]
        public SolverBudget Budget => new SolverBudget(SolverMaxNodes, TimeSpan.FromMilliseconds(SolverTimeLimitMs));

        public LevelTableEntry Get(int levelId) => Levels.Single(entry => entry.LevelId == levelId);
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class LevelTableEntry
    {
        public int LevelId { get; set; }

        public string Difficulty { get; set; }

        public int MinShuffleSteps { get; set; }

        public TargetBand TargetBand { get; set; }
    }
}
