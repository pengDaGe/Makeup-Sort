using System.Linq;
using MakeupSort.LevelTools;
using NUnit.Framework;
using static MakeupSort.Core.Tests.Boards;

namespace MakeupSort.Core.Tests
{
    public sealed class ReverseShufflerTests
    {
        [Test]
        public void ReverseMoves_RejectTargetWithSameTopShade()
        {
            var moves = ReverseShuffler.ListReverseMoves(new[] { Box(1, 1), Box(2, 1) }, Capacity);

            Assert.That(moves.Any(m => m.From == 0 && m.To == 1), Is.False);
        }

        [Test]
        public void ReverseMoves_RejectExposingAnotherShade()
        {
            // 顶部两件 1 只能搬走一件，全部搬走会露出 2。
            var moves = ReverseShuffler.ListReverseMoves(new[] { Box(2, 1, 1), Box() }, Capacity);

            Assert.That(moves, Is.EqualTo(new[] { new Move(0, 1, 1) }));
        }

        [Test]
        public void ReverseMoves_AllowEmptyingTheSource()
        {
            var moves = ReverseShuffler.ListReverseMoves(new[] { Box(1, 1), Box(2) }, Capacity);

            Assert.That(moves, Does.Contain(new Move(0, 1, 2)));
        }

        [Test]
        public void ReverseMoves_AreExactInversesOfForwardMoves()
        {
            foreach (var levelId in new[] { 2, 8, 19, 30 })
            {
                var start = FirstShuffle(levelId).Start;
                var boxes = Snapshot(start);
                foreach (var move in ReverseShuffler.ListReverseMoves(boxes, Capacity))
                {
                    var before = Snapshot(start);
                    before[move.To] = before[move.To].Concat(before[move.From].Skip(before[move.From].Length - move.Count)).ToArray();
                    before[move.From] = before[move.From].Take(before[move.From].Length - move.Count).ToArray();

                    Assert.That(SortRules.TryApplyMove(Of(before), move.To, move.From, out var restored, out var moved), Is.True);
                    Assert.That(moved, Is.EqualTo(move.Count));
                    Assert.That(Snapshot(restored), Is.EqualTo(boxes));
                }
            }
        }

        [Test]
        public void Shuffle_ProducesReplayableUnsolvedBoardMatchingCurve()
        {
            foreach (var spec in LevelCurve.All)
            {
                var shuffled = FirstShuffle(spec.LevelId);

                Assert.That(SortRules.GetOutcome(shuffled.Start), Is.EqualTo(BoardOutcome.Playing));
                Assert.That(Snapshot(shuffled.Start).Count(box => box.Length == 0), Is.EqualTo(spec.EmptyBoxCount));
                Assert.That(CountByShade(shuffled.Start).Values, Is.All.EqualTo(Capacity));
                Assert.That(SortRules.ReplayWitness(shuffled.Start, shuffled.Witness).IsSuccess, Is.True);
            }
        }

        static ShuffledBoard FirstShuffle(int levelId)
        {
            var spec = LevelCurve.Get(levelId);
            return Enumerable.Range(0, 100000)
                .Select(seed => ReverseShuffler.TryShuffle(spec, spec.ShadeCount, seed))
                .First(shuffled => shuffled != null);
        }
    }
}
