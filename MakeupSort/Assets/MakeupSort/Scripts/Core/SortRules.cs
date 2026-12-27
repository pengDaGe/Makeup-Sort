using System;
using System.Collections.Generic;

namespace MakeupSort.Core
{
    public enum BoardOutcome
    {
        Playing,
        Won,
        Lost
    }

    /// <summary>
    /// 正向规则的唯一实现，对应技术文档第 4 节。
    /// 客户端、求解器、提示预留和见证解重放都调用这里，不另写合法性判断。
    /// </summary>
    public static class SortRules
    {
        /// <summary>返回顶部同色叠的色号和长度。未揭晓的物品不进入这一叠。</summary>
        public static TopRun GetTopRun(IReadOnlyList<int> box) => GetTopRun(box, null);

        /// <summary>按盘面上的揭晓状态计算顶部同色叠。</summary>
        public static TopRun GetTopRun(BoardState state, int box) => GetTopRun(state.RawBox(box), state.RawRevealed(box));

        static TopRun GetTopRun(IReadOnlyList<int> box, bool[] revealed)
        {
            if (box.Count == 0 || (revealed != null && !revealed[box.Count - 1]))
            {
                return default;
            }

            var shade = box[box.Count - 1];
            var length = 1;
            while (length < box.Count
                && box[box.Count - 1 - length] == shade
                && (revealed == null || revealed[box.Count - 1 - length]))
            {
                length++;
            }

            return new TopRun(shade, length);
        }

        /// <summary>单盒完成：已满，且只剩同一色号。</summary>
        public static bool IsBoxComplete(IReadOnlyList<int> box, int capacity)
        {
            return box.Count == capacity && GetTopRun(box).Length == capacity;
        }

        /// <summary>枚举当前全部合法移动，含部分放入。顺序固定：先按源盒，再按目标盒。</summary>
        public static IReadOnlyList<Move> ListLegalMoves(BoardState state)
        {
            var moves = new List<Move>();
            for (var from = 0; from < state.BoxCount; from++)
            {
                for (var to = 0; to < state.BoxCount; to++)
                {
                    var count = GetMovableCount(state, from, to);
                    if (count > 0)
                    {
                        moves.Add(new Move(from, to, count));
                    }
                }
            }

            return moves;
        }

        /// <summary>
        /// 尝试移动。成功时 next 是新盘面，movedCount 是实际放入件数；
        /// 失败时 next 就是原盘面，movedCount 为 0。
        /// </summary>
        public static bool TryApplyMove(BoardState state, int from, int to, out BoardState next, out int movedCount)
        {
            movedCount = GetMovableCount(state, from, to);
            next = movedCount > 0 ? state.WithMoved(from, to, movedCount) : state;
            return movedCount > 0;
        }

        /// <summary>整关完成：每只盒子要么是完成盒，要么为空。</summary>
        public static bool IsSolved(BoardState state)
        {
            for (var i = 0; i < state.BoxCount; i++)
            {
                var box = state.RawBox(i);
                if (box.Length > 0 && !IsBoxComplete(box, state.Capacity))
                {
                    return false;
                }
            }

            return true;
        }

        public static bool HasAnyLegalMove(BoardState state)
        {
            for (var from = 0; from < state.BoxCount; from++)
            {
                for (var to = 0; to < state.BoxCount; to++)
                {
                    if (GetMovableCount(state, from, to) > 0)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>先判整关完成，再判是否还有合法移动。</summary>
        public static BoardOutcome GetOutcome(BoardState state)
        {
            if (IsSolved(state))
            {
                return BoardOutcome.Won;
            }

            return HasAnyLegalMove(state) ? BoardOutcome.Playing : BoardOutcome.Lost;
        }

        /// <summary>从开局盘面逐步正向重放见证解，遇到第一处错误即停止。</summary>
        public static WitnessReplayResult ReplayWitness(BoardState start, IReadOnlyList<Move> witness)
        {
            if (start == null)
            {
                throw new ArgumentNullException(nameof(start));
            }

            if (witness == null)
            {
                throw new ArgumentNullException(nameof(witness));
            }

            var state = start;
            for (var step = 0; step < witness.Count; step++)
            {
                var move = witness[step];
                if (!TryApplyMove(state, move.From, move.To, out var next, out var movedCount))
                {
                    return new WitnessReplayResult(WitnessReplayStatus.IllegalMove, step, state);
                }

                if (movedCount != move.Count)
                {
                    return new WitnessReplayResult(WitnessReplayStatus.CountMismatch, step, state);
                }

                state = next;
            }

            var status = IsSolved(state) ? WitnessReplayStatus.Solved : WitnessReplayStatus.NotSolved;
            return new WitnessReplayResult(status, -1, state);
        }

        /// <summary>
        /// 合法性的唯一判断点。返回实际放入件数，0 表示这一步不合法。
        /// 盒号越界也按不合法处理，便于直接校验外部见证解。
        /// </summary>
        static int GetMovableCount(BoardState state, int from, int to)
        {
            if (from == to || !state.Contains(from) || !state.Contains(to))
            {
                return 0;
            }

            var source = state.RawBox(from);
            var target = state.RawBox(to);
            var space = state.Capacity - target.Length;

            // 完成盒必然已满，因此 space == 0 同时排除了满盒和完成盒作为目标。
            if (source.Length == 0 || space == 0 || IsBoxComplete(source, state.Capacity))
            {
                return 0;
            }

            var run = GetTopRun(state, from);
            if (run.Length == 0 || (target.Length > 0 && target[target.Length - 1] != run.ShadeId))
            {
                return 0;
            }

            return Math.Min(run.Length, space);
        }
    }
}
