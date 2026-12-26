using System.Collections;
using System.Collections.Generic;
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
        const float LaunchSeconds = 1f;
        const float DragThresholdPoints = 10f;

        [SerializeField] LevelCatalog catalog;
        [SerializeField] GameSkin skin;
        [SerializeField] PlaySettings settings = new PlaySettings();

        [Tooltip("里程碑 7 接上商店之前，用它在编辑器里查看已买断的界面。")]
        [SerializeField] bool ownsFullGame;

        readonly Stack<Page> pages = new Stack<Page>();

        public GameProgress Progress { get; } = new GameProgress();

        public PlaySettings Settings => settings;

        public GameFeedback Feedback { get; private set; }

        public bool OwnsFullGame
        {
            get => ownsFullGame;
            internal set => ownsFullGame = value;
        }

        /// <summary>当前显示的页面。</summary>
        public Page Current => pages.Peek();

        public LaunchPage Launch { get; private set; }

        public HomePage Home { get; private set; }

        public LevelPage Level { get; private set; }

        public SettingsPage SettingsPage { get; private set; }

        public GuidePage Guide { get; private set; }

        public PaywallPage Paywall { get; private set; }

        void Awake()
        {
            Feedback = GameFeedback.Create(transform, skin, settings);
            var ui = new UiContext { Skin = skin, Settings = settings, Feedback = Feedback };
            Launch = LaunchPage.Create(transform, ui);
            Home = HomePage.Create(transform, ui, this);
            Level = LevelPage.Create(transform, ui, this, catalog);
            SettingsPage = SettingsPage.Create(transform, ui, this);
            Guide = GuidePage.Create(transform, ui, this);
            Paywall = PaywallPage.Create(transform, ui, this);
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
        }

        /// <summary>进入一关。所有入口都走这里，未买断时付费关一律转到买断页。</summary>
        internal void OpenLevel(int levelId)
        {
            if (!GameProgress.CanEnter(levelId, ownsFullGame))
            {
                Push(Paywall);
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

        internal void OpenGuide() => Push(Guide);

        internal void OpenPaywall() => Push(Paywall);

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
