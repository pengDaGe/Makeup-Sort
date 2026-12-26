using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;

namespace MakeupSort.LevelTools
{
    /// <summary>
    /// 前 3 关的教学盘面约束，对应技术文档第 6.4 节。
    /// 按曲线，开局除空盒外都是满盒，所以任何一关的第一步都只能放进空盒：
    /// 第 2 关「先挪到空盒」因此天然成立；第 1 关要求第一步之后立刻能放到同色上。
    /// </summary>
    public static class TeachingRules
    {
        const int MergeLevel = 1;
        const int PartialMoveLevel = 3;
        const int LastTeachingLevel = 3;

        /// <summary>
        /// 为该关选定入库见证解。盘面不满足教学约束时返回 null。
        /// 普通关直接使用最短解；第 3 关使用会经过部分放入局面的最短一条。
        /// </summary>
        public static IReadOnlyList<Move> BuildWitness(int levelId, BoardState start, LevelMetrics metrics, SolverBudget budget)
        {
            // 教学关不能让新玩家走死。
            if (levelId <= LastTeachingLevel && metrics.DeadEndRatio > 0)
            {
                return null;
            }

            switch (levelId)
            {
                case MergeLevel:
                    return EveryOpeningLeadsToMerge(start) ? metrics.ShortestSolution : null;
                case PartialMoveLevel:
                    return FindPartialMoveWitness(start, budget);
                default:
                    return metrics.ShortestSolution;
            }
        }

        /// <summary>核对已入库关卡的盘面和见证解仍满足教学约束。</summary>
        public static bool IsSatisfied(int levelId, BoardState start, IReadOnlyList<Move> witness)
        {
            switch (levelId)
            {
                case MergeLevel:
                    return EveryOpeningLeadsToMerge(start);
                case PartialMoveLevel:
                    return witness.Count > 1
                        && SortRules.TryApplyMove(start, witness[0].From, witness[0].To, out var next, out _)
                        && IsPartialMoveLesson(next, witness[1]);
                default:
                    return true;
            }
        }

        static bool EveryOpeningLeadsToMerge(BoardState start)
        {
            return SortRules.ListLegalMoves(start).All(opening =>
            {
                SortRules.TryApplyMove(start, opening.From, opening.To, out var next, out _);
                return SortRules.ListLegalMoves(next).Any(m => next.GetBox(m.To).Count > 0);
            });
        }

        /// <summary>走一步后就出现「目标盒只剩 1 格，源盒顶部有 2 件同色」。</summary>
        static IReadOnlyList<Move> FindPartialMoveWitness(BoardState start, SolverBudget budget)
        {
            IReadOnlyList<Move> best = null;
            foreach (var opening in SortRules.ListLegalMoves(start))
            {
                SortRules.TryApplyMove(start, opening.From, opening.To, out var opened, out _);
                foreach (var partial in SortRules.ListLegalMoves(opened).Where(m => IsPartialMoveLesson(opened, m)))
                {
                    SortRules.TryApplyMove(opened, partial.From, partial.To, out var rest, out _);
                    var tail = LevelSolver.FindShortest(rest, budget);
                    if (tail.IsSolved && (best == null || tail.Moves.Count + 2 < best.Count))
                    {
                        best = new[] { opening, partial }.Concat(tail.Moves).ToArray();
                    }
                }
            }

            return best;
        }

        static bool IsPartialMoveLesson(BoardState state, Move move)
        {
            return state.Capacity - state.GetBox(move.To).Count == 1
                && SortRules.GetTopRun(state.GetBox(move.From)).Length == 2;
        }
    }
}
