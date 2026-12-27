using System;
using MakeupSort.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>通关、失败和无解共用的弹层。出现时盖住整个关卡页，挡住点击。</summary>
    public sealed class ResultPanel : MonoBehaviour, IPointerClickHandler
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
        const float NoteHeight = 24f;
        const float SubtitleHeight = 24f;
        const float PriceIconSize = 20f;

        UiContext ui;
        CanvasGroup group;
        RectTransform card;
        RectTransform coinRow;
        Text coins;
        Text milestone;
        WinReward reward;
        float rewardHeight;
        Text title;
        Text subtitle;
        Text primaryLabel;
        Text secondaryLabel;
        Text tertiaryLabel;
        Action onPrimary;
        Action onSecondary;
        Action onTertiary;
        Action onDismiss;
        Text note;
        Text price;
        Image priceIcon;

        /// <summary>弹层是否生效。关闭动画期间已经是 false，也不再挡点击。</summary>
        public bool IsVisible { get; private set; }

        public string Title => title.text;

        public string Subtitle => subtitle.text;

        /// <summary>主按钮上的金币价格，不收金币时为空字符串。</summary>
        public string PriceText => price.text;

        public string PrimaryText => primaryLabel.text;

        public string SecondaryText => SecondaryButton.gameObject.activeSelf ? secondaryLabel.text : "";

        public string TertiaryText => TertiaryButton.gameObject.activeSelf ? tertiaryLabel.text : "";

        /// <summary>本关获得的金币，没有时为 null。</summary>
        public string CoinText => coinRow.gameObject.activeSelf ? coins.text : null;

        public string MilestoneText => milestone.gameObject.activeSelf ? milestone.text : null;

        /// <summary>主按钮。</summary>
        public PressButton Button { get; private set; }

        /// <summary>次按钮，没有第二个选择时不显示。</summary>
        public PressButton SecondaryButton { get; private set; }

        /// <summary>第三个按钮，失败页同时给加空盒、重开和回首页时使用。</summary>
        public PressButton TertiaryButton { get; private set; }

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
            view.title = UiKit.AddText(view.card, "Title", ui.TitleFont, 22, UiColors.TextPrimary);
            UiKit.Place(view.title.rectTransform, top, new Vector2(0f, -28f), new Vector2(280f, 32f));
            view.subtitle = UiKit.AddText(view.card, "Subtitle", ui.BodyFont, 16, UiColors.TextPrimary);
            UiKit.Place(view.subtitle.rectTransform, top, new Vector2(0f, -66f), new Vector2(264f, SubtitleHeight));

            view.coinRow = UiKit.AddRect(view.card, "Coins");
            UiKit.Place(view.coinRow, top, new Vector2(0f, -98f), new Vector2(0f, 32f));
            var left = new Vector2(0f, 0.5f);
            UiKit.Place(UiKit.AddImage(view.coinRow, "Icon", Color.white, ui.Skin.iconCoin).rectTransform, left, Vector2.zero, Vector2.one * CoinIconSize);
            view.coins = UiKit.AddText(view.coinRow, "Amount", ui.TitleFont, 22, UiColors.TextPrimary);
            view.coins.alignment = TextAnchor.MiddleLeft;
            view.coins.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Place(view.coins.rectTransform, left, new Vector2(CoinIconSize + CoinIconGap, 0f), new Vector2(0f, 32f));
            view.milestone = UiKit.AddText(view.card, "Milestone", ui.BodyFont, 16, UiColors.TextPrimary);
            UiKit.Place(view.milestone.rectTransform, top, new Vector2(0f, -132f), new Vector2(280f, 24f));

            view.Button = UiKit.AddButton(view.card, "Primary", ui, ButtonStyle.Primary, "", () => view.onPrimary(), out view.primaryLabel);
            UiKit.Place((RectTransform)view.Button.transform, top, new Vector2(0f, -ButtonTop), new Vector2(236f, 50f));
            var center = new Vector2(0.5f, 0.5f);
            view.priceIcon = UiKit.AddImage(view.Button.Body, "Price Icon", Color.white, ui.Skin.iconCoin);
            UiKit.Place(view.priceIcon.rectTransform, center, Vector2.zero, Vector2.one * PriceIconSize);
            view.price = UiKit.AddText(view.Button.Body, "Price", ui.BodyFont, 17, UiColors.TextOnAccent);
            view.price.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Place(view.price.rectTransform, center, Vector2.zero, new Vector2(0f, 50f));
            view.note = UiKit.AddText(view.card, "Note", ui.BodyFont, 12, UiColors.TextMuted);
            UiKit.Place(view.note.rectTransform, top, Vector2.zero, new Vector2(280f, 18f));
            view.SecondaryButton = UiKit.AddButton(view.card, "Secondary", ui, ButtonStyle.Secondary, "", () => view.onSecondary(), out view.secondaryLabel);
            UiKit.Place((RectTransform)view.SecondaryButton.transform, top, new Vector2(0f, -ButtonTop - SecondaryHeight), new Vector2(236f, 50f));
            view.TertiaryButton = UiKit.AddButton(view.card, "Tertiary", ui, ButtonStyle.Secondary, "", () => view.onTertiary(), out view.tertiaryLabel);
            UiKit.Place((RectTransform)view.TertiaryButton.transform, top, new Vector2(0f, -ButtonTop - 2f * SecondaryHeight), new Vector2(236f, 50f));

            view.Snap();
            return view;
        }

        /// <summary>
        /// 弹层已经开着时只换内容，不重播出现动画。卡片底边不动，靠下的按钮留在原位，结果出来时不会误点。
        /// </summary>
        /// <param name="cost">主按钮要花的金币，0 不显示。</param>
        /// <param name="noteText">主按钮下面的一行小字。</param>
        /// <param name="ready">主按钮能不能点。</param>
        /// <param name="dismiss">点卡片以外的地方时执行，null 表示不能这样关掉。</param>
        /// <param name="earned">本关获得的金币。为 0 的项不显示，也不留空白。</param>
        internal void Show(string titleText, string subtitleText, WinReward earned, string primaryText, Action primary,
            string secondaryText = null, Action secondary = null, string tertiaryText = null, Action tertiary = null,
            long cost = 0, string noteText = null, bool ready = true, Action dismiss = null)
        {
            var wasVisible = IsVisible;
            onDismiss = dismiss;
            note.text = noteText ?? "";
            Button.interactable = ready;
            title.text = titleText;
            subtitle.text = subtitleText;
            primaryLabel.text = primaryText;
            onPrimary = primary;
            secondaryLabel.text = secondaryText;
            onSecondary = secondary;
            tertiaryLabel.text = tertiaryText;
            onTertiary = tertiary;
            SecondaryButton.gameObject.SetActive(secondary != null);
            TertiaryButton.gameObject.SetActive(tertiary != null);
            rewardHeight = LayOutReward(earned);
            LayOutPrice(cost, ready);
            LayOutCard(wasVisible);
            if (wasVisible)
            {
                WriteReward(1f);
                return;
            }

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

        /// <summary>弹层开着时临时换掉副标题，例如金币不够。</summary>
        internal void ShowNotice(string text)
        {
            subtitle.text = text;
            LayOutCard(true);
        }

        /// <summary>副标题在有些语言里要两行，多出的高度把下面的内容往下推。</summary>
        void LayOutCard(bool keepBottom)
        {
            var bottom = card.anchoredPosition.y - card.sizeDelta.y / 2f;
            var subtitleHeight = Mathf.Max(SubtitleHeight, Mathf.Ceil(subtitle.preferredHeight));
            subtitle.rectTransform.sizeDelta = new Vector2(subtitle.rectTransform.sizeDelta.x, subtitleHeight);
            var added = rewardHeight + subtitleHeight - SubtitleHeight;
            var noteHeight = note.text.Length > 0 ? NoteHeight : 0f;
            SetY(coinRow, -98f - subtitleHeight + SubtitleHeight);
            SetY(milestone, -132f - subtitleHeight + SubtitleHeight);
            SetY(note, -ButtonTop - added - 55f);
            SetY(Button, -ButtonTop - added);
            SetY(SecondaryButton, -ButtonTop - added - noteHeight - SecondaryHeight);
            SetY(TertiaryButton, -ButtonTop - added - noteHeight - 2f * SecondaryHeight);
            var buttons = TertiaryButton.gameObject.activeSelf ? SecondaryHeight : SecondaryButton.gameObject.activeSelf ? 0f : -SecondaryHeight;
            card.sizeDelta = new Vector2(card.sizeDelta.x, CardHeight + added + noteHeight + buttons);
            card.anchoredPosition = keepBottom ? new Vector2(0f, bottom + card.sizeDelta.y / 2f) : Vector2.zero;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (IsVisible && !RectTransformUtility.RectangleContainsScreenPoint(card, eventData.position, eventData.pressEventCamera))
            {
                onDismiss?.Invoke();
            }
        }

        /// <summary>主按钮文字后面接金币图标和价格，整组居中。</summary>
        void LayOutPrice(long cost, bool ready)
        {
            price.text = cost > 0 ? ui.Strings.Get("tool.price", cost) : "";
            price.color = ready ? UiColors.TextOnAccent : UiColors.TextPrimary;
            priceIcon.enabled = cost > 0;
            var tail = cost > 0 ? 10f + PriceIconSize + 4f + price.preferredWidth : 0f;
            var width = primaryLabel.preferredWidth + tail;
            primaryLabel.rectTransform.anchoredPosition = new Vector2(-tail / 2f, 0f);
            priceIcon.rectTransform.anchoredPosition = new Vector2(width / 2f - price.preferredWidth - 4f - PriceIconSize / 2f, 0f);
            price.rectTransform.anchoredPosition = new Vector2(width / 2f - price.preferredWidth / 2f, 0f);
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
