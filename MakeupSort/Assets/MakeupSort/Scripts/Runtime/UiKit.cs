using MakeupSort.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>Design.md 第 4.1 节的界面色。</summary>
    static class UiColors
    {
        public static readonly Color Panel = Hex(0xFFFCF8);

        /// <summary>毛玻璃面板。不做实时模糊，背景本身就是柔光渐变。</summary>
        public static readonly Color PanelGlass = WithAlpha(Color.white, 0.5f);

        public static readonly Color PanelStroke = Hex(0xE6E0D8);
        public static readonly Color Greige = Hex(0xD3CDC5);
        public static readonly Color SwitchOff = Hex(0xBDB7AF);
        public static readonly Color TextPrimary = Hex(0x2C2C2C);
        public static readonly Color TextOnAccent = Hex(0xFFFFFF);
        public static readonly Color Accent = Hex(0xB76E79);

        // Design.md 建议 40%，叠在珍珠白盒沿上看不出来，提到 70%。
        public static readonly Color AccentWeak = WithAlpha(Accent, 0.7f);

        /// <summary>未解锁关卡的冷灰。</summary>
        public static readonly Color CoolGrey = Hex(0xDADCE0);

        /// <summary>不可点按钮的冷灰，叠加 40% 不透明度后使用。</summary>
        public static readonly Color DisabledFace = Hex(0xA3A7B0);
        public static readonly Color TextMuted = Hex(0x6A6D74);

        public static readonly Color Champagne = Hex(0xD4AF77);
        public static readonly Color Sparkle = Hex(0xFFF1D6);
        public static readonly Color Warn = Hex(0xE7A0A8);
        /// <summary>未解锁物品的剪影。</summary>
        public static readonly Color Silhouette = WithAlpha(Hex(0x8C5A62), 0.22f);

        public static readonly Color Veil = WithAlpha(TextPrimary, 0.28f);

        /// <summary>解锁弹层的底色，比结算深一些，让物品更突出。</summary>
        public static readonly Color UnlockVeil = WithAlpha(TextPrimary, 0.5f);

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);
    }

    /// <summary>各页面共用的资源和服务。</summary>
    sealed class UiContext
    {
        public GameSkin Skin;
        public PlaySettings Settings;
        public GameFeedback Feedback;
        public StringTable Strings;

        /// <summary>正文、按钮和提示。</summary>
        public Font BodyFont;

        /// <summary>关卡号、弹层标题和数字。</summary>
        public Font TitleFont;

        /// <summary>设置、商店等页面的标题。游戏名固定用 Skin.displayFont。</summary>
        public Font PageTitleFont;

        /// <summary>难度名称。普通关不标难度，返回 null。</summary>
        public string GetDifficultyName(string difficulty) => difficulty switch
        {
            "Hard" => Strings.Get("level.hard"),
            "SuperHard" => Strings.Get("level.superHard"),
            _ => null
        };
    }

    enum ButtonStyle
    {
        /// <summary>玫瑰金，同一屏只突出一个。</summary>
        Primary,

        /// <summary>珍珠白加浅描边。</summary>
        Secondary
    }

    /// <summary>界面的搭建函数。只有按钮和显式指定的底板接收点击。</summary>
    static class UiKit
    {
        // 圆角贴图的圆角半径和投影贴图的外边，单位 pt。
        const float ArtRadius = 16f;
        const float ShadowMargin = 12f;

        internal const float MinShrink = 0.85f;

        public static RectTransform AddRect(Transform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static Image AddImage(Transform parent, string name, Color color, Sprite sprite = null, bool blocksTaps = false)
        {
            var image = AddRect(parent, name).gameObject.AddComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.raycastTarget = blocksTaps;
            return image;
        }

        public static Text AddText(Transform parent, string name, Font font, int size, Color color)
        {
            var text = AddRect(parent, name).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>译文放不下时缩小，最多缩到原字号的 85%。</summary>
        public static void AllowShrink(Text text)
        {
            text.resizeTextForBestFit = true;
            text.resizeTextMaxSize = text.fontSize;
            text.resizeTextMinSize = Mathf.CeilToInt(text.fontSize * MinShrink);
        }

        /// <summary>圆角矩形。radius 可以和贴图自带的 16 pt 不同。</summary>
        public static Image AddPanel(Transform parent, string name, GameSkin skin, Color color, float radius)
        {
            return AddSliced(parent, name, skin.rounded, color, radius);
        }

        /// <summary>与 AddPanel 同外形的描边。</summary>
        public static Image AddRing(Transform parent, string name, GameSkin skin, Color color, float radius)
        {
            return AddSliced(parent, name, skin.roundedRing, color, radius);
        }

        /// <summary>柔和投影，比父节点四周各大一圈，并向下偏移 drop。</summary>
        public static Image AddShadow(Transform parent, GameSkin skin, float radius, float drop)
        {
            var color = UiColors.TextPrimary;
            color.a = 0.2f;
            var shadow = AddSliced(parent, "Shadow", skin.softShadow, color, radius);
            Stretch(shadow.rectTransform, -ShadowMargin * radius / ArtRadius);
            shadow.rectTransform.anchoredPosition = Vector2.down * drop;
            return shadow;
        }

        public static PressButton AddButton(Transform parent, string name, UiContext ui, ButtonStyle style, string text, UnityAction onClick, out Text label)
        {
            const float radius = 16f;
            var primary = style == ButtonStyle.Primary;
            var button = PressButton.Create(parent, name);
            button.AddFace(ui.Skin, primary ? UiColors.Accent : UiColors.Panel, radius, true);
            if (!primary)
            {
                Stretch(AddRing(button.Body, "Ring", ui.Skin, UiColors.PanelStroke, radius).rectTransform);
            }

            label = button.AddLabel(ui.BodyFont, text, primary ? UiColors.TextOnAccent : UiColors.TextPrimary);
            Connect(button, ui, onClick);
            return button;
        }

        /// <summary>44 pt 的圆角图标按钮。</summary>
        public static PressButton AddIconButton(Transform parent, string name, UiContext ui, Sprite icon, UnityAction onClick)
        {
            var button = PressButton.Create(parent, name);
            button.AddFace(ui.Skin, UiColors.Panel, 14f, true);
            Place(AddImage(button.Body, "Icon", UiColors.TextPrimary, icon).rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f));
            Connect(button, ui, onClick);
            return button;
        }

        /// <summary>先执行动作再出点击声，这样刚打开或关掉声音时立即生效。</summary>
        public static void Connect(PressButton button, UiContext ui, UnityAction onClick)
        {
            button.onClick.AddListener(onClick);
            button.onClick.AddListener(ui.Feedback.Click);
        }

        /// <summary>左侧返回、中间标题的顶栏。</summary>
        public static PressButton AddTopBar(Transform parent, UiContext ui, Font font, int size, UnityAction onBack, out Text title)
        {
            title = AddText(parent, "Title", font, size, UiColors.TextPrimary);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(166f, 44f));
            AllowShrink(title);
            var back = AddIconButton(parent, "Back", ui, ui.Skin.iconBack, onBack);
            Place((RectTransform)back.transform, new Vector2(0f, 1f), new Vector2(16f, -8f), new Vector2(44f, 44f));
            return back;
        }

        public static Color Darken(Color color, float factor) => new Color(color.r * factor, color.g * factor, color.b * factor, color.a);

        static Image AddSliced(Transform parent, string name, Sprite sprite, Color color, float radius)
        {
            var image = AddImage(parent, name, color, sprite);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = ArtRadius / radius;
            Stretch(image.rectTransform);
            return image;
        }

        public static void Stretch(RectTransform rect, float margin = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(margin, margin);
            rect.offsetMax = new Vector2(-margin, -margin);
        }

        /// <summary>按父节点上的一个锚点定位，pivot 与锚点相同。</summary>
        public static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
