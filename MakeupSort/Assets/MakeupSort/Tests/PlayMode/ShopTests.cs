using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MakeupSort.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MakeupSort.Runtime.Tests
{
    /// <summary>商店页、购买流程、广告占位和分析事件，对应 M21、M22。</summary>
    public sealed class ShopTests
    {
        GameApp app;

        static FakeCoinStore Store => BootScene.Store;

        [UnitySetUp]
        public IEnumerator OpenHome()
        {
            Time.captureDeltaTime = 1f / 60f;
            yield return BootScene.OpenHome();
            app = BootScene.App;
        }

        [TearDown]
        public void RestoreClock() => Time.captureDeltaTime = 0f;

        [UnityTest]
        public IEnumerator Shop_ShowsThreePacksWithStorePrices()
        {
            yield return Tap(app.Home.ShopButton);
            Assert.That(app.Current, Is.EqualTo(app.ShopPage));
            Assert.That(app.Shop.Packs.Select(p => p.Coins), Is.EqualTo(new[] { 500, 1800, 3500 }));
            Assert.That(app.ShopPage.PriceTexts, Is.EqualTo(new[] { "$0.99", "$1.99", "$2.99" }));
            Assert.That(app.ShopPage.BuyButtons.All(b => b.interactable), Is.True);
            Assert.That(app.ShopPage.Notice, Is.Empty);
            Assert.That(app.ShopPage.Coins.Button, Is.Null, "商店页的余额不能再打开商店。");
            Assert.That(Names(AnalyticsEvents.ShopImpression), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Shop_WithoutPricesCannotBuyAndRecoversOnReopen()
        {
            Store.HasPrices = false;
            yield return BootScene.Relaunch();
            app = BootScene.App;
            yield return Tap(app.Home.Coins.Button);
            Assert.That(app.ShopPage.PriceTexts, Is.All.EqualTo("—"));
            Assert.That(app.ShopPage.BuyButtons.Any(b => b.interactable), Is.False);
            Assert.That(app.ShopPage.Notice, Is.EqualTo("Shop isn't available right now."));

            yield return Tap(app.ShopPage.BackButton);
            Store.HasPrices = true;
            yield return Tap(app.Home.ShopButton);
            Assert.That(app.ShopPage.Notice, Is.Empty);
            Assert.That(app.ShopPage.PriceTexts[0], Is.EqualTo("$0.99"));
        }

        [UnityTest]
        public IEnumerator Buy_AddsCoinsOnceAndConfirms()
        {
            var sounds = new List<FeedbackCue>();
            app.Feedback.SoundPlayed += (cue, _) => sounds.Add(cue);
            yield return Tap(app.Home.ShopButton);
            yield return Tap(app.ShopPage.BuyButtons[1]);
            Assert.That(Store.Requested, Does.EndWith("coins1800"));
            Assert.That(app.ShopPage.BuyButtons.Any(b => b.interactable), Is.False, "等结果时不能再买。");
            Assert.That(BootScene.Loading, Is.True, "等结果时显示系统加载。");
            Assert.That(app.Save.Balance, Is.EqualTo(300));

            Store.Pay("t1");
            Assert.That(BootScene.Loading, Is.False);
            Assert.That(app.Save.Balance, Is.EqualTo(2100));
            Assert.That(Store.UnconfirmedCount, Is.Zero);
            Assert.That(app.Toast.Message, Is.EqualTo("1,800 coins added."));
            Assert.That(sounds, Does.Contain(FeedbackCue.Coins));
            Assert.That(app.ShopPage.BuyButtons.All(b => b.interactable), Is.True);
            Assert.That(Names(AnalyticsEvents.PurchaseSuccess), Is.EqualTo(1));
            Assert.That(BootScene.Events.Any(e => e.Name == AnalyticsEvents.CoinsEarned && (string)e.Data["source"] == "iap"), Is.True);
            yield return new WaitForSeconds(1f);
            Assert.That(app.ShopPage.Coins.AmountText, Is.EqualTo("2,100"));
        }

        [UnityTest]
        public IEnumerator Buy_CancelIsSilentAndFailureIsShown()
        {
            yield return Tap(app.Home.ShopButton);
            yield return Tap(app.ShopPage.BuyButtons[0]);
            Assert.That(BootScene.Loading, Is.True);
            Store.Fail(cancelled: true);
            Assert.That(BootScene.Loading, Is.False);
            Assert.That(app.Toast.Message, Is.Empty);
            Assert.That(Names(AnalyticsEvents.PurchaseCancel), Is.EqualTo(1));

            yield return Tap(app.ShopPage.BuyButtons[0]);
            Store.Fail(cancelled: false);
            Assert.That(BootScene.Loading, Is.False);
            Assert.That(app.Toast.Message, Is.EqualTo("Purchase failed. Please try again."));
            Assert.That(Names(AnalyticsEvents.PurchaseFail), Is.EqualTo(1));
            Assert.That(app.Save.Balance, Is.EqualTo(300));
            Assert.That(app.ShopPage.BuyButtons.All(b => b.interactable), Is.True);
        }

        /// <summary>家长批准：先不发金币，批准后玩家在哪一页都能收到。</summary>
        [UnityTest]
        public IEnumerator Buy_DeferredCoinsArriveLaterOnAnyPage()
        {
            yield return Tap(app.Home.ShopButton);
            yield return Tap(app.ShopPage.BuyButtons[0]);
            var product = Store.Requested;
            Assert.That(BootScene.Loading, Is.True);
            Store.Defer();
            Assert.That(BootScene.Loading, Is.False);
            Assert.That(app.Toast.Message, Does.StartWith("Waiting for approval."));
            Assert.That(app.Save.Balance, Is.EqualTo(300));

            yield return Tap(app.ShopPage.BackButton);
            app.OpenLevel(1);
            yield return BootScene.WaitForPage();
            Store.Pay("t1", product);
            Assert.That(app.Toast.Message, Is.EqualTo("Your 500 coins have arrived."));
            yield return new WaitForSeconds(1f);
            Assert.That(app.Level.Coins.AmountText, Is.EqualTo("800"));
        }

        /// <summary>M21：入账后没来得及确认就退出，下次启动重新下发也只入账一次。</summary>
        [UnityTest]
        public IEnumerator Relaunch_RedeliveredOrderIsConfirmedWithoutPayingTwice()
        {
            yield return Tap(app.Home.ShopButton);
            yield return Tap(app.ShopPage.BuyButtons[0]);
            Store.LosesConfirm = true;
            Store.Pay("t1");
            Assert.That(Store.UnconfirmedCount, Is.EqualTo(1));

            yield return BootScene.Relaunch();
            app = BootScene.App;
            Assert.That(app.Save.Balance, Is.EqualTo(800));
            Assert.That(Store.UnconfirmedCount, Is.Zero);
            Assert.That(app.Toast.Message, Is.Empty);
        }

        /// <summary>存档写不进去时不确认，能写之后补上。</summary>
        [UnityTest]
        public IEnumerator Buy_ThatCannotBeSavedIsKeptUntilItCan()
        {
            yield return Tap(app.Home.ShopButton);
            yield return Tap(app.ShopPage.BuyButtons[0]);
            var file = Directory.GetFiles(AppEnvironment.SaveFolder, "*.json").Single();
            var content = File.ReadAllText(file);
            File.Delete(file);
            Directory.CreateDirectory(file);
            Store.Pay("t1");
            Assert.That(BootScene.Loading, Is.False);
            Assert.That(app.Toast.Message, Is.EqualTo("Payment received. Your 500 coins will arrive soon."));
            Assert.That(app.Save.Balance, Is.EqualTo(300));
            Assert.That(Store.UnconfirmedCount, Is.EqualTo(1));

            Directory.Delete(file);
            File.WriteAllText(file, content);
            app.Shop.Refresh();
            Assert.That(app.Save.Balance, Is.EqualTo(800));
            Assert.That(Store.UnconfirmedCount, Is.Zero);
            Assert.That(app.Toast.Message, Is.EqualTo("Your 500 coins have arrived."));
        }

        /// <summary>道具买不起时打开商店，买完回来盘面不变，也不会自动花掉。</summary>
        [UnityTest]
        public IEnumerator Level_ShortOfCoinsOpensTheShopAndReturnsToTheSameBoard()
        {
            BootScene.ClearThrough(3);
            app.OpenLevel(4);
            yield return BootScene.WaitForPage();
            var level = app.Level;
            var move = level.Level.GetWitnessMoves().First();
            level.Boxes[move.From].OnPointerClick(new PointerEventData(EventSystem.current));
            level.Boxes[move.To].OnPointerClick(new PointerEventData(EventSystem.current));
            while (level.IsInputLocked)
            {
                yield return null;
            }

            while (app.Save.HasFreeTool("undo"))
            {
                app.Save.TryUseTool("undo", 0, null);
            }

            app.Save.TrySpend(app.Save.Balance);
            yield return Tap(level.UndoButton);
            Assert.That(app.Current, Is.EqualTo(app.ShopPage));
            Assert.That((string)BootScene.Events.Last().Data["source"], Is.EqualTo("undo"));
            yield return Tap(app.ShopPage.BuyButtons[0]);
            Store.Pay("t1");
            yield return Tap(app.ShopPage.BackButton);
            Assert.That(app.Current, Is.EqualTo(level));
            Assert.That(level.Session.History.Count, Is.EqualTo(1));
            Assert.That(app.Save.Balance, Is.EqualTo(500));

            yield return Tap(level.UndoButton);
            Assert.That(level.Session.History.Count, Is.Zero);
            Assert.That(app.Save.Balance, Is.LessThan(500));
            Assert.That(Names(AnalyticsEvents.CoinsSpent), Is.EqualTo(1));
            Assert.That(BootScene.Events.Last(e => e.Name == AnalyticsEvents.ToolUsed).Data["free"], Is.False);
        }

        [UnityTest]
        public IEnumerator Analytics_RetryIsNotAStart()
        {
            app.OpenLevel(1);
            yield return BootScene.WaitForPage();
            app.Level.Retry();
            Assert.That(Names(AnalyticsEvents.LevelStart), Is.EqualTo(1));
            Assert.That(Names(AnalyticsEvents.LevelRetry), Is.EqualTo(1));
        }

        /// <summary>M22：第一版没有广告，接口一律未启用。</summary>
        [Test]
        public void Ads_AreAlwaysOff()
        {
            foreach (var placement in new[] { AdPlacements.WinDouble, AdPlacements.Hint, AdPlacements.Continue, AdPlacements.Daily, AdPlacements.LevelEnd })
            {
                Assert.That(Ads.IsEnabled(placement), Is.False);
                Assert.That(Ads.IsReady(placement), Is.False);
                bool? watched = null;
                Ads.Play(placement, finished => watched = finished);
                Assert.That(watched, Is.False);
            }
        }

        /// <summary>真的走一遍 SDK：编辑器假商店能给出价格，弹窗点 Cancel 不扣不发，点 Buy 到账。</summary>
        [UnityTest]
        public IEnumerator UnityStore_FetchesPricesCancelsAndBuys()
        {
            var results = new List<(PurchaseNotice Notice, long Coins)>();
            using var shop = new CoinShop(app.Save, new UnityCoinStore(), app.Analytics);
            shop.Finished += (notice, coins) => results.Add((notice, coins));
            shop.Connect();
            yield return WaitUntil(() => shop.State != ShopState.Loading);
            Assert.That(shop.State, Is.EqualTo(ShopState.Ready));
            Assert.That(shop.Packs.All(pack => !string.IsNullOrEmpty(shop.GetPrice(pack.Id))), Is.True);

            shop.Buy(shop.Packs[0]);
            yield return PressInDialog("Cancel");
            yield return WaitUntil(() => !shop.IsBusy);
            Assert.That(results, Is.Empty);
            Assert.That(Names(AnalyticsEvents.PurchaseCancel), Is.EqualTo(1));
            Assert.That(app.Save.Balance, Is.EqualTo(300));

            shop.Buy(shop.Packs[0]);
            yield return PressInDialog("Buy");
            yield return WaitUntil(() => !shop.IsBusy);
            Assert.That(results, Is.EqualTo(new[] { (PurchaseNotice.Added, 500L) }));
            Assert.That(app.Save.Balance, Is.EqualTo(800));
        }

        static IEnumerator PressInDialog(string label)
        {
            Button button = null;
            yield return WaitUntil(() => button = Object.FindObjectsByType<Button>()
                .FirstOrDefault(b => b.GetComponentInChildren<Text>()?.text == label));
            button.onClick.Invoke();
        }

        static IEnumerator WaitUntil(System.Func<bool> condition)
        {
            for (var i = 0; i < 600; i++)
            {
                if (condition())
                {
                    yield break;
                }

                yield return null;
            }

            Assert.Fail("等待超时。");
        }

        static int Names(string name) => BootScene.Events.Count(e => e.Name == name);

        /// <summary>按钮中心确实能点到，再点。</summary>
        static IEnumerator Tap(Selectable button)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var data = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)) };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            Assert.That(hits, Is.Not.Empty, button.name);
            Assert.That(hits[0].gameObject.GetComponentInParent<Selectable>(), Is.EqualTo(button));
            ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerClickHandler);
            yield return null;
            yield return BootScene.WaitForPage();
        }
    }
}
