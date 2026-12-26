using System;
using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    public enum BoxHighlight
    {
        None,

        /// <summary>可以放入选中的一叠。</summary>
        Target,

        Selected,

        Completed
    }

    /// <summary>一只收纳盒的灰盒显示。只按传入的盒内容作画，不判断规则。</summary>
    public sealed class BoxView : MonoBehaviour, IPointerClickHandler
    {
        const float Padding = 5f;
        const float ItemHeight = 40f;
        const float RaiseDistance = 16f;
        const float FrameWidth = 2f;

        public const float Height = LevelCurve.Capacity * ItemHeight + 2f * Padding;

        readonly List<Image> items = new List<Image>();
        readonly List<PatternGraphic> patterns = new List<PatternGraphic>();
        Image frame;
        Action onTap;

        public BoxHighlight Highlight { get; private set; }

        /// <summary>当前上浮的件数。</summary>
        public int RaisedCount { get; private set; }

        /// <summary>画面上从底到顶的图案，直接读自显示中的物品。</summary>
        public IReadOnlyList<string> ShownPatterns =>
            patterns.Where(p => p.gameObject.activeInHierarchy).Select(p => p.PatternId).ToArray();

        internal static BoxView Create(Transform parent, int index, Action onTap)
        {
            // 外框同时是点击区。
            var frame = UiKit.AddImage(parent, $"Box {index}", UiColors.PanelStroke, true);
            var view = frame.gameObject.AddComponent<BoxView>();
            view.frame = frame;
            view.onTap = onTap;
            UiKit.Stretch(UiKit.AddImage(frame.transform, "Body", UiColors.Panel).rectTransform, FrameWidth);

            for (var slot = 1; slot < LevelCurve.Capacity; slot++)
            {
                PlaceSlot(UiKit.AddImage(frame.transform, $"Line {slot}", UiColors.PanelStroke).rectTransform, slot, 1f);
            }

            for (var slot = 0; slot < LevelCurve.Capacity; slot++)
            {
                var item = UiKit.AddImage(frame.transform, $"Item {slot}", Color.white);
                PlaceSlot(item.rectTransform, slot, ItemHeight - 2f);
                var pattern = UiKit.AddRect(item.transform, "Pattern").gameObject.AddComponent<PatternGraphic>();
                pattern.raycastTarget = false;
                UiKit.Stretch(pattern.rectTransform, 2f);
                view.items.Add(item);
                view.patterns.Add(pattern);
            }

            return view;
        }

        internal void Show(IReadOnlyList<int> box, int raisedCount, BoxHighlight highlight, Func<int, ShadeStyle> getStyle)
        {
            Highlight = highlight;
            RaisedCount = raisedCount;
            frame.color = GetFrameColor(highlight);
            for (var slot = 0; slot < items.Count; slot++)
            {
                var visible = slot < box.Count;
                items[slot].gameObject.SetActive(visible);
                if (!visible)
                {
                    continue;
                }

                var style = getStyle(box[slot]);
                items[slot].color = style.Color;
                patterns[slot].PatternId = style.PatternId;
                var raise = slot >= box.Count - raisedCount ? RaiseDistance : 0f;
                items[slot].rectTransform.anchoredPosition = new Vector2(0f, GetSlotBottom(slot) + 1f + raise);
            }
        }

        public void OnPointerClick(PointerEventData eventData) => onTap();

        static float GetSlotBottom(int slot) => Padding + slot * ItemHeight;

        static void PlaceSlot(RectTransform rect, int slot, float height)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(-2f * Padding, height);
            rect.anchoredPosition = new Vector2(0f, GetSlotBottom(slot));
        }

        static Color GetFrameColor(BoxHighlight highlight)
        {
            switch (highlight)
            {
                case BoxHighlight.Selected:
                    return UiColors.Accent;
                case BoxHighlight.Target:
                    return UiColors.AccentWeak;
                case BoxHighlight.Completed:
                    return UiColors.Champagne;
                default:
                    return UiColors.PanelStroke;
            }
        }
    }

    /// <summary>一个色号在画面上的颜色和图案。</summary>
    readonly struct ShadeStyle
    {
        public ShadeStyle(ShadeDefinition shade)
        {
            if (!ColorUtility.TryParseHtmlString(shade.Color, out var color))
            {
                throw new FormatException($"色号 {shade.ShadeId} 的颜色 {shade.Color} 无效。");
            }

            Color = color;
            PatternId = shade.PatternId;
        }

        public Color Color { get; }

        public string PatternId { get; }
    }
}
