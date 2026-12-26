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
    /// <summary>表现与手感：逻辑先行、输入锁、时长、声音和震动。每帧固定推进 1/60 秒。</summary>
    public sealed class PresentationTests
    {
        const float Frame = 1f / 60f;

        LevelPage page;
        readonly List<(FeedbackCue Cue, float Pitch, int Frame)> sounds = new List<(FeedbackCue, float, int)>();
        readonly List<(FeedbackCue Cue, int Frame)> haptics = new List<(FeedbackCue, int)>();

        [UnitySetUp]
        public IEnumerator OpenBootScene()
        {
            Time.captureDeltaTime = Frame;
            SceneManager.LoadScene("Boot");
            yield return null;
            yield return null;
            page = Object.FindAnyObjectByType<LevelPage>();
            sounds.Clear();
            haptics.Clear();
            page.Feedback.SoundPlayed += (cue, pitch) => sounds.Add((cue, pitch, Time.frameCount));
            page.Feedback.HapticPlayed += cue => haptics.Add((cue, Time.frameCount));
        }

        [TearDown]
        public void RestoreClock() => Time.captureDeltaTime = 0f;

        /// <summary>T5：口红还没飞到，盘面数据已经是移动后的结果。</summary>
        [UnityTest]
        public IEnumerator Board_IsAlreadySettledWhileItemsFly()
        {
            var move = page.Level.GetWitnessMoves()[0];
            SortRules.TryApplyMove(page.Session.Board, move.From, move.To, out var expected, out _);
            Tap(move.From);
            Tap(move.To);
            yield return null;

            Assert.That(page.IsInputLocked, Is.True);
            Assert.That(sounds.Any(s => s.Cue == FeedbackCue.Land), Is.False);
            for (var i = 0; i < expected.BoxCount; i++)
            {
                Assert.That(page.Session.Board.GetBox(i), Is.EqualTo(expected.GetBox(i)));
            }
        }

        /// <summary>T6：移动期间把每个盒子都连点一遍，不会产生第二次移动，也不会选中。</summary>
        [UnityTest]
        public IEnumerator TapsDuringMove_AreIgnored()
        {
            var move = page.Level.GetWitnessMoves()[0];
            Tap(move.From);
            Tap(move.To);
            while (page.IsInputLocked)
            {
                for (var i = 0; i < page.Boxes.Count; i++)
                {
                    Tap(i);
                }

                yield return null;
            }

            Assert.That(page.Session.History.Count, Is.EqualTo(1));
            Assert.That(page.Session.SelectedBox, Is.Null);
        }

        /// <summary>A3 和 A4：整叠在 0.2 到 0.3 秒内落完，每件一声、一次轻震，且在同一帧。</summary>
        [UnityTest]
        public IEnumerator DefaultMove_LandsInTimeWithAlignedSoundAndHaptic([Values(1, 2, 3)] int count)
        {
            yield return GoToMoveOf(count);
            var move = SortRules.ListLegalMoves(page.Session.Board).First(m => m.Count == count);
            var target = page.Boxes[move.To];
            Tap(move.From);
            var start = Time.time;
            Tap(move.To);
            var item = target.Items.Last();
            var from = item.Position;
            var peak = float.MinValue;
            while (page.IsInputLocked)
            {
                yield return null;
                peak = Mathf.Max(peak, item.Position.y);
            }

            Assert.That(Time.time - start, Is.InRange(0.2f, 0.3f + Frame));
            Assert.That(peak, Is.GreaterThan(Mathf.Max(from.y, item.Position.y) + 15f), "轨迹应高过起点和终点。");
            var lands = sounds.Where(s => s.Cue == FeedbackCue.Land).ToArray();
            Assert.That(lands.Length, Is.EqualTo(count));
            Assert.That(haptics.Where(h => h.Cue == FeedbackCue.Land).Select(h => h.Frame), Is.EqualTo(lands.Select(l => l.Frame)));

            var lowest = float.MaxValue;
            var rest = target.GetSlotPosition(target.Items.Count - 1).y;
            for (var i = 0; i < 12; i++)
            {
                lowest = Mathf.Min(lowest, item.Position.y);
                yield return null;
            }

            Assert.That(rest - lowest, Is.InRange(2f, 4.1f), "落入后应有小幅回弹。");
            Assert.That(item.Position.y, Is.EqualTo(rest).Within(0.01f));
        }

        /// <summary>上浮的一叠画在盒面之前，盒沿不压图案；取消后回到盒内。</summary>
        [UnityTest]
        public IEnumerator SelectedItems_AreDrawnInFrontOfTheBox()
        {
            var from = page.Level.GetWitnessMoves()[0].From;
            var items = page.Boxes[from].Items;
            Tap(from);
            yield return new WaitForSeconds(0.2f);
            var raised = page.Boxes[from].RaisedCount;
            for (var i = 0; i < items.Count; i++)
            {
                Assert.That(items[i].IsInFront, Is.EqualTo(i >= items.Count - raised));
            }

            Tap(from);
            yield return new WaitForSeconds(0.2f);
            Assert.That(items.Any(i => i.IsInFront), Is.False);
        }

        [UnityTest]
        public IEnumerator FastMove_IsShorterWithTheSameResult()
        {
            var move = page.Level.GetWitnessMoves()[0];
            var durations = new List<float>();
            var results = new List<string>();
            foreach (var fast in new[] { false, true })
            {
                page.Settings.fastMoveEnabled = fast;
                page.Retry();
                yield return null;
                Tap(move.From);
                var start = Time.time;
                Tap(move.To);
                yield return WaitUntilUnlocked();
                durations.Add(Time.time - start);
                results.Add(string.Join("|", page.Boxes.Select(b => string.Join(",", b.ShownPatterns))));
            }

            Assert.That(durations[1], Is.LessThan(durations[0] - 0.05f));
            Assert.That(results[1], Is.EqualTo(results[0]));
        }

        /// <summary>A2：非法放入抖约 0.2 秒并锁输入，结束后可以立刻再选，盘面不变。</summary>
        [UnityTest]
        public IEnumerator Reject_ShakesBrieflyAndKeepsTheBoard()
        {
            page.LoadLevel(4);
            yield return null;
            var legal = SortRules.ListLegalMoves(page.Session.Board);
            var from = legal[0].From;
            var to = Enumerable.Range(0, page.Boxes.Count).First(i => i != from && legal.All(m => m.From != from || m.To != i));
            var before = page.Session.Board;
            Tap(from);
            yield return new WaitForSeconds(0.2f);
            var item = page.Boxes[from].Items.Last();
            var center = item.Position.x;
            var start = Time.time;
            Tap(to);
            Assert.That(page.IsInputLocked, Is.True);
            float left = 0f, right = 0f;
            while (page.IsInputLocked)
            {
                yield return null;
                left = Mathf.Min(left, item.Position.x - center);
                right = Mathf.Max(right, item.Position.x - center);
            }

            Assert.That(Time.time - start, Is.EqualTo(0.2f).Within(2f * Frame));
            Assert.That(left, Is.LessThan(-1f));
            Assert.That(right, Is.GreaterThan(1f));
            Assert.That(page.Session.Board, Is.SameAs(before));
            Assert.That(sounds.Last().Cue, Is.EqualTo(FeedbackCue.Reject));

            Tap(from);
            Assert.That(page.Session.SelectedBox, Is.EqualTo(from));
        }

        /// <summary>T12：上一次的回弹和高光没播完就接着操作，后面每一步的声音和震动仍逐件对齐。</summary>
        [UnityTest]
        public IEnumerator BackToBackMoves_KeepSoundAndHapticAligned()
        {
            page.LoadLevel(30);
            yield return null;
            var witness = page.Level.GetWitnessMoves();
            foreach (var move in witness)
            {
                Tap(move.From);
                Tap(move.To);
                yield return WaitUntilUnlocked();
            }

            Assert.That(page.Session.Outcome, Is.EqualTo(BoardOutcome.Won));
            var lands = sounds.Where(s => s.Cue == FeedbackCue.Land).ToArray();
            Assert.That(lands.Length, Is.EqualTo(witness.Sum(m => m.Count)));
            Assert.That(haptics.Where(h => h.Cue == FeedbackCue.Land).Select(h => h.Frame), Is.EqualTo(lands.Select(l => l.Frame)));
            Assert.That(sounds.Count(s => s.Cue == FeedbackCue.BoxComplete), Is.EqualTo(8));
            Assert.That(sounds.Count(s => s.Cue == FeedbackCue.LevelComplete), Is.EqualTo(1));

            // 动画全部停下后，每支口红都在自己的格位上。
            yield return new WaitForSeconds(1.5f);
            foreach (var box in page.Boxes)
            {
                for (var slot = 0; slot < box.Items.Count; slot++)
                {
                    Assert.That(box.Items[slot].IsInFront, Is.False);
                    Assert.That(Vector2.Distance(box.Items[slot].Position, box.GetSlotPosition(slot)), Is.LessThan(0.01f));
                }
            }
        }

        [UnityTest]
        public IEnumerator HapticsOff_KeepsSoundAndLogic()
        {
            page.Settings.hapticsEnabled = false;
            var move = page.Level.GetWitnessMoves()[0];
            Tap(move.From);
            Tap(move.To);
            yield return WaitUntilUnlocked();

            Assert.That(haptics, Is.Empty);
            Assert.That(sounds.Count(s => s.Cue == FeedbackCue.Land), Is.EqualTo(move.Count));
            Assert.That(page.Session.History.Count, Is.EqualTo(1));
        }

        /// <summary>移动途中重开，要立刻回到原盘并解锁，之后也不会再冒出旧的落入声。</summary>
        [UnityTest]
        public IEnumerator RetryDuringMove_CancelsTheAnimation()
        {
            var move = page.Level.GetWitnessMoves()[0];
            Tap(move.From);
            Tap(move.To);
            yield return null;
            page.Retry();

            Assert.That(page.IsInputLocked, Is.False);
            yield return new WaitForSeconds(0.5f);
            Assert.That(sounds.Any(s => s.Cue == FeedbackCue.Land), Is.False);
            Assert.That(page.Session.History, Is.Empty);
            Assert.That(page.Boxes.SelectMany(b => b.Items).All(i => i.gameObject.activeInHierarchy), Is.True);
        }

        [UnityTest]
        public IEnumerator Win_CelebratesBeforeShowingTheResult()
        {
            foreach (var move in page.Level.GetWitnessMoves())
            {
                Tap(move.From);
                Tap(move.To);
                yield return WaitUntilUnlocked();
            }

            Assert.That(page.Result.IsVisible, Is.False);
            yield return new WaitForSeconds(0.8f);
            Assert.That(page.Result.IsVisible, Is.False);
            yield return new WaitForSeconds(0.2f);
            Assert.That(page.Result.IsVisible, Is.True);
        }

        /// <summary>A7：连续放入逐级升高，到顶后保持；停顿超过 2.5 秒或重置后回到起点。</summary>
        [Test]
        public void ComboPitch_RisesThenHoldsThenResets()
        {
            var combo = new ComboPitch();
            var pitches = Enumerable.Range(0, 10).Select(i => combo.Next(i)).ToArray();

            Assert.That(pitches[0], Is.EqualTo(1f));
            for (var i = 1; i <= 7; i++)
            {
                Assert.That(pitches[i], Is.GreaterThan(pitches[i - 1]));
            }

            Assert.That(pitches[9], Is.EqualTo(pitches[7]));
            Assert.That(combo.Next(9f + 2.6f), Is.EqualTo(1f));
            Assert.That(combo.Next(12f), Is.GreaterThan(1f));
            combo.Reset();
            Assert.That(combo.Next(12.5f), Is.EqualTo(1f));
        }

        /// <summary>沿某一关的合法走法找到能一次移动 count 件的局面，并停在那里。</summary>
        IEnumerator GoToMoveOf(int count)
        {
            for (var id = 1; id <= LevelCurve.LevelCount; id++)
            {
                page.LoadLevel(id);
                yield return null;
                if (SortRules.ListLegalMoves(page.Session.Board).Any(m => m.Count == count))
                {
                    yield break;
                }
            }

            Assert.Fail($"没有哪一关开局能一次移动 {count} 件。");
        }

        IEnumerator WaitUntilUnlocked()
        {
            while (page.IsInputLocked)
            {
                yield return null;
            }
        }

        void Tap(int box) => page.Boxes[box].OnPointerClick(new PointerEventData(EventSystem.current));
    }
}
