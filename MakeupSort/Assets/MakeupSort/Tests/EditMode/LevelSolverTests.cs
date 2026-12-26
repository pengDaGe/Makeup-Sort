using System;
using System.Collections.Generic;
using MakeupSort.LevelTools;
using NUnit.Framework;
using static MakeupSort.Core.Tests.Boards;

namespace MakeupSort.Core.Tests
{
    public sealed class LevelSolverTests
    {
        static readonly SolverBudget Budget = new SolverBudget(200000, TimeSpan.FromSeconds(30));

        /// <summary>用不带启发式的广度优先搜索对照，确认 A* 的步数确实最短。</summary>
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(4)]
        [TestCase(6)]
        [TestCase(10)]
        public void FindShortest_MatchesBreadthFirstSearch(int levelId)
        {
            var spec = LevelCurve.Get(levelId);
            var compared = 0;
            for (var seed = 0; compared < 15; seed++)
            {
                var shuffled = ReverseShuffler.TryShuffle(spec, spec.ShadeCount, seed);
                if (shuffled == null)
                {
                    continue;
                }

                var result = LevelSolver.FindShortest(shuffled.Start, Budget);

                Assert.That(result.Status, Is.EqualTo(SolveStatus.Solved));
                Assert.That(result.Moves.Count, Is.EqualTo(BreadthFirstLength(shuffled.Start)), $"seed {seed}");
                Assert.That(SortRules.ReplayWitness(shuffled.Start, result.Moves).IsSuccess, Is.True);
                compared++;
            }
        }

        [Test]
        public void Solver_ReportsUnsolvableBoard()
        {
            // 有合法移动，但无论怎么走都会卡死。
            var state = Of(Box(2, 2, 1, 3), Box(2, 3, 1, 1), Box(2, 1, 3, 3), Box());

            Assert.That(SortRules.HasAnyLegalMove(state), Is.True);
            Assert.That(LevelSolver.FindAny(state, Budget).Status, Is.EqualTo(SolveStatus.Unsolvable));
            Assert.That(LevelSolver.FindShortest(state, Budget).Status, Is.EqualTo(SolveStatus.Unsolvable));
            Assert.That(LevelSolver.TryGetNextMove(state, Budget, out _), Is.False);
        }

        [Test]
        public void Solver_ReportsNodeLimitInsteadOfGuessing()
        {
            var state = Of(Box(1, 2, 1, 2), Box(2, 1, 2, 1), Box());

            var result = LevelSolver.FindShortest(state, new SolverBudget(1, TimeSpan.FromSeconds(30)));

            Assert.That(result.Status, Is.EqualTo(SolveStatus.NodeLimit));
        }

        [Test]
        public void CanonicalKey_IgnoresBoxOrderOnly()
        {
            Assert.That(LevelSolver.GetCanonicalKey(Of(Box(1, 2), Box(), Box(3))),
                Is.EqualTo(LevelSolver.GetCanonicalKey(Of(Box(3), Box(1, 2), Box()))));
            Assert.That(LevelSolver.GetCanonicalKey(Of(Box(1, 2))), Is.Not.EqualTo(LevelSolver.GetCanonicalKey(Of(Box(2, 1)))));
        }

        static int BreadthFirstLength(BoardState start)
        {
            var seen = new HashSet<string> { LevelSolver.GetCanonicalKey(start) };
            var frontier = new List<BoardState> { start };
            for (var depth = 0; frontier.Count > 0; depth++)
            {
                var nextFrontier = new List<BoardState>();
                foreach (var state in frontier)
                {
                    if (SortRules.IsSolved(state))
                    {
                        return depth;
                    }

                    foreach (var move in SortRules.ListLegalMoves(state))
                    {
                        SortRules.TryApplyMove(state, move.From, move.To, out var next, out _);
                        if (seen.Add(LevelSolver.GetCanonicalKey(next)))
                        {
                            nextFrontier.Add(next);
                        }
                    }
                }

                frontier = nextFrontier;
            }

            return -1;
        }
    }
}
