using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace MakeupSort.Runtime.Tests
{
    /// <summary>
    /// 在真实的 Boot 场景里点关卡页。点击从屏幕坐标做射线检测，被遮住的控件点不到。
    /// </summary>
    public sealed class LevelPageTests
    {
        LevelPage page;
        Dictionary<int, string> patterns;

        [UnitySetUp]
        public IEnumerator OpenBootScene()
        {
            // 每帧固定推进 1/30 秒，动画按游戏时间播放，测试不受机器快慢影响。
            Time.captureDeltaTime = 1f / 30f;
            yield return BootScene.OpenLevel(1);
            page = Object.FindAnyObjectByType<LevelPage>();
            patterns = Resources.FindObjectsOfTypeAll<LevelCatalog>().Single().LoadShades().ToDictionary(s => s.ShadeId, s => s.PatternId);
        }

        [TearDown]
        public void RestoreClock() => Time.captureDeltaTime = 0f;

        [UnityTest]
        public IEnumerator EveryLevel_LoadsItsOwnJsonAndShowsIt()
        {
            for (var id = 1; id <= LevelCurve.LevelCount; id++)
            {
                page.LoadLevel(id);
                yield return null;

                Assert.That(page.Level.LevelId, Is.EqualTo(id));
                Assert.That(LevelValidator.Validate(page.Level), Is.Empty);
                AssertScreenMatchesBoard();
            }
        }

        /// <summary>T1：每一对盒子都点一遍，能走的恰好是规则引擎列出的合法移动。</summary>
        [UnityTest]
        public IEnumerator Taps_AcceptExactlyTheLegalMoves([Values(1, 3, 10, 30)] int levelId)
        {
            // 这里只核对规则，不看动画，让每段动画一两帧就播完。
            Time.captureDeltaTime = 1f;
            page.LoadLevel(levelId);
            var path = page.Level.GetWitnessMoves();
            for (var step = 0; step < path.Count; step += 3)
            {
                var accepted = new List<Move>();
                var expected = new List<Move>();
                for (var from = 0; from < page.Boxes.Count; from++)
                {
                    for (var to = 0; to < page.Boxes.Count; to++)
                    {
                        page.Retry();
                        yield return null;
                        foreach (var move in path.Take(step))
                        {
                            yield return TapMove(move.From, move.To);
                        }

                        expected = SortRules.ListLegalMoves(page.Session.Board).ToList();
                        yield return TapMove(from, to);
                        if (page.Session.History.Count > step)
                        {
                            accepted.Add(page.Session.History[step]);
                        }
                    }
                }

                Assert.That(accepted, Is.EqualTo(expected), $"第 {step} 步");
            }
        }

        [UnityTest]
        public IEnumerator TutorialLevels_CanBeFinishedByTappingInARow()
        {
            for (var id = 1; id <= 3; id++)
            {
                Assert.That(page.Level.LevelId, Is.EqualTo(id));
                foreach (var move in page.Level.GetWitnessMoves())
                {
                    Assert.That(page.Result.IsVisible, Is.False);
                    yield return TapMove(move.From, move.To);
                    AssertScreenMatchesBoard();
                }

                yield return WaitForResult();
                Assert.That(page.Result.Title, Is.EqualTo("Level Complete"));
                Tap(page.Result.Button);
                yield return null;
            }

            Assert.That(page.Level.LevelId, Is.EqualTo(4));
        }

        /// <summary>T2 和 A1：第 3 关目标盒只剩 1 格时，只过去 1 件，另 1 件留在源盒。</summary>
        [UnityTest]
        public IEnumerator PartialMove_ShowsOneItemMovedAndOneLeft()
        {
            page.LoadLevel(3);
            yield return null;
            var witness = page.Level.GetWitnessMoves();
            yield return TapMove(witness[0].From, witness[0].To);

            var source = page.Boxes[witness[1].From];
            var target = page.Boxes[witness[1].To];
            var sourceCount = source.ShownPatterns.Count;
            var shade = source.ShownPatterns.Last();
            Tap(source);
            Assert.That(source.RaisedCount, Is.EqualTo(2));
            Tap(target);
            yield return WaitUntilUnlocked();

            Assert.That(target.ShownPatterns.Count, Is.EqualTo(4));
            Assert.That(source.ShownPatterns.Count, Is.EqualTo(sourceCount - 1));
            Assert.That(source.ShownPatterns.Last(), Is.EqualTo(shade));
            AssertScreenMatchesBoard();
        }

        [UnityTest]
        public IEnumerator Selection_RaisesTopRunMarksTargetsAndCancelsOnBlank()
        {
            page.LoadLevel(4);
            yield return null;
            var move = SortRules.ListLegalMoves(page.Session.Board)[0];

            Tap(page.Boxes[move.From]);

            var top = SortRules.GetTopRun(page.Session.Board, move.From).Length;
            Assert.That(page.Boxes[move.From].RaisedCount, Is.EqualTo(top));
            var marked = Enumerable.Range(0, page.Boxes.Count).Where(i => page.Boxes[i].Highlight == BoxHighlight.Target);
            var legal = SortRules.ListLegalMoves(page.Session.Board).Where(m => m.From == move.From).Select(m => m.To);
            Assert.That(marked, Is.EqualTo(legal));

            var corners = new Vector3[4];
            ((RectTransform)page.transform).GetWorldCorners(corners);
            TapScreen((Vector2)corners[0] + Vector2.one * 5f);

            Assert.That(page.Session.SelectedBox, Is.Null);
            Assert.That(page.Boxes.All(b => b.RaisedCount == 0), Is.True);
        }

        [UnityTest]
        public IEnumerator CompletedBox_CannotBePickedUp()
        {
            page.LoadLevel(4);
            yield return null;
            foreach (var move in page.Level.GetWitnessMoves())
            {
                yield return TapMove(move.From, move.To);
                var completed = page.Boxes.FirstOrDefault(b => b.Highlight == BoxHighlight.Completed);
                if (completed != null)
                {
                    Assert.That(page.Result.IsVisible, Is.False);
                    Tap(completed);
                    Assert.That(page.Session.SelectedBox, Is.Null);
                    Assert.That(completed.RaisedCount, Is.Zero);
                    yield break;
                }
            }

            Assert.Fail("见证解中途没有出现完成盒。");
        }

        /// <summary>T7、A17、M8：走死时立即失败，盘面不再响应，重开后仍是原盘。</summary>
        [UnityTest]
        public IEnumerator DeadEnd_FailsAtOnceAndRetryRestoresTheSameBoard()
        {
            page.LoadLevel(10);
            yield return null;
            var seed = page.Level.Seed;
            var start = Snapshot();
            var random = new System.Random(1);
            for (var attempt = 0; attempt < 200 && page.Session.Outcome != BoardOutcome.Lost; attempt++)
            {
                page.Retry();
                for (var step = 0; step < 60 && page.Session.Outcome == BoardOutcome.Playing; step++)
                {
                    Assert.That(page.Result.IsVisible, Is.False);
                    var moves = SortRules.ListLegalMoves(page.Session.Board);
                    var move = moves[random.Next(moves.Count)];
                    yield return TapMove(move.From, move.To);
                }
            }

            Assert.That(page.Session.Outcome, Is.EqualTo(BoardOutcome.Lost), "随机走子没有走死，换一个种子。");
            Assert.That(SortRules.ListLegalMoves(page.Session.Board), Is.Empty);
            Assert.That(page.Result.IsVisible, Is.True);
            Assert.That(page.Result.Title, Is.EqualTo("No More Moves"));

            yield return null;
            var lost = Snapshot();
            foreach (var box in page.Boxes)
            {
                Tap(box);
            }

            Assert.That(page.Session.SelectedBox, Is.Null);
            Assert.That(Snapshot(), Is.EqualTo(lost));

            Tap(RetryOnResult());

            Assert.That(page.Result.IsVisible, Is.False);
            Assert.That(page.Level.Seed, Is.EqualTo(seed));
            Assert.That(Snapshot(), Is.EqualTo(start));
            AssertScreenMatchesBoard();
        }

        /// <summary>第 12 关开局能看到问号，撤回后问号还在。最小屏上盒子不压住道具栏。</summary>
        [UnityTest]
        public IEnumerator HiddenLevel_ShowsQuestionMarksAndUndoRestoresThem()
        {
            page.LoadLevel(12);
            yield return null;
            Assert.That(page.Boxes.SelectMany(box => box.ShownPatterns), Does.Contain("hidden"));
            AssertScreenMatchesBoard();
            Assert.That(page.Hint, Does.StartWith("Move the item on top"));

            var move = page.Level.GetWitnessMoves()[0];
            yield return TapMove(move.From, move.To);
            Tap(page.UndoButton);
            yield return null;

            Assert.That(page.Session.History, Is.Empty);
            AssertScreenMatchesBoard();
            Assert.That(page.Boxes.SelectMany(box => box.ShownPatterns), Does.Contain("hidden"));
        }

        /// <summary>用过道具后通关，进行中的盘面要清掉，再进这一关是开局盘。</summary>
        [UnityTest]
        public IEnumerator WinAfterUndo_LeavesNoSavedMatch()
        {
            page.LoadLevel(4);
            yield return null;
            var start = Snapshot();
            var path = page.Level.GetWitnessMoves();
            yield return TapMove(path[0].From, path[0].To);
            Tap(page.UndoButton);
            yield return WaitUntilUnlocked();
            Assert.That(BootScene.App.Save.ActiveMatch, Is.Not.Null);
            foreach (var move in path)
            {
                yield return TapMove(move.From, move.To);
            }

            yield return WaitForResult();
            Assert.That(BootScene.App.Save.ActiveMatch, Is.Null);
            page.LoadLevel(4);
            Assert.That(Snapshot(), Is.EqualTo(start));
        }

        /// <summary>M17：提示付过费后，走步之前再点只重播；求解途中走了一步则作废，不收费。</summary>
        [UnityTest]
        public IEnumerator Hint_ChargesOncePerMoveAndNeverForAStaleBoard()
        {
            var save = BootScene.App.Save;
            page.LoadLevel(6);
            yield return null;
            var first = page.Level.GetWitnessMoves()[0];
            Tap(page.HintButton);
            yield return TapMove(first.From, first.To);
            yield return WaitUntil(() => page.HintButton.interactable);
            Assert.That(save.HasFreeTool("hint"), Is.True, "盘面变了，旧答案不收费。");

            Tap(page.HintButton);
            yield return WaitUntil(() => page.HintButton.interactable);
            Assert.That(save.HasFreeTool("hint"), Is.False);
            var source = page.Boxes.Single(b => b.Highlight == BoxHighlight.Selected);
            var balance = save.Balance;
            Tap(source);
            Tap(page.HintButton);
            yield return null;
            Assert.That(save.Balance, Is.EqualTo(balance));
            Assert.That(source.Highlight, Is.EqualTo(BoxHighlight.Selected));
        }

        /// <summary>提示循环演示口红从源盒飞进目标盒的空位，盘面不变；玩家一动手就停。</summary>
        [UnityTest]
        public IEnumerator Hint_DemonstratesTheMoveWithoutPlayingIt()
        {
            page.LoadLevel(6);
            yield return new WaitForSeconds(3.2f);
            var before = Snapshot();
            var view = page.GetComponentInChildren<BoardView>();
            Assert.That(view.DemoMove, Is.Null);

            Tap(page.HintButton);
            yield return WaitUntil(() => view.DemoMove != null);
            var move = view.DemoMove.Value;
            Assert.That(SortRules.ListLegalMoves(page.Session.Board), Does.Contain(move));
            var source = page.Boxes[move.From];
            var target = page.Boxes[move.To];
            var landing = target.GetSlotPosition(target.Items.Count);
            for (var round = 0; round < 2; round++)
            {
                yield return WaitUntil(() => view.DemoItems.Count == move.Count
                    && Vector2.Distance(view.DemoItems[0].Position, landing) < 1f);
                Assert.That(view.DemoItems.Select(i => i.PatternId), Is.EqualTo(source.ShownPatterns.Skip(source.ShownPatterns.Count - move.Count)));
                yield return WaitUntil(() => Vector2.Distance(view.DemoItems[0].Position, landing) > 20f);
            }

            Assert.That(Snapshot(), Is.EqualTo(before));
            Assert.That(page.Session.History, Is.Empty);
            AssertScreenMatchesBoard();

            Tap(source);
            Assert.That(view.DemoMove, Is.Null);
            Assert.That(view.DemoItems, Is.Empty);
            Tap(target);
            yield return WaitUntilUnlocked();
            Assert.That(page.Session.History.Single(), Is.EqualTo(move));
            AssertScreenMatchesBoard();
        }

        /// <summary>M16：死局能解开时出售空盒，加盒后原盘面不变，并能玩到通关。</summary>
        [UnityTest]
        public IEnumerator ExtraBox_ContinuesALostBoardToTheWin()
        {
            var random = new System.Random(1);
            for (var attempt = 0; attempt < 60 && page.Result.PrimaryText != "Add a Box · Free"; attempt++)
            {
                page.LoadLevel(10);
                while (page.Session.Outcome == BoardOutcome.Playing)
                {
                    var moves = SortRules.ListLegalMoves(page.Session.Board);
                    var move = moves[random.Next(moves.Count)];
                    yield return TapMove(move.From, move.To);
                }

                for (var frame = 0; frame < 300 && page.Result.PrimaryText != "Add a Box · Free"; frame++)
                {
                    yield return null;
                }
            }

            Assert.That(page.Result.PrimaryText, Is.EqualTo("Add a Box · Free"));
            yield return new WaitForSeconds(0.5f);
            var lost = Snapshot();
            Tap(page.Result.Button);
            yield return new WaitForSeconds(0.5f);
            Assert.That(Snapshot(), Is.EqualTo(lost + " | "));
            AssertScreenMatchesBoard();

            var solution = LevelSolver.FindAny(page.Session.Board, SolverBudget.Default);
            Assert.That(solution.IsSolved, Is.True);
            foreach (var move in solution.Moves)
            {
                yield return TapMove(move.From, move.To);
            }

            yield return WaitForResult();
            Assert.That(page.Result.Title, Is.EqualTo("Level Complete"));
        }

        /// <summary>失败页求解时按钮先占位，结果出来后 Retry 和 Home 不动；金币不够时不扣、不加盒。</summary>
        [UnityTest]
        public IEnumerator LostPanel_KeepsButtonsStillAndRefusesWithoutCoins()
        {
            var random = new System.Random(1);
            var save = BootScene.App.Save;
            for (var attempt = 0; attempt < 60; attempt++)
            {
                page.LoadLevel(10);
                while (page.Session.Outcome == BoardOutcome.Playing)
                {
                    var moves = SortRules.ListLegalMoves(page.Session.Board);
                    var move = moves[random.Next(moves.Count)];
                    yield return TapMove(move.From, move.To);
                }

                if (page.Session.Outcome == BoardOutcome.Won)
                {
                    yield return WaitForResult();
                    continue;
                }

                Assert.That(page.Result.PrimaryText, Does.StartWith("Add a Box"));
                Assert.That(page.Result.Button.interactable, Is.False);
                var retryY = HeightOnScreen(page.Result.SecondaryButton);
                yield return WaitUntil(() => page.Result.Button.interactable);
                var retry = RetryOnResult();
                Assert.That(HeightOnScreen(retry), Is.EqualTo(retryY).Within(0.1f));
                if (page.Result.PrimaryText == "Retry")
                {
                    continue;
                }

                // 免费次数和金币都用掉，只剩看得见价格但买不起的情况。
                while (save.HasFreeTool("extraBox") || save.Balance >= 200)
                {
                    Assert.That(save.TryUseTool("extraBox", 0, null), Is.True);
                }

                yield return new WaitForSeconds(0.5f);
                var balance = save.Balance;
                var boxes = page.Session.Board.BoxCount;
                Tap(page.Result.Button);
                yield return null;
                Assert.That(BootScene.App.Current, Is.EqualTo(BootScene.App.ShopPage));
                BootScene.App.Back();
                yield return BootScene.WaitForPage();
                Assert.That(page.Result.IsVisible, Is.True, "从商店回来仍停在失败页。");
                Assert.That(save.Balance, Is.EqualTo(balance));
                Assert.That(page.Session.Board.BoxCount, Is.EqualTo(boxes));
                yield break;
            }

            Assert.Fail("没有遇到可以加空盒的死局。");
        }

        /// <summary>M17：还能走但已无解时不收费，弹层给出撤回；撤回后回到上一步。</summary>
        [UnityTest]
        public IEnumerator Hint_OnAnUnsolvableBoardIsFreeAndOffersUndo()
        {
            var random = new System.Random(3);
            page.LoadLevel(10);
            while (page.Session.Outcome != BoardOutcome.Playing
                || LevelSolver.FindAny(page.Session.Board, SolverBudget.Default).Status != SolveStatus.Unsolvable)
            {
                if (page.Session.Outcome != BoardOutcome.Playing)
                {
                    page.LoadLevel(10);
                    yield return null;
                }

                var moves = SortRules.ListLegalMoves(page.Session.Board);
                var move = moves[random.Next(moves.Count)];
                yield return TapMove(move.From, move.To);
            }

            var steps = page.Session.History.Count;
            Tap(page.HintButton);
            yield return WaitForResult();
            yield return new WaitForSeconds(0.5f);
            Assert.That(page.Result.Title, Is.EqualTo("No way out from here"));
            Assert.That(BootScene.App.Save.HasFreeTool("hint"), Is.True);

            Tap(page.Result.PrimaryText == "Undo · Free" ? page.Result.Button : page.Result.SecondaryButton);
            yield return WaitUntilUnlocked();
            Assert.That(page.Result.IsVisible, Is.False);
            Assert.That(page.Session.History.Count, Is.EqualTo(steps - 1));
            Assert.That(page.HintButton.interactable, Is.True);
            AssertScreenMatchesBoard();
        }

        /// <summary>用过道具后杀进程，动画没播完的那一步也还在。</summary>
        [UnityTest]
        public IEnumerator Relaunch_RestoresTheBoardIncludingTheLastMove()
        {
            page.LoadLevel(4);
            yield return null;
            var path = page.Level.GetWitnessMoves();
            yield return TapMove(path[0].From, path[0].To);
            Tap(page.UndoButton);
            yield return WaitUntilUnlocked();
            Tap(page.Boxes[path[0].From]);
            Tap(page.Boxes[path[0].To]);
            Assert.That(page.IsInputLocked, Is.True);
            var board = Snapshot();

            yield return BootScene.Relaunch();
            BootScene.ClearThrough(3);
            BootScene.App.OpenLevel(4);
            yield return BootScene.WaitForPage();
            page = Object.FindAnyObjectByType<LevelPage>();
            Assert.That(Snapshot(), Is.EqualTo(board));
            Assert.That(page.Session.History.Count, Is.EqualTo(1));
            AssertScreenMatchesBoard();
        }

        /// <summary>iPhone SE 尺寸下，第 30 关的盒子落在道具栏上方。</summary>
        [UnityTest]
        public IEnumerator SmallScreen_KeepsBoxesAboveTheToolBar([Values(750, 1398, 2007)] int width)
        {
            yield return BootScene.OpenLevel(30, width, width switch { 750 => 1334, 1398 => 2034, _ => 2853 });
            page = Object.FindAnyObjectByType<LevelPage>();
            yield return null;

            var undo = (RectTransform)page.UndoButton.transform;
            var undoCorners = new Vector3[4];
            undo.GetWorldCorners(undoCorners);
            foreach (var box in page.Boxes)
            {
                var corners = new Vector3[4];
                ((RectTransform)box.transform).GetWorldCorners(corners);
                Assert.That(corners[0].y, Is.GreaterThan(undoCorners[1].y), "盒子压到了道具栏。");
            }
        }

        [UnityTest]
        public IEnumerator RetryButton_RestoresTheSameBoardMidGame()
        {
            page.LoadLevel(5);
            yield return null;
            var start = Snapshot();
            var move = page.Level.GetWitnessMoves()[0];
            yield return TapMove(move.From, move.To);
            Assert.That(Snapshot(), Is.Not.EqualTo(start));

            Tap(page.RetryButton);

            Assert.That(Snapshot(), Is.EqualTo(start));
            Assert.That(page.Session.History, Is.Empty);
        }

        /// <summary>M10：第 1 关有提示并高亮源盒和目标盒，几秒后消失。</summary>
        [UnityTest]
        public IEnumerator Level1Hint_HighlightsAMoveThenDisappears()
        {
            var move = page.Level.GetWitnessMoves()[0];
            Assert.That(page.Hint, Is.EqualTo("Tap a box, then tap another to move matching items."));
            Assert.That(page.Boxes[move.From].Highlight, Is.EqualTo(BoxHighlight.Selected));
            Assert.That(page.Boxes[move.To].Highlight, Is.EqualTo(BoxHighlight.Target));

            yield return new WaitForSeconds(3.2f);

            Assert.That(page.Hint, Is.Empty);
            Assert.That(page.Boxes.All(b => b.Highlight == BoxHighlight.None), Is.True);
        }

        /// <summary>M10：第 2 关开局提示一次，第 3 关等到部分放入出现时才提示，重开都不再提示。</summary>
        [UnityTest]
        public IEnumerator Level2And3Hints_ShowOnceWhenTheRuleFirstAppears()
        {
            page.LoadLevel(2);
            yield return null;
            Assert.That(page.Hint, Does.StartWith("An empty box"));
            page.Retry();
            Assert.That(page.Hint, Is.Empty);

            page.LoadLevel(3);
            yield return null;
            Assert.That(page.Hint, Is.Empty);
            var first = page.Level.GetWitnessMoves()[0];
            yield return TapMove(first.From, first.To);
            Assert.That(page.Hint, Does.StartWith("If the target box"));
            Assert.That(page.Boxes.Count(b => b.Highlight == BoxHighlight.Selected), Is.EqualTo(1));

            page.Retry();
            yield return TapMove(first.From, first.To);
            Assert.That(page.Hint, Is.Empty);
        }

        /// <summary>按钮在弹层里的高度，不受出现动画的缩放影响。</summary>
        static float HeightOnScreen(PressButton button) => button.transform.parent.localPosition.y + button.transform.localPosition.y;

        PressButton RetryOnResult()
        {
            if (page.Result.PrimaryText == "Retry")
            {
                return page.Result.Button;
            }

            Assert.That(page.Result.SecondaryText, Is.EqualTo("Retry"));
            return page.Result.SecondaryButton;
        }

        string Snapshot() => Describe(page.Session.Board);

        static string Describe(BoardState board) =>
            string.Join(" | ", Enumerable.Range(0, board.BoxCount).Select(i => string.Join(",", board.GetBox(i))));

        /// <summary>T8：画面上每盒的图案顺序与规则状态完全一致。</summary>
        void AssertScreenMatchesBoard()
        {
            var board = page.Session.Board;
            Assert.That(page.Boxes.Count, Is.EqualTo(board.BoxCount));
            for (var i = 0; i < board.BoxCount; i++)
            {
                var shown = board.GetBox(i).Select((shade, slot) => board.IsRevealed(i, slot) ? patterns[shade] : "hidden");
                Assert.That(page.Boxes[i].ShownPatterns, Is.EqualTo(shown), $"第 {i} 盒");
            }
        }

        /// <summary>点源盒再点目标盒，然后等输入锁解开。</summary>
        IEnumerator TapMove(int from, int to)
        {
            Tap(page.Boxes[from]);
            Tap(page.Boxes[to]);
            yield return WaitUntilUnlocked();
        }

        IEnumerator WaitUntilUnlocked()
        {
            while (page.IsInputLocked)
            {
                yield return null;
            }
        }

        static IEnumerator WaitUntil(System.Func<bool> done)
        {
            for (var frame = 0; frame < 600 && !done(); frame++)
            {
                yield return null;
            }

            Assert.That(done(), Is.True);
        }

        /// <summary>等整关庆祝结束、结算层出现。</summary>
        IEnumerator WaitForResult()
        {
            for (var frame = 0; frame < 600 && !page.Result.IsVisible; frame++)
            {
                yield return null;
            }

            Assert.That(page.Result.IsVisible, Is.True);
        }

        static void Tap(Component target)
        {
            var rect = (RectTransform)target.transform;
            TapScreen(rect.TransformPoint(rect.rect.center));
        }

        static void TapScreen(Vector2 position)
        {
            var pointer = new PointerEventData(EventSystem.current) { position = position };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty, $"屏幕坐标 {position} 没有点到任何控件。");
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }
    }
}
