using System;
using MakeupSort.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>解锁弹层：展示刚得到的里程碑物品，播放它自己的声音。盖住整个关卡页，挡住点击。</summary>
    public sealed class UnlockPanel : MonoBehaviour
    {
        // 弹层挂在安全区内，向外多铺一段才能盖满刘海和底部。
        const float Overscan = 200f;

        UiContext ui;
        CanvasGroup group;
        RectTransform item;
        Image picture;
        Text title;
        Text body;
        AudioClip sound;
        Action onContinue;
        Action onVanity;

        /// <summary>弹层是否生效。关闭动画期间已经是 false，也不再挡点击。</summary>
        public bool IsVisible { get; private set; }

        public string Title => title.text;

        public string Body => body.text;

        /// <summary>正在展示的物品，点一下再听一次声音。</summary>
        public PressButton ItemButton { get; private set; }

        public PressButton ContinueButton { get; private set; }

        public PressButton VanityButton { get; private set; }

        internal static UnlockPanel Create(Transform parent, UiContext ui)
        {
            var veil = UiKit.AddImage(parent, "Unlock", UiColors.UnlockVeil, null, true);
            UiKit.Stretch(veil.rectTransform, -Overscan);
            var view = veil.gameObject.AddComponent<UnlockPanel>();
            view.ui = ui;
            view.group = veil.gameObject.AddComponent<CanvasGroup>();

            var top = new Vector2(0.5f, 1f);
            var card = UiKit.AddRect(veil.transform, "Card");
            UiKit.Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320f, 476f));
            UiKit.AddShadow(card, ui.Skin, 24f, 8f);
            UiKit.AddPanel(card, "Panel", ui.Skin, UiColors.Panel, 24f);

            view.ItemButton = PressButton.Create(card, "Item");
            view.item = (RectTransform)view.ItemButton.transform;
            UiKit.Place(view.item, new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(190f, 226f));
            view.item.pivot = new Vector2(0.5f, 0.5f);
            view.item.anchoredPosition = new Vector2(0f, -133f);
            var center = new Vector2(0.5f, 0.5f);
            var glow = UiColors.Champagne;
            glow.a = 0.6f;
            UiKit.Place(UiKit.AddImage(view.ItemButton.Body, "Halo", glow, ui.Skin.halo).rectTransform, center, Vector2.zero, new Vector2(250f, 250f));
            view.picture = UiKit.AddImage(view.ItemButton.Body, "Picture", Color.white);
            UiKit.Place(view.picture.rectTransform, center, Vector2.zero, VanityPage.ItemCanvas * 1.6f);
            view.ItemButton.onClick.AddListener(() => ui.Feedback.Showcase(view.sound));

            view.title = UiKit.AddText(card, "Title", ui.Skin.titleFont, 20, UiColors.TextPrimary);
            UiKit.Place(view.title.rectTransform, top, new Vector2(0f, -252f), new Vector2(290f, 30f));
            view.title.resizeTextForBestFit = true;
            view.title.resizeTextMinSize = 15;
            view.title.resizeTextMaxSize = 20;
            view.title.verticalOverflow = VerticalWrapMode.Truncate;
            view.body = UiKit.AddText(card, "Body", ui.Skin.bodyFont, 15, UiColors.TextPrimary);
            UiKit.Place(view.body.rectTransform, top, new Vector2(0f, -286f), new Vector2(272f, 44f));

            view.ContinueButton = UiKit.AddButton(card, "Continue", ui, ButtonStyle.Primary, ui.Strings.Get("unlock.continue"), () => view.onContinue(), out _);
            UiKit.Place((RectTransform)view.ContinueButton.transform, top, new Vector2(0f, -346f), new Vector2(236f, 50f));
            view.VanityButton = UiKit.AddButton(card, "View Vanity", ui, ButtonStyle.Secondary, ui.Strings.Get("unlock.vanity"), () => view.onVanity(), out _);
            UiKit.Place((RectTransform)view.VanityButton.transform, top, new Vector2(0f, -406f), new Vector2(236f, 50f));

            view.Snap();
            return view;
        }

        internal void Show(int milestoneLevelId, Action continued, Action vanity)
        {
            var art = ui.Skin.GetMilestone(milestoneLevelId);
            picture.sprite = art.sprite;
            sound = art.sound;
            title.text = ui.Strings.Get($"unlock.{milestoneLevelId}.title");
            body.text = ui.Strings.Get($"unlock.{milestoneLevelId}.body");
            onContinue = continued;
            onVanity = vanity;

            IsVisible = true;
            group.blocksRaycasts = true;
            StopAllCoroutines();
            ui.Feedback.Showcase(sound);
            StartCoroutine(Motion.Run(0f, MotionSpec.PopupOpenSeconds, t =>
            {
                group.alpha = Mathf.Clamp01(t * 2f);
                item.localScale = Vector3.one * Mathf.LerpUnclamped(MotionSpec.PopupStartScale, 1f, Motion.EaseOutBack(t));
            }));
        }

        /// <summary>淡出。点击立刻放行，不用等动画。</summary>
        internal void Hide()
        {
            IsVisible = false;
            group.blocksRaycasts = false;
            StopAllCoroutines();
            StartCoroutine(Motion.Run(0f, MotionSpec.PopupCloseSeconds, t => group.alpha = 1f - t));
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
            item.localScale = Vector3.one;
        }
    }
}
