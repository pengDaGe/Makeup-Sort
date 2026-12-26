using System.Collections.Generic;
using System.Linq;

namespace MakeupSort.Core.Tests
{
    /// <summary>手工盘面的构造和读取。每盒从底到顶书写，容量固定为第一版的 4。</summary>
    static class Boards
    {
        public const int Capacity = 4;

        public static int[] Box(params int[] items) => items;

        public static BoardState Of(params int[][] boxes) => new BoardState(Capacity, boxes);

        public static int[][] Snapshot(BoardState state) =>
            Enumerable.Range(0, state.BoxCount).Select(i => state.GetBox(i).ToArray()).ToArray();

        public static Dictionary<int, int> CountByShade(BoardState state) =>
            Snapshot(state).SelectMany(box => box).GroupBy(shade => shade).ToDictionary(g => g.Key, g => g.Count());
    }
}
