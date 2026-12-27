using System.Collections.Generic;
using MakeupSort.LevelTools;
using NUnit.Framework;

namespace MakeupSort.Core.Tests
{
    public sealed class TutorialHintsTests
    {
        /// <summary>
        /// 第 3 关从开局走遍所有局面，直到提示第一次出现。照着高亮走，之后必须仍可完成。
        /// </summary>
        [Test]
        public void Level3Hint_NeverLeadsIntoADeadEnd()
        {
            var level = LevelLibrary.LoadLevel(3);
            var budget = LevelLibrary.LoadLevelTable().Budget;
            var start = level.CreateBoard();
            var seen = new HashSet<string> { LevelSolver.GetCanonicalKey(start) };
            var queue = new Queue<BoardState>(new[] { start });
            var hinted = 0;
            while (queue.Count > 0)
            {
                var board = queue.Dequeue();
                if (TutorialHints.TryFind(level, board, 0, out var hint))
                {
                    hinted++;
                    Assert.That(SortRules.TryApplyMove(board, hint.Move.From, hint.Move.To, out var after, out _), Is.True);
                    Assert.That(LevelSolver.FindAny(after, budget).IsSolved, Is.True, $"{hint.Move}");
                    continue;
                }

                foreach (var move in SortRules.ListLegalMoves(board))
                {
                    SortRules.TryApplyMove(board, move.From, move.To, out var next, out _);
                    if (seen.Add(LevelSolver.GetCanonicalKey(next)))
                    {
                        queue.Enqueue(next);
                    }
                }
            }

            Assert.That(hinted, Is.GreaterThan(0));
        }

        [Test]
        public void HintsExistOnlyOnTeachingLevels()
        {
            for (var id = 4; id <= LevelCurve.LevelCount; id++)
            {
                var level = LevelLibrary.LoadLevel(id);
                var found = TutorialHints.TryFind(level, level.CreateBoard(), 0, out var hint);
                Assert.That(found, Is.EqualTo(id == 12), $"第 {id} 关");
                if (id == 12)
                {
                    Assert.That(hint.TextId, Is.EqualTo("hint.level12"));
                }
            }
        }
    }
}
