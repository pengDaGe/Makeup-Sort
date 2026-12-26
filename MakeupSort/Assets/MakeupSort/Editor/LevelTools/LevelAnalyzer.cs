using System;
using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;

namespace MakeupSort.LevelTools
{
    /// <summary>需要求解器才能得到的难度指标。</summary>
    public sealed class LevelMetrics
    {
        public LevelMetrics(IReadOnlyList<Move> shortestSolution, int openingBranches, double deadEndRatio, double forcedRatio)
        {
            ShortestSolution = shortestSolution;
            OpeningBranches = openingBranches;
            DeadEndRatio = deadEndRatio;
            ForcedRatio = forcedRatio;
        }

        public IReadOnlyList<Move> ShortestSolution { get; }

        public int ShortestMoves => ShortestSolution.Count;

        /// <summary>开局有几种实质不同、且仍可完成的走法。</summary>
        public int OpeningBranches { get; }

        /// <summary>最短解沿途所有实质不同的走法里，会把盘面走死的比例。</summary>
        public double DeadEndRatio { get; }

        /// <summary>最短解沿途只剩一种可行走法的局面占比。</summary>
        public double ForcedRatio { get; }

        /// <summary>综合难度分：步数越长、越容易走死，分数越高。</summary>
        public double Score => Math.Round(ShortestMoves * (1 + DeadEndRatio), 2);
    }

    public static class LevelAnalyzer
    {
        /// <summary>
        /// 混乱度，只看开局盘面，用于粗筛。
        /// 等于交替次数，加上每个色号多占的盒数，再加上每个色号最深一件上面压着的异色件数。
        /// 同一关的空余格固定为空盒数乘容量，没有区分度，因此不计入。
        /// </summary>
        public static int GetChaos(BoardState board)
        {
            var chaos = 0;
            var boxesByShade = new Dictionary<int, int>();
            var depthByShade = new Dictionary<int, int>();
            for (var i = 0; i < board.BoxCount; i++)
            {
                var box = board.GetBox(i);
                for (var j = 0; j < box.Count; j++)
                {
                    var shade = box[j];
                    if (j > 0 && shade != box[j - 1])
                    {
                        chaos++;
                    }

                    if (!box.Take(j).Contains(shade))
                    {
                        boxesByShade[shade] = boxesByShade.TryGetValue(shade, out var count) ? count + 1 : 1;
                    }

                    var covered = box.Skip(j + 1).Count(other => other != shade);
                    depthByShade[shade] = Math.Max(depthByShade.TryGetValue(shade, out var depth) ? depth : 0, covered);
                }
            }

            return chaos + boxesByShade.Values.Sum(count => count - 1) + depthByShade.Values.Sum();
        }

        /// <summary>
        /// 求最短解并统计沿途走法。求解器在预算内没有结论时返回 null，该盘视为未证明。
        /// </summary>
        public static LevelMetrics Analyze(BoardState start, SolverBudget budget)
        {
            var solution = SolveOrNull(start, budget, LevelSolver.FindShortest);
            if (solution == null || !solution.IsSolved)
            {
                return null;
            }

            int openingBranches = 0, choices = 0, deadEnds = 0, forced = 0;
            var state = start;
            foreach (var step in solution.Moves)
            {
                var viable = 0;
                foreach (var next in DistinctNextStates(state))
                {
                    var result = SolveOrNull(next, budget, LevelSolver.FindAny);
                    if (result == null)
                    {
                        return null;
                    }

                    choices++;
                    if (result.IsSolved)
                    {
                        viable++;
                    }
                    else
                    {
                        deadEnds++;
                    }
                }

                if (ReferenceEquals(state, start))
                {
                    openingBranches = viable;
                }

                forced += viable == 1 ? 1 : 0;
                SortRules.TryApplyMove(state, step.From, step.To, out state, out _);
            }

            return new LevelMetrics(solution.Moves, openingBranches, (double)deadEnds / choices, (double)forced / solution.Moves.Count);
        }

        /// <summary>去掉只是交换盒子位置的无效走法，以及结果等价的重复走法。</summary>
        static IEnumerable<BoardState> DistinctNextStates(BoardState state)
        {
            var seen = new HashSet<string> { LevelSolver.GetCanonicalKey(state) };
            foreach (var move in SortRules.ListLegalMoves(state))
            {
                SortRules.TryApplyMove(state, move.From, move.To, out var next, out _);
                if (seen.Add(LevelSolver.GetCanonicalKey(next)))
                {
                    yield return next;
                }
            }
        }

        static SolveResult SolveOrNull(BoardState state, SolverBudget budget, Func<BoardState, SolverBudget, SolveResult> solve)
        {
            var result = solve(state, budget);
            if (result.Status == SolveStatus.TimeLimit)
            {
                // 超时取决于机器速度。静默丢弃会让同一种子在不同机器上选出不同的关。
                throw new TimeoutException("求解超时，筛选结果将不可复现。请调低 solverMaxNodes 或调高 solverTimeLimitMs。");
            }

            return result.Status == SolveStatus.NodeLimit ? null : result;
        }
    }
}
