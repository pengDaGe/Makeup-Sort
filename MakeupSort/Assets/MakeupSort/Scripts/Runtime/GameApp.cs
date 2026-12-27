using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MakeupSort.Runtime
{
    /// <summary>
    /// 场景入口和页面导航。页面按栈管理，返回总是回到来源页，首页在栈底。
    /// </summary>
    public sealed class GameApp : MonoBehaviour
    {
#if UNITY_EDITOR
        /// <summary>编辑器里指定界面语言的 EditorPrefs 键，由 Makeup Sort/Language 菜单写入。</summary>
        public const string EditorLanguageKey = "MakeupSort.Language";
#endif

        const float LaunchSeconds = 1f;
        const float DragThresholdPoints = 10f;

        [SerializeField] LevelCatalog catalog;
        [SerializeField] GameSkin skin;

        readonly Stack<Page> pages = new Stack<Page>();

        ICloudChannel cloud;
        UiContext ui;

        public PlayerSave Save { get; private set; }

        public PlaySettings Settings => Save.Settings;

        public Analytics Analytics { get; private set; }

        public CoinShop Shop { get; private set; }

        public GameFeedback Feedback { get; private set; }

        /// <summary>当前显示的页面。</summary>
        public Page Current => pages.Peek();

        public LaunchPage Launch { get; private set; }

        public HomePage Home { get; private set; }

        public LevelPage Level { get; private set; }

        public SettingsPage SettingsPage { get; private set; }

        public GuidePage Guide { get; private set; }

        public VanityPage Vanity { get; private set; }

        public ShopPage ShopPage { get; private set; }

        public Toast Toast { get; private set; }

        internal StringTable Strings => ui.Strings;

        void Awake()
        {
            cloud = AppEnvironment.Cloud ?? CreateCloud();
            Analytics = new Analytics(AppEnvironment.Analytics ?? (Debug.isDebugBuild ? Analytics.WriteToLog : null));
            Save = AppEnvironment.OpenSave(catalog.LoadEconomy(), cloud, Analytics.TrackIncome);
            Shop = new CoinShop(Save, AppEnvironment.CreateStore?.Invoke() ?? new UnityCoinStore(), Analytics);
            Shop.Changed += SyncPurchaseLoading;
            Shop.Finished += ShowPurchaseNotice;
            Feedback = GameFeedback.Create(transform, skin, Settings);
            var strings = catalog.LoadStrings(AppEnvironment.PreferredLanguage);
            var fonts = skin.languageFonts.FirstOrDefault(entry => entry.language == strings.Language);
            ui = new UiContext
            {
                Skin = skin,
                Settings = Settings,
                Feedback = Feedback,
                Strings = strings,
                BodyFont = fonts?.body ?? skin.bodyFont,
                TitleFont = fonts?.title ?? skin.titleFont,
                PageTitleFont = fonts?.title ?? skin.displayFont
            };
            Launch = LaunchPage.Create(transform, ui);
            Home = HomePage.Create(transform, ui, this, catalog);
            Level = LevelPage.Create(transform, ui, this, catalog);
            SettingsPage = SettingsPage.Create(transform, ui, this);
            Guide = GuidePage.Create(transform, ui, this);
            Vanity = VanityPage.Create(transform, ui, this);
            ShopPage = ShopPage.Create(transform, ui, this);
            Toast = Toast.Create(transform, ui);
            Push(Launch);
        }

        IEnumerator Start()
        {
            // 默认阈值是 10 像素，在 3 倍屏上手指稍微一滑就会被当成拖动，点不中按钮。
            var pixelsPerPoint = GetComponentInParent<Canvas>().scaleFactor;
            EventSystem.current.pixelDragThreshold = Mathf.RoundToInt(DragThresholdPoints * pixelsPerPoint);

            yield return new WaitForSeconds(LaunchSeconds);
            pages.Pop().Close();
            Push(Home);

            // 首页不等商店。连上后会补发上次没到账的金币。
            Shop.Connect();
        }

        void OnDestroy()
        {
            SystemLoading.Set(false);
            Shop.Dispose();
        }

        /// <summary>点下购买到出结果之间显示系统加载。结果可能在离开商店之后才到，所以不归商店页管。</summary>
        void SyncPurchaseLoading() => SystemLoading.Set(Shop.IsBusy);

        void Update()
        {
            if (cloud.TakeChanged())
            {
                SyncSave();
            }
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused)
            {
                SyncSave();
                Shop.Refresh();
            }
        }

        /// <summary>对局中也可以合并：只刷新余额，不碰当前盘面。</summary>
        void SyncSave()
        {
            if (Save.Sync())
            {
                Current.OnSaveChanged();
            }
        }

        /// <summary>进入一关。所有入口都走这里，还没解锁的关不响应。</summary>
        internal void OpenLevel(int levelId)
        {
            if (!Save.CanEnter(levelId))
            {
                return;
            }

            if (Current != Level)
            {
                Level.Discard();
                Push(Level);
            }

            Level.LoadLevel(levelId);
        }

        internal void OpenSettings() => Push(SettingsPage);

        internal void OpenVanity() => Push(Vanity);

        internal void OpenGuide() => Push(Guide);

        /// <summary>打开商店，关闭后回到来源页。</summary>
        /// <param name="source">从哪里打开的，写进分析事件。</param>
        internal void OpenShop(string source)
        {
            Analytics.Track(AnalyticsEvents.ShopImpression, ("source", source));
            Shop.Refresh();
            Push(ShopPage);
        }

        /// <summary>购买可能在离开商店之后才有结果，所以提示不归某一页管。</summary>
        internal void ShowPurchaseNotice(PurchaseNotice notice, long coins)
        {
            Toast.Show(ui.Strings.Get(notice switch
            {
                PurchaseNotice.Added => "shop.added",
                PurchaseNotice.Arrived => "shop.arrived",
                PurchaseNotice.Pending => "shop.pending",
                PurchaseNotice.Delayed => "shop.delayed",
                _ => "shop.failed"
            }, coins));
            if (notice == PurchaseNotice.Added || notice == PurchaseNotice.Arrived)
            {
                Feedback.CoinsArrive();
                Current.OnSaveChanged();
            }
        }

        internal void Back()
        {
            pages.Pop().Close();
            Current.Open();
        }

        internal void GoHome()
        {
            Current.Close();
            while (Current != Home)
            {
                pages.Pop();
            }

            Home.Open();
        }

        static ICloudChannel CreateCloud()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return new ICloudStore();
#else
            return new NoCloud();
#endif
        }

        void Push(Page page)
        {
            if (pages.Count > 0)
            {
                Current.Close();
            }

            pages.Push(page);
            page.Open();
        }
    }
}
