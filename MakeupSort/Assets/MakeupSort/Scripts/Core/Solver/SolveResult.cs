using System;
using System.Collections.Generic;

namespace MakeupSort.Core
{
    public enum SolveStatus
    {
        Solved,

        /// <summary>已搜完全部可达盘面，确认无解。</summary>
        Unsolvable,

        /// <summary>扩展节点达到上限，未证明。</summary>
        NodeLimit,

        /// <summary>搜索超时，未证明。结果取决于机器速度，不能用于可复现的筛选。</summary>
        TimeLimit
    }

    public readonly struct SolverBudget
    {
        public SolverBudget(int maxNodes, TimeSpan timeLimit)
        {
            MaxNodes = maxNodes;
            TimeLimit = timeLimit;
        }

        public static SolverBudget Default => new SolverBudget(200000, TimeSpan.FromSeconds(2));

        public int MaxNodes { get; }

        public TimeSpan TimeLimit { get; }
    }

    public sealed class SolveResult
    {
        internal SolveResult(SolveStatus status, IReadOnlyList<Move> moves, int expandedNodes)
        {
            Status = status;
            Moves = moves;
            ExpandedNodes = expandedNodes;
        }

        public SolveStatus Status { get; }

        /// <summary>从给定盘面到完成的步骤。未解出时为空。</summary>
        public IReadOnlyList<Move> Moves { get; }

        public int ExpandedNodes { get; }

        public bool IsSolved => Status == SolveStatus.Solved;
    }
}
