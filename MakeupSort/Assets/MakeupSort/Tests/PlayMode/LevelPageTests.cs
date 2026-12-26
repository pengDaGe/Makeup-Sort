using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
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
            SceneManager.LoadScene("Boot");
            yield return null;
            yield return null;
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

            var top = SortRules.GetTopRun(page.Session.Board.GetBox(move.From)).Length;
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

            Tap(page.Result.Button);

            Assert.That(page.Result.IsVisible, Is.False);
            Assert.That(page.Level.Seed, Is.EqualTo(seed));
            Assert.That(Snapshot(), Is.EqualTo(start));
            AssertScreenMatchesBoard();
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
                Assert.That(page.Boxes[i].ShownPatterns, Is.EqualTo(board.GetBox(i).Select(shade => patterns[shade])), $"第 {i} 盒");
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
