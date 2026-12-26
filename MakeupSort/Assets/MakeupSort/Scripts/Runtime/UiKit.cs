using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>Design.md 第 4.1 节的界面色。</summary>
    static class UiColors
    {
        public static readonly Color Panel = Hex(0xFFFCF8);
        public static readonly Color PanelStroke = Hex(0xE6E0D8);
        public static readonly Color TextPrimary = Hex(0x2C2C2C);
        public static readonly Color TextOnAccent = Hex(0xFFFFFF);
        public static readonly Color Accent = Hex(0xB76E79);

        // Design.md 建议 40%，叠在珍珠白盒沿上看不出来，提到 70%。
        public static readonly Color AccentWeak = WithAlpha(Accent, 0.7f);

        public static readonly Color Champagne = Hex(0xD4AF77);
        public static readonly Color Sparkle = Hex(0xFFF1D6);
        public static readonly Color Warn = Hex(0xE7A0A8);
        public static readonly Color Veil = WithAlpha(TextPrimary, 0.28f);

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);
    }

    /// <summary>关卡页界面的搭建函数。只有按钮和显式指定的底板接收点击。</summary>
    static class UiKit
    {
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

        public static Button AddButton(Transform parent, string name, GameSkin skin, Color color, Color textColor, UnityAction onClick, out Text label)
        {
            var image = AddImage(parent, name, color, skin.rounded, true);
            image.type = Image.Type.Sliced;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);
            label = AddText(image.transform, "Label", skin.bodyFont, 17, textColor);
            Stretch(label.rectTransform);
            return button;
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
