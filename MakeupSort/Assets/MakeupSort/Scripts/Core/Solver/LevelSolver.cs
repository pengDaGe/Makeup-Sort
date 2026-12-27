using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace MakeupSort.Core
{
    /// <summary>
    /// 离线求解器。合法移动全部来自 SortRules，这里只负责搜索。
    /// 盒子顺序不影响可解性，因此去重时先把各盒内容排序。
    /// </summary>
    public static class LevelSolver
    {
        const int MaxCapacity = 4;
        const int MaxShadeId = 15;

        /// <summary>A* 搜索最短解。</summary>
        public static SolveResult FindShortest(BoardState start, SolverBudget budget) => Search(start, budget, true);

        /// <summary>贪心搜索任意一条解，通常比最短解快得多，用来判断盘面是否还能完成。</summary>
        public static SolveResult FindAny(BoardState start, SolverBudget budget) => Search(start, budget, false);

        /// <summary>给出一条仍能完成整关的合法下一步。供 T10 和以后的提示使用，第一版不向玩家展示。</summary>
        public static bool TryGetNextMove(BoardState state, SolverBudget budget, out Move move)
        {
            var result = FindAny(state, budget);
            var found = result.IsSolved && result.Moves.Count > 0;
            move = found ? result.Moves[0] : default;
            return found;
        }

        /// <summary>忽略盒子顺序的盘面标识。相同标识的盘面等价。</summary>
        public static string GetCanonicalKey(BoardState state)
        {
            // 每件色号 4 位，揭晓状态另占低位，两段拼成一盒的标识后再排序。
            var codes = new string[state.BoxCount];
            for (var i = 0; i < codes.Length; i++)
            {
                var shades = 0;
                var flags = 0;
                var box = state.RawBox(i);
                for (var j = 0; j < box.Length; j++)
                {
                    shades = (shades << 4) | box[j];
                    flags = (flags << 1) | (state.IsRevealed(i, j) ? 1 : 0);
                }

                codes[i] = ((char)shades).ToString() + (char)flags;
            }

            Array.Sort(codes, StringComparer.Ordinal);
            return string.Concat(codes);
        }

        static SolveResult Search(BoardState start, SolverBudget budget, bool shortest)
        {
            EnsureSupported(start);

            var clock = Stopwatch.StartNew();
            var nodes = new List<Node>();
            var bestByKey = new Dictionary<string, int>();
            var open = new BucketQueue();
            var expanded = 0;

            void Push(BoardState state, int parent, Move move, int depth)
            {
                var key = GetCanonicalKey(state);
                if (bestByKey.TryGetValue(key, out var known) && (!shortest || nodes[known].Depth <= depth))
                {
                    return;
                }

                bestByKey[key] = nodes.Count;
                var remaining = EstimateRemaining(state);
                open.Push(shortest ? depth + remaining : remaining, nodes.Count);
                nodes.Add(new Node(state, key, parent, move, depth));
            }

            Push(start, -1, default, 0);
            while (open.TryPop(out var index))
            {
                var node = nodes[index];
                if (bestByKey[node.Key] != index)
                {
                    continue;
                }

                if (SortRules.IsSolved(node.State))
                {
                    return new SolveResult(SolveStatus.Solved, BuildPath(nodes, index), expanded);
                }

                if (expanded >= budget.MaxNodes)
                {
                    return new SolveResult(SolveStatus.NodeLimit, Array.Empty<Move>(), expanded);
                }

                if ((expanded & 255) == 0 && clock.Elapsed > budget.TimeLimit)
                {
                    return new SolveResult(SolveStatus.TimeLimit, Array.Empty<Move>(), expanded);
                }

                expanded++;
                foreach (var move in SortRules.ListLegalMoves(node.State))
                {
                    SortRules.TryApplyMove(node.State, move.From, move.To, out var next, out _);
                    Push(next, index, move, node.Depth + 1);
                }
            }

            return new SolveResult(SolveStatus.Unsolvable, Array.Empty<Move>(), expanded);
        }

        /// <summary>
        /// 剩余步数的下界，不会高估，因此 A* 得到的是最短解。
        /// 一步最多让同色段总数减 1；没有垫在任何盒底的色号，还至少需要一步放进空盒，
        /// 而放进空盒的那一步不会减少段数。
        /// </summary>
        static int EstimateRemaining(BoardState state)
        {
            var runs = 0;
            var present = 0;
            var atBottom = 0;
            for (var i = 0; i < state.BoxCount; i++)
            {
                var box = state.RawBox(i);
                for (var j = 0; j < box.Length; j++)
                {
                    if (j == 0 || box[j] != box[j - 1])
                    {
                        runs++;
                    }

                    present |= 1 << box[j];
                }

                if (box.Length > 0)
                {
                    atBottom |= 1 << box[0];
                }
            }

            return runs - CountBits(present) + CountBits(present & ~atBottom);
        }

        static int CountBits(int value)
        {
            var count = 0;
            for (; value != 0; value &= value - 1)
            {
                count++;
            }

            return count;
        }

        static IReadOnlyList<Move> BuildPath(List<Node> nodes, int index)
        {
            var path = new List<Move>();
            for (; nodes[index].Parent >= 0; index = nodes[index].Parent)
            {
                path.Add(nodes[index].Move);
            }

            path.Reverse();
            return path;
        }

        static void EnsureSupported(BoardState state)
        {
            if (state.Capacity > MaxCapacity)
            {
                throw new NotSupportedException($"求解器只支持容量不超过 {MaxCapacity} 的盘面。");
            }

            for (var i = 0; i < state.BoxCount; i++)
            {
                foreach (var shade in state.RawBox(i))
                {
                    if (shade > MaxShadeId)
                    {
                        throw new NotSupportedException($"求解器只支持不超过 {MaxShadeId} 的 shadeId。");
                    }
                }
            }
        }

        readonly struct Node
        {
            public Node(BoardState state, string key, int parent, Move move, int depth)
            {
                State = state;
                Key = key;
                Parent = parent;
                Move = move;
                Depth = depth;
            }

            public BoardState State { get; }

            public string Key { get; }

            public int Parent { get; }

            public Move Move { get; }

            public int Depth { get; }
        }

        /// <summary>小整数优先级队列。同优先级后进先出，结果与运行环境无关。</summary>
        sealed class BucketQueue
        {
            readonly List<Stack<int>> buckets = new List<Stack<int>>();
            int lowest;

            public void Push(int priority, int value)
            {
                while (buckets.Count <= priority)
                {
                    buckets.Add(new Stack<int>());
                }

                buckets[priority].Push(value);
                lowest = Math.Min(lowest, priority);
            }

            public bool TryPop(out int value)
            {
                for (; lowest < buckets.Count; lowest++)
                {
                    if (buckets[lowest].Count > 0)
                    {
                        value = buckets[lowest].Pop();
                        return true;
                    }
                }

                value = 0;
                return false;
            }
        }
    }
}
