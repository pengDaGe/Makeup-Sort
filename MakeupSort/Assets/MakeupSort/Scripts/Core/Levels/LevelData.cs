using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace MakeupSort.Core
{
    /// <summary>一关的 JSON 数据，字段对应技术文档第 6.2 节。</summary>
    [JsonObject(ItemRequired = Required.Always)]
    public sealed class LevelData
    {
        public const int CurrentSchemaVersion = 1;
        public const string LipstickTheme = "lipstick";

        public int SchemaVersion { get; set; }

        public int LevelId { get; set; }

        public string Theme { get; set; }

        public int Capacity { get; set; }

        public int ShadeCount { get; set; }

        public int EmptyBoxCount { get; set; }

        /// <summary>每盒从底到顶的 shadeId。</summary>
        public int[][] Boxes { get; set; }

        /// <summary>隐藏层预留。第一版必须为空数组。</summary>
        public int[] HiddenMask { get; set; }

        public LevelShade[] ShadeTable { get; set; }

        /// <summary>Normal、Hard 或 SuperHard。</summary>
        public string Difficulty { get; set; }

        public TargetBand TargetBand { get; set; }

        public WitnessStep[] Witness { get; set; }

        public int Seed { get; set; }

        public LevelReward Reward { get; set; }

        public bool RequiresPurchase { get; set; }

        public BoardState CreateBoard() => new BoardState(Capacity, Boxes);

        public IReadOnlyList<Move> GetWitnessMoves() => Witness.Select(s => new Move(s.From, s.To, s.K)).ToArray();
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class LevelShade
    {
        public int ShadeId { get; set; }

        public string PatternId { get; set; }

        public string MaterialSfx { get; set; }
    }

    /// <summary>目标难度带。Moves 是最短步数，Score 是关卡工具的综合分。</summary>
    [JsonObject(ItemRequired = Required.Always)]
    public sealed class TargetBand
    {
        public int MinMoves { get; set; }

        public int MaxMoves { get; set; }

        public double MinScore { get; set; }

        public double MaxScore { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class WitnessStep
    {
        public int From { get; set; }

        public int To { get; set; }

        public int K { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class LevelReward
    {
        public const string Complete = "complete";

        public string Type { get; set; }
    }
}
