using System;
using System.Collections;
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

    /// <summary>
    /// 一只亚克力盒：盒身在口红后面，盒面高光在口红前面。只管外观和格位，不判断规则。
    /// </summary>
    public sealed class BoxView : MonoBehaviour, IPointerClickHandler
    {
        const float Padding = 5f;
        const float SlotHeight = 40f;

        // 贴图四周留给投影和光晕的边。
        internal const float ArtMargin = 12f;

        public const float Height = LevelCurve.Capacity * SlotHeight + 2f * Padding;

        readonly List<ItemView> items = new List<ItemView>();
        RectTransform rect;
        RectTransform front;
        RectTransform sweep;
        Image back;
        Image frame;
        Image ring;
        Image glow;
        Action onTap;
        Coroutine glowing;

        public BoxHighlight Highlight { get; private set; }

        /// <summary>当前上浮的件数。</summary>
        public int RaisedCount { get; private set; }

        /// <summary>盒内从底到顶的口红。</summary>
        public IReadOnlyList<ItemView> Items => items;

        /// <summary>画面上从底到顶的图案，直接读自显示中的口红。</summary>
        public IReadOnlyList<string> ShownPatterns => items.Where(i => i.gameObject.activeInHierarchy).Select(i => i.PatternId).ToArray();

        internal static BoxView Create(Transform backLayer, Transform frontLayer, GameSkin skin, int index, Action onTap)
        {
            var hitArea = UiKit.AddImage(backLayer, $"Box {index}", Color.clear, null, true);
            var view = hitArea.gameObject.AddComponent<BoxView>();
            view.rect = hitArea.rectTransform;
            view.onTap = onTap;
            view.back = AddArt(view.rect, "Back", null);

            view.front = UiKit.AddRect(frontLayer, $"Box Front {index}");
            view.frame = AddArt(view.front, "Front", null);
            view.ring = AddArt(view.front, "Ring", skin.boxRing);
            view.glow = AddArt(view.front, "Glow", skin.boxGlow);

            // 扫光只在盒内可见。
            var clip = UiKit.AddRect(view.front, "Sweep Clip");
            UiKit.Stretch(clip, 2f);
            clip.gameObject.AddComponent<RectMask2D>();
            view.sweep = UiKit.AddImage(clip, "Sweep", Color.white, skin.sweep).rectTransform;
            return view;
        }

        /// <summary>换收纳盒外观。</summary>
        internal void SetStyle(GameSkin.CosmeticArt style)
        {
            back.sprite = style.sprite;
            frame.sprite = style.frontSprite;
        }

        internal void LayOut(Vector2 center, float width)
        {
            gameObject.SetActive(true);
            front.gameObject.SetActive(true);
            var middle = new Vector2(0.5f, 0.5f);
            UiKit.Place(rect, middle, center, new Vector2(width, Height));
            UiKit.Place(front, middle, center, new Vector2(width, Height));
            UiKit.Place(sweep, middle, Vector2.zero, new Vector2(60f, Height));
            StopAllCoroutines();
            glowing = null;
            glow.color = Color.clear;
            sweep.gameObject.SetActive(false);
            items.Clear();
            RaisedCount = 0;
        }

        internal Vector2 Center => rect.anchoredPosition;

        /// <summary>连同盒里的口红一起挪到 center。</summary>
        internal void MoveTo(Vector2 center)
        {
            rect.anchoredPosition = center;
            front.anchoredPosition = center;
            for (var i = 0; i < items.Count; i++)
            {
                items[i].MoveTo(GetSlotPosition(i));
            }
        }

        internal void Hide()
        {
            items.Clear();
            gameObject.SetActive(false);
            front.gameObject.SetActive(false);
        }

        /// <summary>第 slot 格中心，坐标与 ItemView 相同。</summary>
        internal Vector2 GetSlotPosition(int slot) =>
            rect.anchoredPosition + new Vector2(0f, -Height / 2f + Padding + (slot + 0.5f) * SlotHeight);

        internal void Push(ItemView item) => items.Add(item);

        internal ItemView[] Pop(int count)
        {
            var popped = items.Skip(items.Count - count).ToArray();
            items.RemoveRange(items.Count - count, count);
            RaisedCount = Mathf.Max(0, RaisedCount - count);
            return popped;
        }

        /// <summary>顶部 count 件上浮。最上面一支先动，下面的略晚跟上。</summary>
        internal void Raise(int count)
        {
            RaisedCount = count;
            var bottom = items.Count - count;
            for (var i = bottom; i < items.Count; i++)
            {
                items[i].Lift(GetSlotPosition(i), i == bottom, i == items.Count - 1 ? 0f : MotionSpec.LiftFollowDelay);
            }
        }

        /// <summary>仍上浮的口红落回原格。</summary>
        internal void Settle()
        {
            for (var i = items.Count - RaisedCount; i < items.Count; i++)
            {
                items[i].Settle(GetSlotPosition(i));
            }

            RaisedCount = 0;
        }

        /// <summary>上浮的一叠轻抖后落回。抖完时回调一次。</summary>
        internal void Shake(Action onShaken)
        {
            var bottom = items.Count - RaisedCount;
            for (var i = bottom; i < items.Count; i++)
            {
                items[i].Shake(GetSlotPosition(i), i == bottom ? onShaken : null);
            }

            RaisedCount = 0;
        }

        internal void SetHighlight(BoxHighlight highlight)
        {
            Highlight = highlight;
            ring.color = GetRingColor(highlight);
        }

        /// <summary>单盒完成的一圈柔光。</summary>
        internal void Glow()
        {
            if (glowing != null)
            {
                StopCoroutine(glowing);
            }

            glowing = StartCoroutine(Motion.Run(0f, MotionSpec.BoxGlowSeconds, t =>
            {
                var color = UiColors.Champagne;
                color.a = Mathf.Sin(t * Mathf.PI);
                glow.color = color;
            }));
        }

        /// <summary>整关完成时从左到右扫过的高光。</summary>
        internal void Sweep(float delay)
        {
            StartCoroutine(PlaySweep(delay));
        }

        IEnumerator PlaySweep(float delay)
        {
            var reach = rect.rect.width / 2f + sweep.rect.width;
            yield return Motion.Run(delay, MotionSpec.WinSweepSeconds, t =>
            {
                sweep.gameObject.SetActive(true);
                sweep.anchoredPosition = new Vector2(Mathf.Lerp(-reach, reach, Motion.EaseInOut(t)), 0f);
            });
            sweep.gameObject.SetActive(false);
        }

        public void OnPointerClick(PointerEventData eventData) => onTap();

        static Image AddArt(Transform parent, string name, Sprite sprite)
        {
            var image = UiKit.AddImage(parent, name, Color.white, sprite);
            image.type = Image.Type.Sliced;
            UiKit.Stretch(image.rectTransform, -ArtMargin);
            return image;
        }

        static Color GetRingColor(BoxHighlight highlight)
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
                    return Color.clear;
            }
        }
    }
}
