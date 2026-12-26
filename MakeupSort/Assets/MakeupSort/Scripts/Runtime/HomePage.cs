using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>首页：继续游戏、30 关列表、买断入口和设置。</summary>
    public sealed class HomePage : Page
    {
        // 一行放不下，在冒号后换行。
        internal const string GameTitle = "Makeup Sort:\nBeauty Puzzle";

        const float ContentWidth = 358f;
        const float ContentHeight = 626f;
        const int Columns = 5;
        const float CellHeight = 50f;
        const float CellGap = 8f;
        const float ListPadding = 12f;

        readonly List<LevelCell> cells = new List<LevelCell>();
        GameApp app;
        Text progress;

        public PressButton ContinueButton { get; private set; }

        public PressButton UnlockButton { get; private set; }

        public PressButton SettingsButton { get; private set; }

        /// <summary>下标 0 是第 1 关。</summary>
        public IReadOnlyList<PressButton> LevelButtons => cells.Select(cell => cell.Button).ToArray();

        public string ProgressText => progress.text;

        internal static HomePage Create(Transform parent, UiContext ui, GameApp app)
        {
            var page = Create<HomePage>(parent);
            page.app = app;

            // 内容整体居中，高度按最矮的 iPhone 能放下来定。
            var content = UiKit.AddRect(page.transform, "Content");
            UiKit.Place(content, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ContentWidth, ContentHeight));
            var top = new Vector2(0.5f, 1f);

            var title = UiKit.AddText(content, "Title", ui.Skin.displayFont, 32, UiColors.TextPrimary);
            title.text = GameTitle;
            UiKit.Place(title.rectTransform, top, Vector2.zero, new Vector2(ContentWidth, 88f));

            page.progress = UiKit.AddText(content, "Progress", ui.Skin.bodyFont, 16, UiColors.TextPrimary);
            UiKit.Place(page.progress.rectTransform, top, new Vector2(0f, -92f), new Vector2(ContentWidth, 24f));

            page.ContinueButton = UiKit.AddButton(content, "Continue", ui, ButtonStyle.Primary, "Continue",
                () => app.OpenLevel(app.Progress.CurrentLevelId), out _);
            UiKit.Place((RectTransform)page.ContinueButton.transform, top, new Vector2(0f, -128f), new Vector2(260f, 54f));

            page.BuildList(content, ui);

            page.UnlockButton = UiKit.AddButton(content, "Unlock", ui, ButtonStyle.Secondary, "Unlock Full Game", app.OpenPaywall, out _);
            UiKit.Place((RectTransform)page.UnlockButton.transform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(260f, 50f));

            page.SettingsButton = UiKit.AddIconButton(page.transform, "Settings", ui, ui.Skin.iconSettings, app.OpenSettings);
            UiKit.Place((RectTransform)page.SettingsButton.transform, Vector2.one, new Vector2(-16f, -8f), new Vector2(44f, 44f));
            return page;
        }

        void BuildList(Transform content, UiContext ui)
        {
            const int rows = LevelCurve.LevelCount / Columns;
            var list = UiKit.AddPanel(content, "Levels", ui.Skin, UiColors.PanelGlass, 20f).rectTransform;
            UiKit.Place(list, new Vector2(0.5f, 1f), new Vector2(0f, -198f),
                new Vector2(ContentWidth, rows * CellHeight + (rows - 1) * CellGap + 2f * ListPadding));

            var width = (ContentWidth - 2f * ListPadding - (Columns - 1) * CellGap) / Columns;
            for (var i = 0; i < LevelCurve.LevelCount; i++)
            {
                var levelId = i + 1;
                var cell = new LevelCell(list, ui, levelId, () => app.OpenLevel(levelId));
                var x = ListPadding + i % Columns * (width + CellGap);
                var y = ListPadding + i / Columns * (CellHeight + CellGap);
                UiKit.Place((RectTransform)cell.Button.transform, new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(width, CellHeight));
                cells.Add(cell);
            }
        }

        protected override void OnOpen()
        {
            progress.text = $"Level {app.Progress.CurrentLevelId} / {LevelCurve.LevelCount}";
            UnlockButton.gameObject.SetActive(!app.OwnsFullGame);
            for (var i = 0; i < cells.Count; i++)
            {
                cells[i].Show(app.Progress.GetStatus(i + 1, app.OwnsFullGame));
            }
        }

        /// <summary>列表里的一格。四种状态的区别不只靠颜色：对勾、描边、灰底、锁。</summary>
        sealed class LevelCell
        {
            const float Radius = 12f;

            readonly Text number;
            readonly Image ring;
            readonly Image veil;
            readonly GameObject clearedMark;
            readonly GameObject lockMark;

            public LevelCell(Transform parent, UiContext ui, int levelId, UnityEngine.Events.UnityAction onClick)
            {
                var skin = ui.Skin;
                Button = PressButton.Create(parent, $"Level {levelId}");
                Button.DimsWhenDisabled = false;
                Button.AddFace(skin, UiColors.Panel, Radius, false);
                veil = UiKit.AddPanel(Button.Body, "Veil", skin, UiColors.Veil, Radius);
                ring = UiKit.AddRing(Button.Body, "Ring", skin, UiColors.Accent, Radius);
                number = UiKit.AddText(Button.Body, "Number", skin.titleFont, 17, UiColors.TextPrimary);
                number.text = levelId.ToString();
                UiKit.Stretch(number.rectTransform);

                var corner = Vector2.one;
                var badge = UiKit.AddPanel(Button.Body, "Cleared", skin, UiColors.Champagne, 8f);
                UiKit.Place(badge.rectTransform, corner, new Vector2(-4f, -4f), new Vector2(16f, 16f));
                UiKit.Stretch(UiKit.AddImage(badge.transform, "Check", Color.white, skin.iconCheck).rectTransform, 2f);
                clearedMark = badge.gameObject;

                var padlock = UiKit.AddImage(Button.Body, "Lock", UiColors.TextPrimary, skin.iconLock);
                UiKit.Place(padlock.rectTransform, corner, new Vector2(-4f, -4f), new Vector2(16f, 16f));
                lockMark = padlock.gameObject;
                UiKit.Connect(Button, ui, onClick);
            }

            public PressButton Button { get; }

            public void Show(LevelStatus status)
            {
                var upcoming = status == LevelStatus.Upcoming;
                Button.interactable = !upcoming;
                Button.SetFaceColor(upcoming ? UiColors.CoolGrey : UiColors.Panel);
                number.color = upcoming ? UiColors.TextMuted : UiColors.TextPrimary;
                ring.enabled = status == LevelStatus.Current;
                veil.enabled = status == LevelStatus.PaidLocked;
                clearedMark.SetActive(status == LevelStatus.Cleared);
                lockMark.SetActive(status == LevelStatus.PaidLocked);
            }
        }
    }
}
