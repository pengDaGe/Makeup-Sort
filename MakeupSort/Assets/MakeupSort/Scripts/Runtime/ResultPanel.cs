using System;
using MakeupSort.Core;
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
        const float ButtonTop = 118f;
        const float CoinRowHeight = 38f;
        const float MilestoneRowHeight = 26f;
        const float CoinIconSize = 26f;
        const float CoinIconGap = 6f;

        UiContext ui;
        CanvasGroup group;
        RectTransform card;
        RectTransform coinRow;
        Text coins;
        Text milestone;
        WinReward reward;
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

        /// <summary>本关获得的金币，没有时为 null。</summary>
        public string CoinText => coinRow.gameObject.activeSelf ? coins.text : null;

        public string MilestoneText => milestone.gameObject.activeSelf ? milestone.text : null;

        /// <summary>主按钮。</summary>
        public PressButton Button { get; private set; }

        /// <summary>次按钮，没有第二个选择时不显示。</summary>
        public PressButton SecondaryButton { get; private set; }

        internal static ResultPanel Create(Transform parent, UiContext ui)
        {
            var veil = UiKit.AddImage(parent, "Result", UiColors.Veil, null, true);
            UiKit.Stretch(veil.rectTransform, -Overscan);
            var view = veil.gameObject.AddComponent<ResultPanel>();
            view.ui = ui;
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

            view.coinRow = UiKit.AddRect(view.card, "Coins");
            UiKit.Place(view.coinRow, top, new Vector2(0f, -98f), new Vector2(0f, 32f));
            var left = new Vector2(0f, 0.5f);
            UiKit.Place(UiKit.AddImage(view.coinRow, "Icon", Color.white, ui.Skin.iconCoin).rectTransform, left, Vector2.zero, Vector2.one * CoinIconSize);
            view.coins = UiKit.AddText(view.coinRow, "Amount", ui.Skin.titleFont, 22, UiColors.TextPrimary);
            view.coins.alignment = TextAnchor.MiddleLeft;
            view.coins.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Place(view.coins.rectTransform, left, new Vector2(CoinIconSize + CoinIconGap, 0f), new Vector2(0f, 32f));
            view.milestone = UiKit.AddText(view.card, "Milestone", ui.Skin.bodyFont, 16, UiColors.TextPrimary);
            UiKit.Place(view.milestone.rectTransform, top, new Vector2(0f, -132f), new Vector2(280f, 24f));

            view.Button = UiKit.AddButton(view.card, "Primary", ui, ButtonStyle.Primary, "", () => view.onPrimary(), out view.primaryLabel);
            UiKit.Place((RectTransform)view.Button.transform, top, new Vector2(0f, -ButtonTop), new Vector2(236f, 50f));
            view.SecondaryButton = UiKit.AddButton(view.card, "Secondary", ui, ButtonStyle.Secondary, "", () => view.onSecondary(), out view.secondaryLabel);
            UiKit.Place((RectTransform)view.SecondaryButton.transform, top, new Vector2(0f, -ButtonTop - SecondaryHeight), new Vector2(236f, 50f));

            view.Snap();
            return view;
        }

        /// <param name="earned">本关获得的金币。为 0 的项不显示，也不留空白。</param>
        internal void Show(string titleText, string subtitleText, WinReward earned, string primaryText, Action primary,
            string secondaryText = null, Action secondary = null)
        {
            title.text = titleText;
            subtitle.text = subtitleText;
            primaryLabel.text = primaryText;
            onPrimary = primary;
            secondaryLabel.text = secondaryText;
            onSecondary = secondary;
            SecondaryButton.gameObject.SetActive(secondary != null);
            var rewardHeight = LayOutReward(earned);
            SetY(Button, -ButtonTop - rewardHeight);
            SetY(SecondaryButton, -ButtonTop - rewardHeight - SecondaryHeight);
            card.sizeDelta = new Vector2(card.sizeDelta.x, CardHeight + rewardHeight - (secondary != null ? 0f : SecondaryHeight));

            IsVisible = true;
            group.blocksRaycasts = true;
            StopAllCoroutines();
            StartCoroutine(Motion.Run(0f, MotionSpec.PopupOpenSeconds, t =>
            {
                group.alpha = Mathf.Clamp01(t * 2f);
                card.localScale = Vector3.one * Mathf.LerpUnclamped(MotionSpec.PopupStartScale, 1f, Motion.EaseOutBack(t));
            }));
            StartCoroutine(Motion.Run(0f, MotionSpec.CoinRollSeconds, WriteReward));
        }

        /// <summary>摆好金币两行，返回它们占的高度。</summary>
        float LayOutReward(WinReward earned)
        {
            reward = earned;
            coinRow.gameObject.SetActive(reward.Coins > 0);
            milestone.gameObject.SetActive(reward.MilestoneCoins > 0);

            // 先按最终数字定宽，滚动时整行不会左右晃。
            WriteReward(1f);
            coinRow.sizeDelta = new Vector2(CoinIconSize + CoinIconGap + coins.preferredWidth, coinRow.sizeDelta.y);
            WriteReward(0f);
            return (reward.Coins > 0 ? CoinRowHeight : 0f) + (reward.MilestoneCoins > 0 ? MilestoneRowHeight : 0f);
        }

        void WriteReward(float t)
        {
            coins.text = ui.Strings.Get("result.coins", Motion.Roll(0, reward.Coins, t));
            milestone.text = ui.Strings.Get("result.milestone", Motion.Roll(0, reward.MilestoneCoins, t));
        }

        static void SetY(Component target, float y)
        {
            ((RectTransform)target.transform).anchoredPosition = new Vector2(0f, y);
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
            WriteReward(1f);
        }
    }
}
