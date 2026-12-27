using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MakeupSort.Runtime.Tests
{
    /// <summary>页面流：启动、首页、设置、How to Play、金币显示和结算去向。点击都走射线检测。</summary>
    public sealed class PageFlowTests
    {
        GameApp app;
        readonly List<FeedbackCue> sounds = new List<FeedbackCue>();

        [UnitySetUp]
        public IEnumerator OpenHome()
        {
            Time.captureDeltaTime = 1f / 60f;
            yield return BootScene.OpenHome();
            app = BootScene.App;
            sounds.Clear();
            app.Feedback.SoundPlayed += (cue, _) => sounds.Add(cue);
        }

        [TearDown]
        public void RestoreClock() => Time.captureDeltaTime = 0f;

        [UnityTest]
        public IEnumerator Home_ShowsProgressAndThreeLevelStates()
        {
            Assert.That(app.Home.ProgressText, Is.EqualTo("Level 1 / 30"));
            Assert.That(app.Home.LevelButtons.Count, Is.EqualTo(30));
            Assert.That(app.Home.Coins.AmountText, Is.EqualTo("300"));
            BootScene.ClearThrough(3);

            yield return Tap(app.Home.SettingsButton);
            yield return Tap(app.SettingsPage.BackButton);

            Assert.That(app.Home.ProgressText, Is.EqualTo("Level 4 / 30"));
            AssertMarks(1, cleared: true);
            AssertMarks(4, ring: true);
            AssertMarks(5, locked: true);
            AssertMarks(11, locked: true);
            Assert.That(app.Home.Coins.AmountText, Is.EqualTo("410"));
            Assert.That(LevelsWith("Gift"), Is.EqualTo(new[] { 5, 10, 20 }), "第 3 关的礼物已经领过。");
            Assert.That(LevelsWith("Difficulty"), Is.EqualTo(new[] { 10, 14, 18, 22, 25, 26, 28, 29 }));
            Assert.That(app.Home.LevelButtons[4].interactable, Is.False);
            Assert.That(app.Home.LevelButtons[10].GetComponentInChildren<Text>().text, Is.EqualTo("11"));

            yield return Tap(app.Home.LevelButtons[4]);
            Assert.That(app.Current, Is.SameAs(app.Home), "未解锁的关点了没有反应。");
            yield return Tap(app.Home.LevelButtons[1]);
            Assert.That(app.Current, Is.SameAs(app.Level));
            Assert.That(app.Level.Level.LevelId, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator Continue_OpensTheCurrentLevelAndBackReturnsHome()
        {
            BootScene.ClearThrough(1);
            yield return Tap(app.Home.ContinueButton);
            Assert.That(app.Current, Is.SameAs(app.Level));
            Assert.That(app.Level.Level.LevelId, Is.EqualTo(2));
            Assert.That(sounds, Is.EqualTo(new[] { FeedbackCue.Click }));

            yield return Tap(app.Level.HomeButton);
            Assert.That(app.Current, Is.SameAs(app.Home));
        }

        /// <summary>T9、M5：杀掉应用再打开，进度、金币、设置和已看过的提示都还在。</summary>
        [UnityTest]
        public IEnumerator Relaunch_KeepsProgressCoinsSettingsAndHints()
        {
            yield return Tap(app.Home.ContinueButton);
            Assert.That(app.Level.Hint, Is.Not.Empty);
            yield return PlayWitness();
            yield return Tap(app.Level.SettingsButton);
            yield return Tap(app.SettingsPage.Rows[2]);

            yield return BootScene.Relaunch();
            app = BootScene.App;
            Assert.That(app.Home.ProgressText, Is.EqualTo("Level 2 / 30"));
            Assert.That(app.Home.Coins.AmountText, Is.EqualTo("320"));
            Assert.That(app.Settings.fastMoveEnabled, Is.True);
            yield return Tap(app.Home.LevelButtons[0]);
            Assert.That(app.Level.Hint, Is.Empty);
        }

        /// <summary>M21：对局中收到备份，盘面不动，余额刷新；回到首页看到合并后的进度。</summary>
        [UnityTest]
        public IEnumerator CloudDataArrivingMidGame_OnlyRefreshesCoins()
        {
            yield return Tap(app.Home.ContinueButton);
            var board = app.Level.Session.Board;
            var other = new PlayerRecord();
            other.ClearedLevelIds.UnionWith(new[] { 1, 2 });
            other.Income["start"] = 300;
            other.Income["level:1"] = 20;
            other.Income["level:2"] = 20;
            BootScene.Cloud.Receive("save:other", other.ToJson());
            yield return new WaitForSeconds(0.8f);

            Assert.That(app.Level.Session.Board, Is.SameAs(board));
            Assert.That(app.Level.Coins.AmountText, Is.EqualTo("340"));
            yield return Tap(app.Level.HomeButton);
            Assert.That(app.Home.ProgressText, Is.EqualTo("Level 3 / 30"));
        }

        /// <summary>M23 的写死文字检查：中文和日文界面里除了主标题和 iCloud、App，不应出现英文单词。</summary>
        [UnityTest]
        public IEnumerator ChineseAndJapaneseUi_HasNoHardCodedEnglish([Values("zh-Hans-CN", "ja-JP")] string language)
        {
            yield return BootScene.OpenHome(language: language);
            app = BootScene.App;
            BootScene.ClearThrough(9);
            app.OpenLevel(10);
            yield return BootScene.WaitForPage();
            Assert.That(app.Level.Intro, Is.EqualTo(language == "ja-JP" ? "難しい · 50コイン" : "困难 · 50 金币"));
            yield return Win();

            var english = new Page[] { app.Home, app.Level, app.SettingsPage, app.Guide, app.Vanity, app.ShopPage }
                .SelectMany(page => page.GetComponentsInChildren<Text>(true))
                .Select(text => text.text.Replace("iCloud", "").Replace("App", ""))
                .Where(text => !text.StartsWith("Makeup Sort"))
                .Where(text => System.Text.RegularExpressions.Regex.IsMatch(text, "[A-Za-z]"));
            Assert.That(english, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Win_RecordsProgressAndOffersNextOrHome()
        {
            yield return Tap(app.Home.ContinueButton);
            yield return Win();
            Assert.That(app.Save.CurrentLevelId, Is.EqualTo(2));
            Assert.That(app.Level.Result.PrimaryText, Is.EqualTo("Next Level"));
            Assert.That(app.Level.Result.CoinText, Is.EqualTo("+20"));
            Assert.That(app.Level.Result.MilestoneText, Is.Null);
            Assert.That(app.Level.Coins.AmountText, Is.EqualTo("320"));

            yield return Tap(app.Level.Result.SecondaryButton);
            Assert.That(app.Current, Is.SameAs(app.Home));
            Assert.That(app.Home.ProgressText, Is.EqualTo("Level 2 / 30"));

            yield return Tap(app.Home.ContinueButton);
            Assert.That(app.Level.Level.LevelId, Is.EqualTo(2));
            Assert.That(app.Level.Result.IsVisible, Is.False);
        }

        /// <summary>M3：第 10 关之后直接进入第 11 关。难关显示难度和奖励，里程碑单独一行，重玩都不再出现。</summary>
        [UnityTest]
        public IEnumerator Level10Win_ShowsBothRewardsAndNextOpensLevel11()
        {
            BootScene.ClearThrough(9);
            app.OpenLevel(10);
            yield return BootScene.WaitForPage();
            Assert.That(app.Level.Intro, Is.EqualTo("Hard · 50 coins"));
            yield return Win();
            Assert.That(app.Level.Intro, Is.Empty);
            Assert.That(app.Level.Result.CoinText, Is.EqualTo("+50"));
            Assert.That(app.Level.Result.MilestoneText, Is.EqualTo("Milestone +100"));
            Assert.That(app.Level.Coins.AmountText, Is.EqualTo("730"));

            yield return Tap(app.Level.Result.Button);
            Assert.That(app.Current, Is.SameAs(app.Level));
            Assert.That(app.Level.Level.LevelId, Is.EqualTo(11));
            Assert.That(app.Level.Intro, Is.Empty, "普通关不标难度。");

            app.OpenLevel(10);
            Assert.That(app.Level.Intro, Is.EqualTo("Hard"));
            yield return new WaitForSeconds(0.3f);
            yield return Win();
            Assert.That(app.Level.Result.CoinText, Is.Null);
            Assert.That(app.Level.Result.MilestoneText, Is.Null);
            Assert.That(app.Save.Balance, Is.EqualTo(730));
        }

        [UnityTest]
        public IEnumerator Level30Win_OnlyOffersHome()
        {
            BootScene.ClearThrough(29);
            app.OpenLevel(30);
            yield return BootScene.WaitForPage();
            yield return Win();
            Assert.That(app.Level.Result.PrimaryText, Is.EqualTo("Home"));
            Assert.That(app.Level.Result.SecondaryButton.gameObject.activeSelf, Is.False);

            yield return Tap(app.Level.Result.Button);
            Assert.That(app.Current, Is.SameAs(app.Home));
        }

        /// <summary>移动途中打开设置再返回：盘面是移动后的结果，输入不会一直锁着。</summary>
        [UnityTest]
        public IEnumerator SettingsDuringMove_ReturnsToTheSettledBoard()
        {
            yield return Tap(app.Home.ContinueButton);
            var level = app.Level;
            var move = level.Level.GetWitnessMoves()[0];
            Click(level.Boxes[move.From]);
            Click(level.Boxes[move.To]);
            yield return null;
            Assert.That(level.IsInputLocked, Is.True);
            var board = level.Session.Board;

            yield return Tap(level.SettingsButton);
            Assert.That(app.Current, Is.SameAs(app.SettingsPage));
            yield return Tap(app.SettingsPage.BackButton);

            Assert.That(app.Current, Is.SameAs(level));
            Assert.That(level.Session.Board, Is.SameAs(board));
            Assert.That(level.IsInputLocked, Is.False);
            for (var i = 0; i < level.Boxes.Count; i++)
            {
                Assert.That(level.Boxes[i].ShownPatterns.Count, Is.EqualTo(board.GetBox(i).Count));
            }
        }

        [UnityTest]
        public IEnumerator SettingsDuringCelebration_StillShowsTheResult()
        {
            yield return Tap(app.Home.ContinueButton);
            yield return PlayWitness();
            Assert.That(app.Level.Result.IsVisible, Is.False);
            yield return Tap(app.Level.SettingsButton);
            yield return Tap(app.SettingsPage.BackButton);
            Assert.That(app.Level.Result.IsVisible, Is.True);
            Assert.That(app.Level.Result.Title, Is.EqualTo("Level Complete"));
        }

        [UnityTest]
        public IEnumerator PrivacyPolicy_OpensInThePlayersLanguage([Values("en", "ja")] string language)
        {
            yield return BootScene.OpenHome(language: language);
            app = BootScene.App;
            var original = AppEnvironment.OpenUrl;
            var opened = new List<string>();
            AppEnvironment.OpenUrl = opened.Add;
            yield return Tap(app.Home.SettingsButton);
            yield return Tap(app.SettingsPage.Rows[5]);
            AppEnvironment.OpenUrl = original;
            Assert.That(opened, Is.EqualTo(new[] { AppLinks.GetPrivacyPolicy(language) }));
            Assert.That(opened[0], Does.StartWith("https://").And.EndWith(language));
            Assert.That(app.Current, Is.SameAs(app.SettingsPage));
        }

        /// <summary>M2、M3、M14：从新存档开始，只点屏幕上的按钮和盒子，按顺序打完 30 关，一次购买都没有。</summary>
        [UnityTest]
        [Timeout(900000)]
        public IEnumerator NewPlayer_FinishesAllLevelsInARowWithoutPaying()
        {
            Time.captureDeltaTime = 1f / 20f;
            yield return Tap(app.Home.ContinueButton);
            for (var id = 1; id <= LevelCurve.LevelCount; id++)
            {
                Assert.That(app.Level.Level.LevelId, Is.EqualTo(id));
                if (app.Level.Unlock.IsVisible)
                {
                    yield return new WaitForSeconds(0.6f);
                    yield return Tap(app.Level.Unlock.ContinueButton);
                    yield return new WaitForSeconds(0.4f);
                }

                yield return Win();
                yield return Tap(app.Level.Result.Button);
            }

            Assert.That(app.Current, Is.SameAs(app.Home));
            Assert.That(LevelsWith("Cleared").Length, Is.EqualTo(LevelCurve.LevelCount));
            Assert.That(app.Save.Balance, Is.EqualTo(1550));
            Assert.That(BootScene.Store.Requested, Is.Null);
            Assert.That(BootScene.Events.Count(e => e.Name == AnalyticsEvents.ItemUnlocked), Is.EqualTo(Milestones.LevelIds.Count));
            yield return BootScene.Relaunch();
            Assert.That(BootScene.App.Save.Balance, Is.EqualTo(1550));
        }

        [UnityTest]
        public IEnumerator Settings_KeepTheLockedOrderAndApplyAtOnce()
        {
            yield return Tap(app.Home.SettingsButton);
            var page = app.SettingsPage;
            Assert.That(page.RowTitles, Is.EqualTo(new[]
            {
                "Sound", "Haptics", "Move Speed", "Color Assist", "How to Play", "Privacy Policy", "Add 1000 Coins"
            }));

            sounds.Clear();
            yield return Tap(page.Rows[0]);
            Assert.That(app.Settings.sfxEnabled, Is.False);
            Assert.That(sounds, Is.Empty, "关掉声音的这一下不再出声。");
            yield return Tap(page.Rows[0]);
            Assert.That(sounds.Count, Is.EqualTo(1));

            yield return Tap(page.Rows[1]);
            yield return Tap(page.Rows[2]);
            yield return Tap(page.Rows[3]);
            Assert.That(app.Settings.hapticsEnabled, Is.False);
            Assert.That(app.Settings.fastMoveEnabled, Is.True);
            Assert.That(app.Settings.colorBlindAssistEnabled, Is.False);
        }

        /// <summary>色盲辅助只换图案的强弱，盘面和图案编号不变。</summary>
        [UnityTest]
        public IEnumerator ColorAssist_OnlyChangesPatternStrength()
        {
            yield return Tap(app.Home.ContinueButton);
            var item = app.Level.Boxes.First(b => b.Items.Count > 0).Items[0];
            var strong = item.transform.Find("Art").GetComponent<Image>().sprite.name;
            var pattern = item.PatternId;
            yield return Tap(app.Level.SettingsButton);
            yield return Tap(app.SettingsPage.Rows[3]);
            yield return Tap(app.SettingsPage.BackButton);

            item = app.Level.Boxes.First(b => b.Items.Count > 0).Items[0];
            Assert.That(item.transform.Find("Art").GetComponent<Image>().sprite.name, Is.EqualTo(strong + "_soft"));
            Assert.That(item.PatternId, Is.EqualTo(pattern));
        }

        /// <summary>M9：三页、按钮、滑动、Got it 和顶栏返回，进度和盘面不变。</summary>
        [UnityTest]
        public IEnumerator Guide_TurnsPagesAndReturnsToSettings()
        {
            yield return Tap(app.Home.ContinueButton);
            var board = app.Level.Session.Board;
            yield return Tap(app.Level.SettingsButton);
            yield return Tap(app.SettingsPage.Rows[4]);
            var guide = app.Guide;
            Assert.That(app.Current, Is.SameAs(guide));
            Assert.That(guide.Step, Is.Zero);
            Assert.That(guide.StepTitle, Is.EqualTo("Move matching items"));
            Assert.That(guide.BackButton.interactable, Is.False);

            yield return Tap(guide.NextButton);
            Assert.That(guide.StepTitle, Is.EqualTo("Use an empty box"));
            yield return Tap(guide.BackButton);
            Assert.That(guide.Step, Is.Zero);

            Swipe(120f);
            Assert.That(guide.Step, Is.Zero, "第一页不能再往前翻。");
            Swipe(-120f);
            Assert.That(guide.Step, Is.EqualTo(1));
            Swipe(-15f);
            Assert.That(guide.Step, Is.EqualTo(1), "滑动太短应回到原页。");
            Swipe(-120f);
            Assert.That(guide.StepTitle, Is.EqualTo("Fill only what fits"));
            Assert.That(guide.NextText, Is.EqualTo("Got it"));
            yield return new WaitForSeconds(0.3f);

            yield return Tap(guide.NextButton);
            Assert.That(app.Current, Is.SameAs(app.SettingsPage));

            yield return Tap(app.SettingsPage.Rows[4]);
            Assert.That(guide.Step, Is.Zero, "每次都从第一页开始。");
            yield return Tap(guide.CloseButton);
            yield return Tap(app.SettingsPage.BackButton);
            Assert.That(app.Current, Is.SameAs(app.Level));
            Assert.That(app.Level.Session.Board, Is.SameAs(board));
            Assert.That(app.Save.CurrentLevelId, Is.EqualTo(1));
        }

        /// <summary>A12：按下缩到 0.95，不可点时 40% 不透明度且不响应。</summary>
        [UnityTest]
        public IEnumerator Buttons_HaveThreeStates()
        {
            var button = app.Home.ContinueButton;
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            var body = button.Body;
            Assert.That(body.localScale.x, Is.EqualTo(1f));
            button.OnPointerDown(pointer);
            Assert.That(body.localScale.x, Is.EqualTo(0.95f).Within(0.001f));
            button.OnPointerUp(pointer);
            Assert.That(body.localScale.x, Is.EqualTo(1f));

            button.interactable = false;
            Assert.That(body.GetComponent<CanvasGroup>().alpha, Is.EqualTo(0.4f).Within(0.001f));
            yield return Tap(button);
            Assert.That(app.Current, Is.SameAs(app.Home));
        }

        /// <summary>从 iPhone SE 到 Pro Max，所有按钮的点击范围不小于 44 pt，且不出屏幕。</summary>
        [UnityTest]
        public IEnumerator Buttons_AreLargeEnoughAndInsideTheScreen([Values(750, 1206, 1320, 1398, 2007)] int width)
        {
            var height = width switch { 750 => 1334, 1206 => 2622, 1398 => 2034, 2007 => 2853, _ => 2868 };
            yield return BootScene.OpenHome(width, height);
            app = BootScene.App;
            Assert.That(new Vector2Int(Screen.width, Screen.height), Is.EqualTo(new Vector2Int(width, height)));
            BootScene.ClearThrough(9);
            app.OpenLevel(10);
            yield return BootScene.WaitForPage();
            yield return Win();
            var pages = new Page[] { app.Home, app.Level, app.SettingsPage, app.Guide };
            foreach (var page in pages)
            {
                var safe = GetScreenRect((RectTransform)app.transform);
                foreach (var button in page.GetComponentsInChildren<PressButton>(true))
                {
                    var rect = (RectTransform)button.transform;
                    Assert.That(Mathf.Min(rect.rect.width, rect.rect.height), Is.GreaterThanOrEqualTo(44f), $"{page.name}/{button.name}");
                    var area = GetScreenRect(rect);
                    Assert.That(safe.Contains(area.min) && safe.Contains(area.max), Is.True, $"{page.name}/{button.name} 超出屏幕。");
                }
            }
        }

        [UnityTest]
        public IEnumerator HowToPlay_IsOnlyInSettings()
        {
            var texts = new Component[] { app.Home, app.Level }
                .SelectMany(page => page.GetComponentsInChildren<Text>(true)).Select(text => text.text);
            Assert.That(texts, Has.None.EqualTo("How to Play"));
            yield break;
        }

        /// <summary>列表里显示着某个标记的关号。</summary>
        int[] LevelsWith(string mark) => Enumerable.Range(1, LevelCurve.LevelCount)
            .Where(id => app.Home.LevelButtons[id - 1].Body.Find(mark) is Transform found && found && found.gameObject.activeSelf).ToArray();

        void AssertMarks(int levelId, bool cleared = false, bool ring = false, bool locked = false)
        {
            var body = app.Home.LevelButtons[levelId - 1].Body;
            Assert.That(body.Find("Cleared").gameObject.activeSelf, Is.EqualTo(cleared), $"第 {levelId} 关对勾");
            Assert.That(body.Find("Ring").GetComponent<Image>().enabled, Is.EqualTo(ring), $"第 {levelId} 关描边");
            Assert.That(body.Find("Lock").gameObject.activeSelf, Is.EqualTo(locked), $"第 {levelId} 关锁");
        }

        IEnumerator PlayWitness()
        {
            foreach (var move in app.Level.Level.GetWitnessMoves())
            {
                Click(app.Level.Boxes[move.From]);
                Click(app.Level.Boxes[move.To]);
                while (app.Level.IsInputLocked)
                {
                    yield return null;
                }
            }
        }

        IEnumerator Win()
        {
            yield return PlayWitness();
            while (!app.Level.Result.IsVisible)
            {
                yield return null;
            }

            // 等弹层展开、金币数字滚完。
            yield return new WaitForSeconds(0.6f);
        }

        /// <summary>点一下，再等目标页淡入完成。</summary>
        static IEnumerator Tap(Component target)
        {
            Click(target);
            yield return BootScene.WaitForPage();
            yield return null;
        }

        static void Click(Component target)
        {
            var hit = Raycast(target, out var pointer);
            ExecuteEvents.ExecuteHierarchy(hit, pointer, ExecuteEvents.pointerClickHandler);
        }

        void Swipe(float points)
        {
            var hit = Raycast(app.Guide, out var pointer);
            var handler = ExecuteEvents.GetEventHandler<IDragHandler>(hit);
            Assert.That(handler, Is.SameAs(app.Guide.gameObject));
            pointer.pressPosition = pointer.position;
            ExecuteEvents.Execute(handler, pointer, ExecuteEvents.beginDragHandler);
            pointer.position += Vector2.right * points * app.transform.lossyScale.x;
            ExecuteEvents.Execute(handler, pointer, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(handler, pointer, ExecuteEvents.endDragHandler);
        }

        static GameObject Raycast(Component target, out PointerEventData pointer)
        {
            var rect = (RectTransform)target.transform;
            pointer = new PointerEventData(EventSystem.current)
            {
                position = rect.TransformPoint(rect.rect.center),
                button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty, $"{target.name} 的位置没有点到任何控件。");
            return hits[0].gameObject;
        }

        static Rect GetScreenRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x - 0.01f, corners[0].y - 0.01f, corners[2].x, corners[2].y);
        }
    }
}
