using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;

namespace MakeupSort.LevelTools
{
    /// <summary>反向打乱的结果。Witness 是把打乱步骤倒过来得到的见证解。</summary>
    public sealed class ShuffledBoard
    {
        public ShuffledBoard(BoardState start, IReadOnlyList<Move> witness)
        {
            Start = start;
            Witness = witness;
        }

        public BoardState Start { get; }

        public IReadOnlyList<Move> Witness { get; }
    }

    /// <summary>从完成态出发的反向打乱，对应技术文档第 7.1、7.2 节。</summary>
    public static class ReverseShuffler
    {
        /// <summary>
        /// 枚举反向一步。Move 的方向是反向的：从 From 取 Count 件放到 To，
        /// 正向规则必须能从 To 原样放回 From。
        /// </summary>
        public static IReadOnlyList<Move> ListReverseMoves(IReadOnlyList<IReadOnlyList<int>> boxes, int capacity)
        {
            var moves = new List<Move>();
            for (var from = 0; from < boxes.Count; from++)
            {
                var source = boxes[from];
                var run = SortRules.GetTopRun(source);
                for (var to = 0; to < boxes.Count; to++)
                {
                    var target = boxes[to];
                    // 目标顶层同色时，正向放回会把原有的同色一起带走，件数对不上。
                    if (from == to || (target.Count > 0 && target[target.Count - 1] == run.ShadeId))
                    {
                        continue;
                    }

                    var maxCount = System.Math.Min(run.Length, capacity - target.Count);
                    for (var count = 1; count <= maxCount; count++)
                    {
                        // 源盒要么还露着同色，要么被搬空，否则正向放不回来。
                        var sourceAccepts = count < run.Length || count == source.Count;
                        // 整盒搬进空盒会造出完成盒，正向时它已锁定，不能再拿起。
                        var createsLockedBox = target.Count == 0 && count == capacity;
                        if (sourceAccepts && !createsLockedBox)
                        {
                            moves.Add(new Move(from, to, count));
                        }
                    }
                }
            }

            return moves;
        }

        /// <summary>
        /// 从完成态一直打乱到无路可走，取途中最后一个空盒数符合要求的盘面。
        /// 反向每一步都会把同色段切得更碎，步数有上限，约为色号数的 3 倍，因此走到尽头是常态。
        /// 该盘面的打乱步数不足 minSteps，或见证解重放失败时返回 null，由调用方换种子。
        /// </summary>
        public static ShuffledBoard TryShuffle(LevelSpec spec, int minSteps, int seed)
        {
            const int capacity = LevelCurve.Capacity;
            var maxSteps = spec.ShadeCount * capacity * 4;
            var random = new StableRandom(seed);
            var boxes = Enumerable.Range(1, spec.BoxCount)
                .Select(i => i <= spec.ShadeCount ? Enumerable.Repeat(i, capacity).ToList() : new List<int>())
                .ToArray();
            var history = new List<Move>();
            BoardState start = null;
            var startSteps = 0;

            while (history.Count < maxSteps)
            {
                IEnumerable<Move> candidates = ListReverseMoves(boxes, capacity);
                if (history.Count > 0)
                {
                    var last = history[history.Count - 1];
                    var undo = new Move(last.To, last.From, last.Count);
                    candidates = candidates.Where(m => !m.Equals(undo));
                }

                var choices = candidates.ToArray();
                if (choices.Length == 0)
                {
                    break;
                }

                var move = choices[random.Next(choices.Length)];
                var source = boxes[move.From];
                boxes[move.To].AddRange(source.GetRange(source.Count - move.Count, move.Count));
                source.RemoveRange(source.Count - move.Count, move.Count);
                history.Add(move);

                if (history.Count >= minSteps && boxes.Count(b => b.Count == 0) == spec.EmptyBoxCount)
                {
                    start = new BoardState(capacity, boxes);
                    startSteps = history.Count;
                }
            }

            if (start == null)
            {
                return null;
            }

            var witness = history.Take(startSteps).Reverse().Select(m => new Move(m.To, m.From, m.Count)).ToArray();
            return SortRules.ReplayWitness(start, witness).IsSuccess ? new ShuffledBoard(start, witness) : null;
        }
    }
}
