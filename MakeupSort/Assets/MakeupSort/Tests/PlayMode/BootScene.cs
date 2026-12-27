using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MakeupSort.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MakeupSort.Runtime.Tests
{
    /// <summary>各测试共用的开场：载入 Boot 场景，等启动页走完。存档放在临时目录，不碰试玩用的存档。</summary>
    static class BootScene
    {
        static readonly string SaveFolder = Path.Combine(Path.GetTempPath(), "MakeupSortPlayTests");

        public static GameApp App { get; private set; }

        public static FakeCloud Cloud { get; private set; }

        /// <summary>每次启动换新的，没确认的交易会带过去，和真商店一样。</summary>
        public static FakeCoinStore Store { get; private set; }

        public static List<(string Name, IReadOnlyDictionary<string, object> Data)> Events { get; } =
            new List<(string, IReadOnlyDictionary<string, object>)>();

        /// <summary>系统加载指示现在是否显示。测试里不调真正的系统接口。</summary>
        public static bool Loading { get; private set; }

        /// <summary>批处理模式默认是横屏，按钮会落到屏幕外，这里固定成竖屏像素尺寸。默认是 iPhone 17。</summary>
        public static IEnumerator OpenHome(int width = 1206, int height = 2622, string language = "en")
        {
            if (Directory.Exists(SaveFolder))
            {
                Directory.Delete(SaveFolder, true);
            }

            Cloud = new FakeCloud();
            Store = null;
            Events.Clear();
            Loading = false;
            AppEnvironment.Language = language;
            yield return Relaunch(width, height);
        }

        /// <summary>保留存档重新启动，相当于杀掉应用再打开。</summary>
        public static IEnumerator Relaunch(int width = 1206, int height = 2622)
        {
            AppEnvironment.SaveFolder = SaveFolder;
            AppEnvironment.Cloud = Cloud;
            var safeArea = GetSafeArea(width, height);
            AppEnvironment.SafeArea = () => safeArea;
            AppEnvironment.CreateStore = () => Store = new FakeCoinStore(Store);
            AppEnvironment.Analytics = (name, data) => Events.Add((name, data));
            AppEnvironment.SetLoading = visible => Loading = visible;
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)width, (uint)height, "iPhone");
#endif
            SceneManager.LoadScene("Boot");
            yield return null;
            yield return null;
            App = Object.FindAnyObjectByType<GameApp>();
            while (App.Current != App.Home)
            {
                yield return null;
            }

            yield return WaitForPage();
        }

        /// <summary>iPhone Duo 竖放时的安全区：外屏右侧让出 84 pt，内屏顶部让出 82 pt。其他尺寸按没有刘海的整屏算。</summary>
        public static Rect GetSafeArea(int width, int height)
        {
            return width switch
            {
                1398 => new Rect(0f, 0f, width - 252f, height),
                2007 => new Rect(0f, 0f, width, height - 246f),
                _ => new Rect(0f, 0f, width, height)
            };
        }

        /// <summary>直接记录通关，按真实难度发奖。解锁弹层默认当作已经看过，免得挡住其他测试。</summary>
        public static void ClearThrough(int levelId, bool unlocksSeen = true)
        {
            var catalog = Resources.FindObjectsOfTypeAll<LevelCatalog>().Single();
            for (var id = 1; id <= levelId; id++)
            {
                App.Save.RecordWin(id, catalog.LoadLevel(id).Difficulty);
                if (unlocksSeen && Milestones.LevelIds.Contains(id))
                {
                    App.Save.MarkUnlockSeen(id);
                }
            }
        }

        public static IEnumerator OpenLevel(int levelId, int width = 1206, int height = 2622)
        {
            yield return OpenHome(width, height);
            ClearThrough(levelId - 1);
            App.OpenLevel(levelId);
            yield return WaitForPage();
        }

        /// <summary>等页面淡入结束，开始接收点击。</summary>
        public static IEnumerator WaitForPage()
        {
            var group = App.Current.GetComponent<CanvasGroup>();
            while (!group.blocksRaycasts)
            {
                yield return null;
            }
        }
    }

    /// <summary>由测试决定结果的商店。</summary>
    sealed class FakeCoinStore : ICoinStore
    {
        readonly List<PaidOrder> unconfirmed = new List<PaidOrder>();
        IReadOnlyList<string> ids;
        ICoinStoreListener listener;

        public FakeCoinStore(FakeCoinStore previous)
        {
            if (previous != null)
            {
                HasPrices = previous.HasPrices;
                unconfirmed.AddRange(previous.unconfirmed);
            }
        }

        public bool HasPrices { get; set; } = true;

        /// <summary>为 true 时确认不会送达，相当于入账后马上闪退。</summary>
        public bool LosesConfirm { get; set; }

        /// <summary>玩家点了购买、还没给结果的商品。</summary>
        public string Requested { get; private set; }

        public int UnconfirmedCount => unconfirmed.Count;

        public void Connect(IReadOnlyList<string> productIds, ICoinStoreListener storeListener)
        {
            ids = productIds;
            listener = storeListener;
            Refresh();
            foreach (var order in unconfirmed.ToArray())
            {
                unconfirmed.Remove(order);
                Pay(order.TransactionId, order.ProductId);
            }
        }

        public void Refresh()
        {
            if (HasPrices)
            {
                listener.OnPrices(ids.ToDictionary(id => id, id => "$" + ids.ToList().IndexOf(id) + ".99"));
            }
            else
            {
                listener.OnPricesUnavailable("offline");
            }
        }

        public void Buy(string productId) => Requested = productId;

        public void Pay(string transactionId, string productId = null)
        {
            PaidOrder order = null;
            order = new PaidOrder(productId ?? TakeRequested(), transactionId, () =>
            {
                if (!LosesConfirm)
                {
                    unconfirmed.Remove(order);
                }
            });
            unconfirmed.Add(order);
            listener.OnPaid(order);
        }

        public void Defer() => listener.OnDeferred(TakeRequested());

        public void Fail(bool cancelled) => listener.OnFailed(TakeRequested(), cancelled, "test");

        public void Dispose()
        {
        }

        string TakeRequested()
        {
            var id = Requested;
            Requested = null;
            return id;
        }
    }

    /// <summary>可以从测试里塞入其他设备数据的备份。</summary>
    sealed class FakeCloud : ICloudChannel
    {
        bool changed;

        public Dictionary<string, string> Values { get; } = new Dictionary<string, string>();

        public IReadOnlyDictionary<string, string> ReadAll() => new Dictionary<string, string>(Values);

        public void Write(string key, string value) => Values[key] = value;

        public void Receive(string key, string value)
        {
            Values[key] = value;
            changed = true;
        }

        public bool TakeChanged()
        {
            var result = changed;
            changed = false;
            return result;
        }
    }
}
