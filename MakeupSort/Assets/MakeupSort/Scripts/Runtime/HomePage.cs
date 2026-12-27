using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>首页：余额、继续游戏、30 关列表、梳妆台、商店和设置。</summary>
    public sealed class HomePage : Page
    {
        const float ContentWidth = 358f;
        const float ContentHeight = 562f;
        const float MinContentTop = 50f;
        const int Columns = 5;
        const float CellHeight = 50f;
        const float CellGap = 8f;
        const float ListPadding = 12f;

        readonly List<LevelCell> cells = new List<LevelCell>();
        UiContext ui;
        GameApp app;
        Text progress;
        RectTransform content;

        public PressButton ContinueButton { get; private set; }

        public CoinBadge Coins { get; private set; }

        public PressButton SettingsButton { get; private set; }

        public PressButton VanityButton { get; private set; }

        public PressButton ShopButton { get; private set; }

        /// <summary>下标 0 是第 1 关。</summary>
        public IReadOnlyList<PressButton> LevelButtons => cells.Select(cell => cell.Button).ToArray();

        public string ProgressText => progress.text;

        internal static HomePage Create(Transform parent, UiContext ui, GameApp app, LevelCatalog catalog)
        {
            var page = Create<HomePage>(parent);
            page.ui = ui;
            page.app = app;

            var content = page.content = UiKit.AddRect(page.transform, "Content");
            var top = new Vector2(0.5f, 1f);

            var title = UiKit.AddText(content, "Title", ui.Skin.displayFont, 32, UiColors.TextPrimary);
            title.text = ui.Strings.Get("app.title");
            UiKit.Place(title.rectTransform, top, Vector2.zero, new Vector2(ContentWidth, 88f));

            page.progress = UiKit.AddText(content, "Progress", ui.BodyFont, 16, UiColors.TextPrimary);
            UiKit.Place(page.progress.rectTransform, top, new Vector2(0f, -92f), new Vector2(ContentWidth, 24f));

            page.ContinueButton = UiKit.AddButton(content, "Continue", ui, ButtonStyle.Primary, ui.Strings.Get("home.continue"),
                () => app.OpenLevel(app.Save.CurrentLevelId), out _);
            UiKit.Place((RectTransform)page.ContinueButton.transform, top, new Vector2(0f, -128f), new Vector2(260f, 54f));

            page.BuildList(content, catalog);

            page.Coins = CoinBadge.Create(page.transform, ui, new Vector2(0f, 1f), new Vector2(16f, -13f), () => app.OpenShop("home"), true);
            page.SettingsButton = UiKit.AddIconButton(page.transform, "Settings", ui, ui.Skin.iconSettings, app.OpenSettings);
            UiKit.Place((RectTransform)page.SettingsButton.transform, Vector2.one, new Vector2(-16f, -8f), new Vector2(44f, 44f));
            page.VanityButton = UiKit.AddIconButton(page.transform, "Vanity", ui, ui.Skin.iconVanity, app.OpenVanity);
            UiKit.Place((RectTransform)page.VanityButton.transform, Vector2.one, new Vector2(-68f, -8f), new Vector2(44f, 44f));
            page.ShopButton = UiKit.AddIconButton(page.transform, "Shop", ui, ui.Skin.iconShop, () => app.OpenShop("home"));
            UiKit.Place((RectTransform)page.ShopButton.transform, Vector2.one, new Vector2(-120f, -8f), new Vector2(44f, 44f));
            return page;
        }

        void OnRectTransformDimensionsChange()
        {
            if (content != null)
            {
                PlaceContent();
            }
        }

        /// <summary>内容整体居中。iPhone Duo 内屏高度不够时往下让，标题不碰顶栏按钮。</summary>
        void PlaceContent()
        {
            var top = (((RectTransform)transform).rect.height - ContentHeight) / 2f;
            var shift = Mathf.Max(0f, MinContentTop - top);
            UiKit.Place(content, new Vector2(0.5f, 0.5f), new Vector2(0f, -shift), new Vector2(ContentWidth, ContentHeight));
        }

        void BuildList(Transform content, LevelCatalog catalog)
        {
            const int rows = LevelCurve.LevelCount / Columns;
            var list = UiKit.AddPanel(content, "Levels", ui.Skin, UiColors.PanelGlass, 20f).rectTransform;
            UiKit.Place(list, new Vector2(0.5f, 1f), new Vector2(0f, -198f),
                new Vector2(ContentWidth, rows * CellHeight + (rows - 1) * CellGap + 2f * ListPadding));

            var width = (ContentWidth - 2f * ListPadding - (Columns - 1) * CellGap) / Columns;
            for (var i = 0; i < LevelCurve.LevelCount; i++)
            {
                var levelId = i + 1;
                var cell = new LevelCell(list, ui, levelId, catalog.LoadLevel(levelId).Difficulty, () => app.OpenLevel(levelId));
                var x = ListPadding + i % Columns * (width + CellGap);
                var y = ListPadding + i / Columns * (CellHeight + CellGap);
                UiKit.Place((RectTransform)cell.Button.transform, new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(width, CellHeight));
                cells.Add(cell);
            }
        }

        protected override void OnOpen()
        {
            PlaceContent();
            Coins.Show(app.Save.Balance);
            ShowProgress();
        }

        internal override void OnSaveChanged()
        {
            Coins.RollTo(app.Save.Balance);
            ShowProgress();
        }

        void ShowProgress()
        {
            progress.text = ui.Strings.Get("home.progress", app.Save.CurrentLevelId, LevelCurve.LevelCount);
            for (var i = 0; i < cells.Count; i++)
            {
                cells[i].Show(app.Save.GetStatus(i + 1), app.Save.HasPendingMilestone(i + 1));
            }
        }

        /// <summary>列表里的一格。三种状态的区别不只靠颜色：对勾、描边、灰底加锁。</summary>
        sealed class LevelCell
        {
            const float Radius = 12f;

            readonly Text number;

            // 普通关没有难度标签。
            readonly Text tag;
            readonly Image ring;
            readonly GameObject clearedMark;
            readonly GameObject lockMark;
            readonly GameObject giftMark;

            public LevelCell(Transform parent, UiContext ui, int levelId, string difficulty, UnityEngine.Events.UnityAction onClick)
            {
                var skin = ui.Skin;
                Button = PressButton.Create(parent, $"Level {levelId}");
                Button.DimsWhenDisabled = false;
                Button.AddFace(skin, UiColors.Panel, Radius, false);
                ring = UiKit.AddRing(Button.Body, "Ring", skin, UiColors.Accent, Radius);
                number = UiKit.AddText(Button.Body, "Number", ui.TitleFont, 17, UiColors.TextPrimary);
                number.text = levelId.ToString();
                UiKit.Stretch(number.rectTransform);
                if (ui.GetDifficultyName(difficulty) is string difficultyName)
                {
                    number.rectTransform.offsetMin = new Vector2(0f, 10f);
                    tag = UiKit.AddText(Button.Body, "Difficulty", ui.TitleFont, 9, UiColors.TextPrimary);
                    tag.text = difficultyName;
                    UiKit.Place(tag.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(58f, 12f));
                }

                var corner = Vector2.one;
                var badge = UiKit.AddPanel(Button.Body, "Cleared", skin, UiColors.Champagne, 8f);
                UiKit.Place(badge.rectTransform, corner, new Vector2(-4f, -4f), new Vector2(16f, 16f));
                UiKit.Stretch(UiKit.AddImage(badge.transform, "Check", Color.white, skin.iconCheck).rectTransform, 2f);
                clearedMark = badge.gameObject;

                var padlock = UiKit.AddImage(Button.Body, "Lock", UiColors.TextMuted, skin.iconLock);
                UiKit.Place(padlock.rectTransform, corner, new Vector2(-5f, -5f), new Vector2(13f, 13f));
                lockMark = padlock.gameObject;

                var gift = UiKit.AddImage(Button.Body, "Gift", UiColors.Accent, skin.iconGift);
                UiKit.Place(gift.rectTransform, new Vector2(0f, 1f), new Vector2(4f, -4f), new Vector2(16f, 16f));
                giftMark = gift.gameObject;
                UiKit.Connect(Button, ui, onClick);
            }

            public PressButton Button { get; }

            public void Show(LevelStatus status, bool hasGift)
            {
                var upcoming = status == LevelStatus.Upcoming;
                Button.interactable = !upcoming;
                Button.SetFaceColor(upcoming ? UiColors.CoolGrey : UiColors.Panel);
                number.color = upcoming ? UiColors.TextMuted : UiColors.TextPrimary;
                if (tag != null)
                {
                    tag.color = number.color;
                }

                ring.enabled = status == LevelStatus.Current;
                clearedMark.SetActive(status == LevelStatus.Cleared);
                lockMark.SetActive(upcoming);
                giftMark.SetActive(hasGift);
            }
        }
    }
}
