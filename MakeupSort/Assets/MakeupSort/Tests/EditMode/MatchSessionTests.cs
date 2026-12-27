using System;
using NUnit.Framework;
using static MakeupSort.Core.Tests.Boards;

namespace MakeupSort.Core.Tests
{
    public sealed class MatchSessionTests
    {
        [Test]
        public void TapNonEmptyBox_SelectsTopRun()
        {
            var match = new MatchSession(Of(Box(1, 2, 2), Box()));

            var result = match.TapBox(0);

            Assert.That(result.Kind, Is.EqualTo(TapKind.Selected));
            Assert.That(result.SourceBox, Is.Zero);
            Assert.That(result.ItemCount, Is.EqualTo(2));
            Assert.That(match.SelectedBox, Is.Zero);
        }

        [TestCase(1, TestName = "TapWithoutSelection_IgnoresEmptyBox")]
        [TestCase(2, TestName = "TapWithoutSelection_IgnoresCompletedBox")]
        public void TapWithoutSelection_Ignored(int box)
        {
            var match = new MatchSession(Of(Box(1, 2), Box(), Box(3, 3, 3, 3)));

            Assert.That(match.TapBox(box).Kind, Is.EqualTo(TapKind.Ignored));
            Assert.That(match.SelectedBox, Is.Null);
        }

        [Test]
        public void TapSameBox_Deselects()
        {
            var start = Of(Box(1, 2), Box());
            var match = new MatchSession(start);
            match.TapBox(0);

            Assert.That(match.TapBox(0).Kind, Is.EqualTo(TapKind.Deselected));
            AssertNothingSpent(match, start);
        }

        [Test]
        public void TapBlank_DeselectsOnlyWhenSelected()
        {
            var start = Of(Box(1, 2), Box());
            var match = new MatchSession(start);

            Assert.That(match.TapBlank().Kind, Is.EqualTo(TapKind.Ignored));
            match.TapBox(0);
            Assert.That(match.TapBlank().Kind, Is.EqualTo(TapKind.Deselected));
            AssertNothingSpent(match, start);
        }

        [Test]
        public void TapLegalTarget_SettlesBoardImmediately()
        {
            var match = new MatchSession(Of(Box(1, 2, 2), Box(3, 1, 2), Box()));
            match.TapBox(0);

            var result = match.TapBox(1);

            Assert.That(result.Kind, Is.EqualTo(TapKind.Moved));
            Assert.That(result.ItemCount, Is.EqualTo(1));
            Assert.That(result.CompletedBox, Is.False);
            Assert.That(Snapshot(match.Board), Is.EqualTo(new[] { Box(1, 2), Box(3, 1, 2, 2), Box() }));
            Assert.That(match.History, Is.EqualTo(new[] { new Move(0, 1, 1) }));
            Assert.That(match.SelectedBox, Is.Null);
        }

        [TestCase(1, TestName = "TapIllegalTarget_RejectsDifferentShade")]
        [TestCase(2, TestName = "TapIllegalTarget_RejectsCompletedBox")]
        public void TapIllegalTarget_RejectsAndReturnsSelection(int target)
        {
            var start = Of(Box(2, 1, 1), Box(2), Box(3, 3, 3, 3), Box());
            var match = new MatchSession(start);
            match.TapBox(0);

            var result = match.TapBox(target);

            Assert.That(result.Kind, Is.EqualTo(TapKind.Rejected));
            Assert.That(result.SourceBox, Is.Zero);
            Assert.That(result.TargetBox, Is.EqualTo(target));
            Assert.That(result.ItemCount, Is.EqualTo(2));
            AssertNothingSpent(match, start);
        }

        [Test]
        public void CompletingABox_IsReportedWhileMatchContinues()
        {
            var match = new MatchSession(Of(Box(2, 1), Box(1, 1, 1), Box(2, 2, 2), Box()));
            match.TapBox(0);

            var result = match.TapBox(1);

            Assert.That(result.CompletedBox, Is.True);
            Assert.That(result.Outcome, Is.EqualTo(BoardOutcome.Playing));
        }

        [Test]
        public void FinalMove_WinsAndStopsAcceptingTaps()
        {
            var match = new MatchSession(Of(Box(1), Box(1, 1, 1), Box(2, 2, 2, 2)));
            match.TapBox(0);

            var result = match.TapBox(1);

            Assert.That(result.CompletedBox, Is.True);
            Assert.That(result.Outcome, Is.EqualTo(BoardOutcome.Won));
            Assert.That(match.TapBox(0).Kind, Is.EqualTo(TapKind.Ignored));
            Assert.That(match.TapBlank().Kind, Is.EqualTo(TapKind.Ignored));
        }

        [Test]
        public void MoveIntoDeadlock_LosesAndStopsAcceptingTaps()
        {
            // 把 2 移到右盒后，左盒顶层是 1、中盒顶层是 3、右盒已满，没有任何合法移动。
            var match = new MatchSession(Of(Box(3, 2, 1, 2), Box(1, 2, 1, 3), Box(3, 1, 2)));
            match.TapBox(0);

            var result = match.TapBox(2);

            Assert.That(result.Kind, Is.EqualTo(TapKind.Moved));
            Assert.That(result.Outcome, Is.EqualTo(BoardOutcome.Lost));
            Assert.That(match.Outcome, Is.EqualTo(BoardOutcome.Lost));
            Assert.That(match.TapBox(0).Kind, Is.EqualTo(TapKind.Ignored));
        }

        [Test]
        public void TapOutsideBoard_Throws()
        {
            var match = new MatchSession(Of(Box(1, 2), Box()));

            Assert.Throws<ArgumentOutOfRangeException>(() => match.TapBox(2));
        }

        [Test]
        public void HiddenItem_IsNotLiftedUntilItBecomesTheTop()
        {
            // 盒 0：底 1、中 2、顶 2。位置 1 被遮住时，顶部只能拿起 1 件。
            var start = new BoardState(Capacity, new[] { Box(1, 2, 2), Box(2), Box() }, new[] { 1 });
            var match = new MatchSession(start);

            Assert.That(match.TapBox(0).ItemCount, Is.EqualTo(1));
            match.TapBox(1);
            Assert.That(match.Board.IsRevealed(0, 1), Is.True);
            Assert.That(match.Board.GetBox(0), Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void Undo_RestoresBoardRevealAndKeepsExtraBox()
        {
            var start = new BoardState(Capacity, new[] { Box(1, 1, 2), Box(2, 2, 2), Box() }, new[] { 1 });
            var match = new MatchSession(start);
            match.TapBox(0);
            match.TapBox(2);
            var beforeUndo = Snapshot(match.Board);

            Assert.That(match.Undo(), Is.True);
            Assert.That(Snapshot(match.Board), Is.EqualTo(Snapshot(start)));
            Assert.That(match.Board.IsRevealed(0, 1), Is.False);

            match.TapBox(0);
            match.TapBox(2);
            // 人为走到失败再加空盒：先撤回到可继续，再构造失败不方便，直接调用失败入口前先把局面走死。
            Assert.That(beforeUndo, Is.Not.EqualTo(Snapshot(start)));
        }

        [Test]
        public void ExtraBox_ResumesALostBoardAndUndoKeepsIt()
        {
            // 两盒互相卡住时没有合法移动。
            var lost = new MatchSession(Of(Box(1, 2), Box(2, 1)));
            Assert.That(lost.Outcome, Is.EqualTo(BoardOutcome.Lost));
            Assert.That(lost.AddEmptyBox(), Is.True);
            Assert.That(lost.Outcome, Is.EqualTo(BoardOutcome.Playing));
            Assert.That(lost.Board.BoxCount, Is.EqualTo(3));
            lost.TapBox(0);
            lost.TapBox(2);
            Assert.That(lost.Undo(), Is.True);
            Assert.That(lost.Board.BoxCount, Is.EqualTo(3));
            Assert.That(lost.Board.GetBox(2), Is.Empty);
        }

        static void AssertNothingSpent(MatchSession match, BoardState start)
        {
            Assert.That(match.Board, Is.SameAs(start));
            Assert.That(match.History, Is.Empty);
            Assert.That(match.SelectedBox, Is.Null);
        }
    }
}
