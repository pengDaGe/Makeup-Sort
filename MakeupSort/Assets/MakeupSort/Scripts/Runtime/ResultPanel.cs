using System;
using UnityEngine;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>通关和失败共用的弹层。出现时盖住整个关卡页，挡住点击。</summary>
    public sealed class ResultPanel : MonoBehaviour
    {
        // 弹层挂在安全区内，向外多铺一段才能盖满刘海和底部。
        const float Overscan = 200f;
        const float CardHeight = 264f;
        const float SecondaryHeight = 60f;

        CanvasGroup group;
        RectTransform card;
        Text title;
        Text subtitle;
        Text primaryLabel;
        Text secondaryLabel;
        Action onPrimary;
        Action onSecondary;

        /// <summary>弹层是否生效。关闭动画期间已经是 false，也不再挡点击。</summary>
        public bool IsVisible { get; private set; }

        public string Title => title.text;

        public string PrimaryText => primaryLabel.text;

        /// <summary>主按钮。</summary>
        public PressButton Button { get; private set; }

        /// <summary>次按钮，没有第二个选择时不显示。</summary>
        public PressButton SecondaryButton { get; private set; }

        internal static ResultPanel Create(Transform parent, UiContext ui)
        {
            var veil = UiKit.AddImage(parent, "Result", UiColors.Veil, null, true);
            UiKit.Stretch(veil.rectTransform, -Overscan);
            var view = veil.gameObject.AddComponent<ResultPanel>();
            view.group = veil.gameObject.AddComponent<CanvasGroup>();

            var top = new Vector2(0.5f, 1f);
            view.card = UiKit.AddRect(veil.transform, "Card");
            UiKit.Place(view.card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, CardHeight));
            UiKit.AddShadow(view.card, ui.Skin, 24f, 8f);
            UiKit.AddPanel(view.card, "Panel", ui.Skin, UiColors.Panel, 24f);
            view.title = UiKit.AddText(view.card, "Title", ui.Skin.titleFont, 22, UiColors.TextPrimary);
            UiKit.Place(view.title.rectTransform, top, new Vector2(0f, -28f), new Vector2(280f, 32f));
            view.subtitle = UiKit.AddText(view.card, "Subtitle", ui.Skin.bodyFont, 16, UiColors.TextPrimary);
            UiKit.Place(view.subtitle.rectTransform, top, new Vector2(0f, -66f), new Vector2(280f, 24f));
            view.Button = UiKit.AddButton(view.card, "Primary", ui, ButtonStyle.Primary, "", () => view.onPrimary(), out view.primaryLabel);
            UiKit.Place((RectTransform)view.Button.transform, top, new Vector2(0f, -118f), new Vector2(236f, 50f));
            view.SecondaryButton = UiKit.AddButton(view.card, "Secondary", ui, ButtonStyle.Secondary, "", () => view.onSecondary(), out view.secondaryLabel);
            UiKit.Place((RectTransform)view.SecondaryButton.transform, top, new Vector2(0f, -118f - SecondaryHeight), new Vector2(236f, 50f));

            view.Snap();
            return view;
        }

        internal void Show(string titleText, string subtitleText, string primaryText, Action primary, string secondaryText = null, Action secondary = null)
        {
            title.text = titleText;
            subtitle.text = subtitleText;
            primaryLabel.text = primaryText;
            onPrimary = primary;
            secondaryLabel.text = secondaryText;
            onSecondary = secondary;
            SecondaryButton.gameObject.SetActive(secondary != null);
            card.sizeDelta = new Vector2(card.sizeDelta.x, secondary != null ? CardHeight : CardHeight - SecondaryHeight);

            IsVisible = true;
            group.blocksRaycasts = true;
            StopAllCoroutines();
            StartCoroutine(Motion.Run(0f, MotionSpec.PopupOpenSeconds, t =>
            {
                group.alpha = Mathf.Clamp01(t * 2f);
                card.localScale = Vector3.one * Mathf.LerpUnclamped(MotionSpec.PopupStartScale, 1f, Motion.EaseOutBack(t));
            }));
        }

        /// <summary>淡出。点击立刻放行，不用等动画。</summary>
        internal void Hide()
        {
            if (!IsVisible)
            {
                return;
            }

            IsVisible = false;
            group.blocksRaycasts = false;
            StopAllCoroutines();
            StartCoroutine(Motion.Run(0f, MotionSpec.PopupCloseSeconds, t =>
            {
                group.alpha = 1f - t;
                card.localScale = Vector3.one * Mathf.Lerp(1f, 0.92f, t);
            }));
        }

        internal void HideNow()
        {
            IsVisible = false;
            Snap();
        }

        // 页面切走会中断动画，直接停在最终样子。
        void OnDisable() => Snap();

        void Snap()
        {
            StopAllCoroutines();
            group.alpha = IsVisible ? 1f : 0f;
            group.blocksRaycasts = IsVisible;
            card.localScale = Vector3.one;
        }
    }
}
