using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static MakeupSort.Core.Tests.Boards;

namespace MakeupSort.Core.Tests
{
    public sealed class SortRulesTests
    {
        [TestCase(new int[0], 0, 0)]
        [TestCase(new[] { 1 }, 1, 1)]
        [TestCase(new[] { 1, 2, 2 }, 2, 2)]
        [TestCase(new[] { 2, 1, 2 }, 2, 1)]
        [TestCase(new[] { 3, 3, 3, 3 }, 3, 4)]
        public void GetTopRun_ReturnsContiguousTopShade(int[] box, int shade, int length)
        {
            var run = SortRules.GetTopRun(box);

            Assert.That(run.ShadeId, Is.EqualTo(shade));
            Assert.That(run.Length, Is.EqualTo(length));
        }

        [TestCase(new int[0], false)]
        [TestCase(new[] { 1, 1, 1 }, false)]
        [TestCase(new[] { 2, 1, 1, 1 }, false)]
        [TestCase(new[] { 1, 1, 1, 1 }, true)]
        public void IsBoxComplete_RequiresFullSingleShade(int[] box, bool expected)
        {
            Assert.That(SortRules.IsBoxComplete(box, Capacity), Is.EqualTo(expected));
        }

        [Test]
        public void Move_OntoSameShade_MovesWholeRun()
        {
            var state = Of(Box(1, 2, 2), Box(1, 2));

            Assert.That(SortRules.TryApplyMove(state, 0, 1, out var next, out var moved), Is.True);
            Assert.That(moved, Is.EqualTo(2));
            Assert.That(Snapshot(next), Is.EqualTo(new[] { Box(1), Box(1, 2, 2, 2) }));
        }

        [Test]
        public void Move_IntoEmptyBox_MovesWholeRun()
        {
            var state = Of(Box(1, 2, 2), Box());

            Assert.That(SortRules.TryApplyMove(state, 0, 1, out var next, out var moved), Is.True);
            Assert.That(moved, Is.EqualTo(2));
            Assert.That(Snapshot(next), Is.EqualTo(new[] { Box(1), Box(2, 2) }));
        }

        [Test]
        public void Move_WithOneSpaceLeft_MovesOneAndLeavesTheRest()
        {
            var state = Of(Box(1, 2, 2), Box(3, 1, 2));

            Assert.That(SortRules.TryApplyMove(state, 0, 1, out var next, out var moved), Is.True);
            Assert.That(moved, Is.EqualTo(1));
            Assert.That(Snapshot(next), Is.EqualTo(new[] { Box(1, 2), Box(3, 1, 2, 2) }));
        }

        static IEnumerable<TestCaseData> IllegalMoves()
        {
            yield return new TestCaseData(Of(Box(1), Box(2)), 0, 1).SetName("Illegal_DifferentShade");
            yield return new TestCaseData(Of(Box(1), Box(2, 2, 1, 1)), 0, 1).SetName("Illegal_FullTargetWithSameShade");
            yield return new TestCaseData(Of(Box(), Box(1)), 0, 1).SetName("Illegal_EmptySource");
            yield return new TestCaseData(Of(Box(1, 2), Box()), 0, 0).SetName("Illegal_SameBox");
            yield return new TestCaseData(Of(Box(1, 1, 1, 1), Box()), 0, 1).SetName("Illegal_CompletedSource");
            yield return new TestCaseData(Of(Box(1), Box(1, 1, 1, 1)), 0, 1).SetName("Illegal_CompletedTarget");
            yield return new TestCaseData(Of(Box(1), Box()), 0, 2).SetName("Illegal_TargetOutOfRange");
            yield return new TestCaseData(Of(Box(1), Box()), -1, 1).SetName("Illegal_SourceOutOfRange");
        }

        [TestCaseSource(nameof(IllegalMoves))]
        public void IllegalMove_LeavesBoardUnchanged(BoardState state, int from, int to)
        {
            Assert.That(SortRules.TryApplyMove(state, from, to, out var next, out var moved), Is.False);
            Assert.That(moved, Is.Zero);
            Assert.That(next, Is.SameAs(state));
        }

        [Test]
        public void Move_DoesNotMutatePreviousState()
        {
            var state = Of(Box(1, 2, 2), Box());

            SortRules.TryApplyMove(state, 0, 1, out _, out _);

            Assert.That(Snapshot(state), Is.EqualTo(new[] { Box(1, 2, 2), Box() }));
        }

        [Test]
        public void ListLegalMoves_IncludesPartialAndSkipsCompletedBoxes()
        {
            var state = Of(Box(1, 2, 2), Box(3, 1, 2), Box(4, 4, 4, 4), Box());

            Assert.That(SortRules.ListLegalMoves(state), Is.EqualTo(new[]
            {
                new Move(0, 1, 1),
                new Move(0, 3, 2),
                new Move(1, 0, 1),
                new Move(1, 3, 1)
            }));
        }

        [Test]
        public void IsSolved_WhenEveryShadeIsInACompletedBox()
        {
            Assert.That(SortRules.IsSolved(Of(Box(1, 1, 1, 1), Box(), Box(2, 2, 2, 2))), Is.True);
        }

        [Test]
        public void IsSolved_FalseWhenAShadeIsSplitAcrossBoxes()
        {
            Assert.That(SortRules.IsSolved(Of(Box(1, 1, 1, 1), Box(2, 2), Box(2, 2))), Is.False);
        }

        [Test]
        public void Outcome_LostWhenUnsolvedWithoutLegalMoves()
        {
            var state = Of(Box(1, 2, 1, 2), Box(2, 1, 2, 1));

            Assert.That(SortRules.HasAnyLegalMove(state), Is.False);
            Assert.That(SortRules.GetOutcome(state), Is.EqualTo(BoardOutcome.Lost));
        }

        [Test]
        public void Outcome_WonEvenThoughNoLegalMovesRemain()
        {
            var state = Of(Box(1, 1, 1, 1), Box());

            Assert.That(SortRules.HasAnyLegalMove(state), Is.False);
            Assert.That(SortRules.GetOutcome(state), Is.EqualTo(BoardOutcome.Won));
        }

        [Test]
        public void EveryItemIsRevealed()
        {
            var state = Of(Box(1, 2, 1), Box(2));

            for (var box = 0; box < state.BoxCount; box++)
            {
                for (var item = 0; item < state.GetBox(box).Count; item++)
                {
                    Assert.That(state.IsRevealed(box, item), Is.True);
                }
            }
        }

        /// <summary>
        /// 固定种子随机走子。每一步都核对：合法移动列表与独立写的朴素判定一致、
        /// 列出的移动都能执行且件数相同、件数守恒、胜负判定与列表一致。
        /// </summary>
        [Test]
        public void RandomPlay_MatchesSpecAtEveryStep()
        {
            for (var seed = 0; seed < 200; seed++)
            {
                var random = new Random(seed);
                var state = RandomBoard(random, shadeCount: 5, emptyBoxCount: 1 + seed % 2);

                for (var step = 0; step < 60; step++)
                {
                    var listed = SortRules.ListLegalMoves(state);
                    Assert.That(listed, Is.EqualTo(MovesBySpec(state)), $"seed {seed}, step {step}");
                    Assert.That(SortRules.HasAnyLegalMove(state), Is.EqualTo(listed.Count > 0));
                    Assert.That(CountByShade(state).Values, Is.All.EqualTo(Capacity));

                    if (listed.Count == 0)
                    {
                        Assert.That(SortRules.GetOutcome(state), Is.Not.EqualTo(BoardOutcome.Playing));
                        break;
                    }

                    var move = listed[random.Next(listed.Count)];
                    Assert.That(SortRules.TryApplyMove(state, move.From, move.To, out state, out var moved), Is.True);
                    Assert.That(moved, Is.EqualTo(move.Count));
                }
            }
        }

        [Test]
        public void ReplayWitness_SucceedsOnValidSolution()
        {
            var result = SortRules.ReplayWitness(SolvableStart(), SolvableWitness());

            Assert.That(result.Status, Is.EqualTo(WitnessReplayStatus.Solved));
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.FailedStep, Is.EqualTo(-1));
        }

        [Test]
        public void ReplayWitness_ReportsCountMismatch()
        {
            var witness = SolvableWitness();
            witness[1] = new Move(witness[1].From, witness[1].To, witness[1].Count + 1);

            var result = SortRules.ReplayWitness(SolvableStart(), witness);

            Assert.That(result.Status, Is.EqualTo(WitnessReplayStatus.CountMismatch));
            Assert.That(result.FailedStep, Is.EqualTo(1));
        }

        [Test]
        public void ReplayWitness_RejectsTakingFromCompletedBox()
        {
            var start = Of(Box(1, 1, 1, 1), Box(2, 2, 2), Box(2), Box());

            var result = SortRules.ReplayWitness(start, new[] { new Move(0, 3, 4), new Move(2, 1, 1) });

            Assert.That(result.Status, Is.EqualTo(WitnessReplayStatus.IllegalMove));
            Assert.That(result.FailedStep, Is.Zero);
        }

        [Test]
        public void ReplayWitness_ReportsUnfinishedBoard()
        {
            var witness = SolvableWitness();

            var result = SortRules.ReplayWitness(SolvableStart(), witness.Take(witness.Length - 1).ToArray());

            Assert.That(result.Status, Is.EqualTo(WitnessReplayStatus.NotSolved));
        }

        [Test]
        public void BoardState_RejectsInvalidInput()
        {
            Assert.Throws<ArgumentException>(() => Of(Box(1, 1, 1, 1, 1)));
            Assert.Throws<ArgumentException>(() => Of(Box(0)));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BoardState(0, new[] { Box() }));
        }

        [Test]
        public void BoardState_IsIsolatedFromCallerArrays()
        {
            var box = Box(1, 2);
            var state = Of(box);

            box[0] = 9;

            Assert.That(state.GetBox(0), Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void CoreAssembly_DoesNotReferenceUnity()
        {
            var references = typeof(SortRules).Assembly.GetReferencedAssemblies().Select(a => a.Name);

            Assert.That(references, Has.None.StartsWith("Unity"));
        }

        static BoardState SolvableStart() => Of(Box(1, 1, 2, 2), Box(2, 2, 1, 1), Box());

        static Move[] SolvableWitness() => new[]
        {
            new Move(0, 2, 2),
            new Move(1, 0, 2),
            new Move(1, 2, 2)
        };

        /// <summary>
        /// 按技术文档第 4.3 节逐条写的朴素判定，只用于对照，不调用 SortRules。
        /// 逐件搬运：顶层件能放就放，直到换色或放满。
        /// </summary>
        static List<Move> MovesBySpec(BoardState state)
        {
            var boxes = Snapshot(state);
            var found = new List<Move>();
            for (var from = 0; from < boxes.Length; from++)
            {
                for (var to = 0; to < boxes.Length; to++)
                {
                    var sourceComplete = boxes[from].Length == Capacity && boxes[from].Distinct().Count() == 1;
                    if (from == to || boxes[from].Length == 0 || sourceComplete)
                    {
                        continue;
                    }

                    var source = new Stack<int>(boxes[from]);
                    var target = new Stack<int>(boxes[to]);
                    var shade = source.Peek();
                    var moved = 0;
                    while (source.Count > 0 && source.Peek() == shade
                        && target.Count < Capacity && (target.Count == 0 || target.Peek() == shade))
                    {
                        target.Push(source.Pop());
                        moved++;
                    }

                    if (moved > 0)
                    {
                        found.Add(new Move(from, to, moved));
                    }
                }
            }

            return found;
        }

        static BoardState RandomBoard(Random random, int shadeCount, int emptyBoxCount)
        {
            var items = Enumerable.Range(1, shadeCount)
                .SelectMany(shade => Enumerable.Repeat(shade, Capacity))
                .OrderBy(_ => random.Next())
                .ToArray();
            var boxes = Enumerable.Range(0, shadeCount)
                .Select(i => items.Skip(i * Capacity).Take(Capacity).ToArray())
                .Concat(Enumerable.Range(0, emptyBoxCount).Select(_ => new int[0]))
                .ToArray();
            return Of(boxes);
        }
    }
}
