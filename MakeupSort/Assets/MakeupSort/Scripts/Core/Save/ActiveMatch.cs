using Newtonsoft.Json;

namespace MakeupSort.Core
{
    /// <summary>用过道具的进行中盘面。只留在本机，不备份。</summary>
    [JsonObject(ItemRequired = Required.Always)]
    public sealed class ActiveMatch
    {
        public int LevelId { get; set; }

        public int ExtraBoxes { get; set; }

        public int[][] Boxes { get; set; }

        public int[] Hidden { get; set; }

        public MatchStep[] History { get; set; }

        public MatchBoard[] Undo { get; set; }

        /// <summary>当前提示的源盒和目标盒。没有提示时为 -1。</summary>
        public int HintFrom { get; set; }

        public int HintTo { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class MatchStep
    {
        public int From { get; set; }

        public int To { get; set; }

        public int K { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class MatchBoard
    {
        public int[][] Boxes { get; set; }

        public int[] Hidden { get; set; }
    }
}
