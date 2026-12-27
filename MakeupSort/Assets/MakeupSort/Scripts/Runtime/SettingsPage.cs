using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>设置页。条目顺序由产品文档锁定。返回时回到来源页，不开始新关卡。</summary>
    public sealed class SettingsPage : Page
    {
        const float RowHeight = 56f;
        const float RowPadding = 18f;
        const float PanelWidth = 358f;

        static readonly Vector2 RightMiddle = new Vector2(1f, 0.5f);

        readonly List<PressButton> rows = new List<PressButton>();
        Action refresh = () => { };
        UiContext ui;
        GameApp app;

        public PressButton BackButton { get; private set; }

        /// <summary>从上到下的条目。整行都可点。</summary>
        public IReadOnlyList<PressButton> Rows => rows;

        /// <summary>条目文案，与 Rows 一一对应。</summary>
        public IReadOnlyList<string> RowTitles => rows.Select(row => row.Body.Find("Label").GetComponent<Text>().text).ToArray();

        internal static SettingsPage Create(Transform parent, UiContext ui, GameApp app)
        {
            var page = Create<SettingsPage>(parent);
            page.ui = ui;
            page.app = app;
            page.BackButton = UiKit.AddTopBar(page.transform, ui, ui.Skin.displayFont, 22, app.Back, out var title);
            title.text = ui.Strings.Get("settings.title");

            var settings = ui.Settings;
            var play = page.AddGroup("Play", -76f, 4);
            page.AddSwitch(play, "settings.sound", () => settings.sfxEnabled, on => settings.sfxEnabled = on);
            page.AddSwitch(play, "settings.haptics", () => settings.hapticsEnabled, on => settings.hapticsEnabled = on);
            page.AddMoveSpeed(play);
            page.AddSwitch(play, "settings.colorAssist", () => settings.colorBlindAssistEnabled, on => settings.colorBlindAssistEnabled = on);

            var more = page.AddGroup("More", -76f - 4 * RowHeight - 20f, Debug.isDebugBuild ? 3 : 2);
            page.AddLink(more, "settings.howToPlay", app.OpenGuide);

            // 里程碑 12 接网页，之前保持不可点。
            page.AddLink(more, "settings.privacy", null);
            if (Debug.isDebugBuild)
            {
                page.AddLink(more, "settings.debugCoins", () => app.Save.AddDebugCoins(1000));
            }
            return page;
        }

        protected override void OnOpen() => refresh();

        RectTransform AddGroup(string name, float y, int rowCount)
        {
            var group = UiKit.AddRect(transform, name);
            UiKit.Place(group, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(PanelWidth, rowCount * RowHeight));
            UiKit.AddShadow(group, ui.Skin, 20f, 4f);
            UiKit.AddPanel(group, "Panel", ui.Skin, UiColors.Panel, 20f);
            for (var i = 1; i < rowCount; i++)
            {
                var line = UiKit.AddImage(group, "Line", UiColors.PanelStroke).rectTransform;
                UiKit.Place(line, new Vector2(0.5f, 1f), new Vector2(0f, -i * RowHeight), new Vector2(PanelWidth - 2f * RowPadding, 1f));
            }

            return group;
        }

        PressButton AddRow(RectTransform group, string textId)
        {
            var index = group.GetComponentsInChildren<PressButton>(true).Length;
            var row = PressButton.Create(group, textId);
            UiKit.Place((RectTransform)row.transform, new Vector2(0.5f, 1f), new Vector2(0f, -index * RowHeight), new Vector2(PanelWidth, RowHeight));
            var label = UiKit.AddText(row.Body, "Label", ui.Skin.bodyFont, 16, UiColors.TextPrimary);
            label.text = ui.Strings.Get(textId);
            label.alignment = TextAnchor.MiddleLeft;
            UiKit.Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(RowPadding, 0f);
            rows.Add(row);
            return row;
        }

        void AddSwitch(RectTransform group, string textId, Func<bool> get, Action<bool> set)
        {
            var row = AddRow(group, textId);
            var track = UiKit.AddPanel(row.Body, "Track", ui.Skin, UiColors.Accent, 15f);
            UiKit.Place(track.rectTransform, RightMiddle, new Vector2(-RowPadding, 0f), new Vector2(52f, 30f));
            var knob = UiKit.AddPanel(track.transform, "Knob", ui.Skin, Color.white, 12f).rectTransform;
            refresh += () =>
            {
                track.color = get() ? UiColors.Accent : UiColors.SwitchOff;
                UiKit.Place(knob, new Vector2(get() ? 1f : 0f, 0.5f), new Vector2(get() ? -3f : 3f, 0f), new Vector2(24f, 24f));
            };
            UiKit.Connect(row, ui, () =>
            {
                set(!get());
                app.Save.SaveLocalState();
                TrackToggle(textId, get());
                refresh();
            });
        }

        void TrackToggle(string textId, bool on) =>
            app.Analytics.Track(AnalyticsEvents.SettingsToggle, ("setting", textId.Replace("settings.", "")), ("on", on));

        /// <summary>Default / Fast 两档，点这一行就在两档之间切换。</summary>
        void AddMoveSpeed(RectTransform group)
        {
            const float optionWidth = 74f;
            var settings = ui.Settings;
            var row = AddRow(group, "settings.moveSpeed");
            var track = UiKit.AddPanel(row.Body, "Track", ui.Skin, UiColors.PanelStroke, 12f);
            UiKit.Place(track.rectTransform, RightMiddle, new Vector2(-RowPadding, 0f), new Vector2(2f * optionWidth + 6f, 34f));
            var thumb = UiKit.AddPanel(track.transform, "Thumb", ui.Skin, UiColors.Accent, 10f).rectTransform;
            var slow = AddOption("settings.moveSpeed.default", 0f);
            var fast = AddOption("settings.moveSpeed.fast", 1f);
            refresh += () =>
            {
                var isFast = settings.fastMoveEnabled;
                UiKit.Place(thumb, new Vector2(isFast ? 1f : 0f, 0.5f), new Vector2(isFast ? -3f : 3f, 0f), new Vector2(optionWidth, 28f));
                slow.color = isFast ? UiColors.TextPrimary : UiColors.TextOnAccent;
                fast.color = isFast ? UiColors.TextOnAccent : UiColors.TextPrimary;
            };
            UiKit.Connect(row, ui, () =>
            {
                settings.fastMoveEnabled = !settings.fastMoveEnabled;
                app.Save.SaveLocalState();
                TrackToggle("settings.moveSpeed", settings.fastMoveEnabled);
                refresh();
            });

            Text AddOption(string textId, float side)
            {
                var label = UiKit.AddText(track.transform, textId, ui.Skin.bodyFont, 14, UiColors.TextPrimary);
                label.text = ui.Strings.Get(textId);
                UiKit.Place(label.rectTransform, new Vector2(side, 0.5f), new Vector2(side > 0f ? -3f : 3f, 0f), new Vector2(optionWidth, 28f));
                return label;
            }
        }

        /// <summary>进入下一级的条目。onClick 为空表示还没接上，显示为不可点。</summary>
        void AddLink(RectTransform group, string textId, Action onClick)
        {
            var row = AddRow(group, textId);
            var arrow = UiKit.AddImage(row.Body, "Arrow", UiColors.TextMuted, ui.Skin.iconBack).rectTransform;
            UiKit.Place(arrow, RightMiddle, new Vector2(-RowPadding, 0f), new Vector2(18f, 18f));
            arrow.pivot = new Vector2(0.5f, 0.5f);
            arrow.anchoredPosition = new Vector2(-RowPadding - 9f, 0f);
            arrow.localRotation = Quaternion.Euler(0f, 0f, 180f);
            row.interactable = onClick != null;
            if (onClick != null)
            {
                UiKit.Connect(row, ui, () => onClick());
            }
        }
    }
}
