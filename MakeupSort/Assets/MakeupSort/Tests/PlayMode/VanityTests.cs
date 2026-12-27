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
    /// <summary>主题关、解锁弹层和梳妆台，对应 M18 到 M20。点击都走射线检测。</summary>
    public sealed class VanityTests
    {
        GameApp app;
        readonly List<FeedbackCue> sounds = new List<FeedbackCue>();
        readonly List<FeedbackCue> haptics = new List<FeedbackCue>();

        [UnitySetUp]
        public IEnumerator OpenHome()
        {
            Time.captureDeltaTime = 1f / 60f;
            yield return BootScene.OpenHome();
            Listen();
        }

        [TearDown]
        public void RestoreClock() => Time.captureDeltaTime = 0f;

        void Listen()
        {
            app = BootScene.App;
            sounds.Clear();
            haptics.Clear();
            app.Feedback.SoundPlayed += (cue, _) => sounds.Add(cue);
            app.Feedback.HapticPlayed += cue => haptics.Add(cue);
        }

        [UnityTest]
        public IEnumerator Unlock_ShowsOnceAfterTheMilestoneAndDelaysTheHint()
        {
            BootScene.ClearThrough(2);
            app.OpenLevel(3);
            yield return BootScene.WaitForPage();
            foreach (var move in app.Level.Level.GetWitnessMoves())
            {
                app.Level.Boxes[move.From].OnPointerClick(new PointerEventData(EventSystem.current));
                app.Level.Boxes[move.To].OnPointerClick(new PointerEventData(EventSystem.current));
                while (app.Level.IsInputLocked)
                {
                    yield return null;
                }
            }

            yield return new WaitForSeconds(1.5f);
            Assert.That(app.Level.Unlock.IsVisible, Is.False, "先看结算。");
            sounds.Clear();
            yield return Tap(app.Level.Result.Button);

            var unlock = app.Level.Unlock;
            Assert.That(app.Level.Level.LevelId, Is.EqualTo(4));
            Assert.That(unlock.IsVisible, Is.True);
            Assert.That(unlock.Title, Is.EqualTo("Collector's Red Lipstick"));
            Assert.That(sounds.Count(s => s == FeedbackCue.Showcase), Is.EqualTo(1));
            Assert.That(haptics.Last(), Is.EqualTo(FeedbackCue.Showcase));
            Assert.That(app.Level.Hint, Is.Empty, "弹层开着时不出教学提示。");
            yield return Tap(unlock.ItemButton);
            Assert.That(sounds.Count(s => s == FeedbackCue.Showcase), Is.EqualTo(2));

            yield return Tap(unlock.ContinueButton);
            Assert.That(unlock.IsVisible, Is.False);
            Assert.That(app.Level.Hint, Is.Not.Empty);
            app.OpenLevel(4);
            yield return null;
            Assert.That(unlock.IsVisible, Is.False, "只出现一次。");
        }

        /// <summary>早就通关的存档也能看到弹层；去梳妆台再返回，回到这一关。</summary>
        [UnityTest]
        public IEnumerator Unlock_OpensTheVanityAndReturnsToTheLevel()
        {
            BootScene.ClearThrough(30, false);
            app.OpenLevel(11);
            yield return BootScene.WaitForPage();
            yield return new WaitForSeconds(0.4f);
            Assert.That(app.Level.Unlock.Title, Is.EqualTo("Magnetic Eyeshadow Palette"));

            yield return Tap(app.Level.Unlock.VanityButton);
            Assert.That(app.Current, Is.SameAs(app.Vanity));
            yield return Tap(app.Vanity.BackButton);
            Assert.That(app.Current, Is.SameAs(app.Level));
            Assert.That(app.Level.Level.LevelId, Is.EqualTo(11));
            Assert.That(app.Level.Unlock.IsVisible, Is.False);
        }

        [UnityTest]
        public IEnumerator ThemeLevels_UseTheirOwnArt()
        {
            BootScene.ClearThrough(30);
            foreach (var (levelId, prefix) in new[] { (10, "lipstick_"), (11, "eyeshadow_"), (21, "foundation_"), (30, "foundation_") })
            {
                app.OpenLevel(levelId);
                yield return null;
                var names = app.Level.Boxes.SelectMany(b => b.Items).Select(ArtName).ToArray();
                Assert.That(names, Has.All.StartsWith(prefix), $"第 {levelId} 关");
                Assert.That(names.Distinct().Count(), Is.EqualTo(app.Level.Level.ShadeCount));
                Assert.That(names.Contains("lipstick_collector"), Is.EqualTo(levelId == 10), "典藏外壳只换正红口红。");
            }
        }

        [UnityTest]
        public IEnumerator Vanity_ItemsPlayTheirSoundOnlyWhenUnlocked()
        {
            BootScene.ClearThrough(5);
            yield return Tap(app.Home.VanityButton);
            sounds.Clear();
            yield return Tap(app.Vanity.GetItem(3));
            yield return Tap(app.Vanity.GetItem(5));
            Assert.That(sounds, Is.EqualTo(new[] { FeedbackCue.Showcase, FeedbackCue.Showcase }));
            yield return Tap(app.Vanity.GetItem(10));
            yield return Tap(app.Vanity.GetItem(20));
            Assert.That(sounds.Count, Is.EqualTo(2));

            string Label(int id) => app.Vanity.GetItem(id).GetComponentInChildren<Text>()?.text;
            Assert.That(new[] { 3, 5, 10, 20 }.Select(Label), Is.EqualTo(new[] { null, null, "Level 10", "Level 20" }));
        }

        /// <summary>M20：预览不花钱也不留下；买下立即换上，关卡里的盒子跟着变，杀进程后还在。</summary>
        [UnityTest]
        public IEnumerator Vanity_PreviewsBuysAndEquipsBoxes()
        {
            BootScene.ClearThrough(5);
            var balance = app.Save.Balance;
            yield return Tap(app.Home.VanityButton);
            Assert.That(app.Vanity.ActionText, Is.EqualTo("In Use"));
            yield return Tap(app.Vanity.GetStyle("box_champagne"));
            Assert.That(app.Vanity.ActionText, Is.EqualTo("300"));
            Assert.That(app.Save.Balance, Is.EqualTo(balance));
            Assert.That(SceneBox(), Is.EqualTo("box_front_champagne"));

            yield return Tap(app.Vanity.BackButton);
            yield return Tap(app.Home.VanityButton);
            Assert.That(SceneBox(), Is.EqualTo("box_front"), "没买就还原。");

            yield return Tap(app.Vanity.GetStyle("box_champagne"));
            yield return Tap(app.Vanity.ActionButton);
            Assert.That(app.Save.Balance, Is.EqualTo(balance - 300));
            Assert.That(app.Vanity.ActionText, Is.EqualTo("In Use"));
            Assert.That(app.Vanity.ActionButton.interactable, Is.False);

            yield return BootScene.Relaunch();
            Listen();
            app.OpenLevel(6);
            yield return BootScene.WaitForPage();
            var fronts = Object.FindObjectsByType<Image>().Where(i => i.name == "Front" && i.transform.IsChildOf(app.Level.transform));
            Assert.That(fronts.Select(i => i.sprite.name), Has.All.EqualTo("box_front_champagne"));
        }

        [UnityTest]
        public IEnumerator Vanity_WithoutEnoughCoinsOpensTheShopAndKeepsThePreview()
        {
            yield return Tap(app.Home.VanityButton);
            yield return Tap(app.Vanity.GetStyle("box_clear"));
            Assert.That(app.Vanity.ActionText, Is.EqualTo("Clear Level 5"));
            Assert.That(app.Vanity.ActionButton.interactable, Is.False);

            app.Save.TrySpend(100);
            yield return Tap(app.Vanity.GetStyle("box_champagne"));
            yield return Tap(app.Vanity.ActionButton);
            Assert.That(app.Current, Is.EqualTo(app.ShopPage));
            yield return Tap(app.ShopPage.BackButton);
            Assert.That(app.Current, Is.EqualTo(app.Vanity));
            Assert.That(app.Vanity.Preview.Id, Is.EqualTo("box_champagne"));
            Assert.That(app.Save.Balance, Is.EqualTo(200));
            Assert.That(app.Save.GetEquipped(Cosmetic.BoxSlot).Id, Is.EqualTo("box_classic"));
        }

        [UnityTest]
        public IEnumerator Vanity_TableAndTrayCanBeTakenOffAgain()
        {
            app.Save.AddDebugCoins(1000);
            foreach (var id in new[] { "table_marble", "tray_velvet" })
            {
                var style = Cosmetic.Get(id);
                Assert.That(app.Save.TryBuyCosmetic(style), Is.True);
                yield return Tap(app.Home.VanityButton);
                app.Vanity.GetStyle(id).onClick.Invoke();
                Assert.That(app.Vanity.ActionText, Is.EqualTo("Remove"));
                yield return Tap(app.Vanity.ActionButton);
                Assert.That(app.Save.GetEquipped(style.Slot).IsDefault, Is.True);
                app.Vanity.GetStyle(id).onClick.Invoke();
                Assert.That(app.Vanity.ActionText, Is.EqualTo("Use"));
                yield return Tap(app.Vanity.BackButton);
            }
        }

        static string ArtName(ItemView item) => item.transform.Find("Art").GetComponent<Image>().sprite.name;

        string SceneBox() => app.Vanity.transform.Find("Content/Scene/Box/Front").GetComponent<Image>().sprite.name;

        /// <summary>按钮中心必须真的点得到，再触发点击。</summary>
        static IEnumerator Tap(PressButton button)
        {
            var rect = (RectTransform)button.transform;
            var data = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)),
                button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            Assert.That(hits, Is.Not.Empty, $"{button.name} 不在屏幕内。");
            Assert.That(hits[0].gameObject, Is.SameAs(button.gameObject), $"{button.name} 被挡住了。");
            ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerClickHandler);
            yield return BootScene.WaitForPage();
            yield return new WaitForSeconds(0.3f);
        }
    }
}
