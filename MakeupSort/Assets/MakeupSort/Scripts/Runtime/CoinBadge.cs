using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>金币余额：图标加数字，宽度随数字变化。只显示，不改余额。点一下打开商店。</summary>
    public sealed class CoinBadge : MonoBehaviour
    {
        const float Height = 34f;
        const float Padding = 10f;
        const float IconSize = 20f;
        const float IconGap = 6f;
        const float PlusSize = 18f;

        // 余额条高 34 pt，点击范围上下各补到 44 pt。
        const float TapMargin = 5f;

        UiContext ui;
        Text amount;
        long shown;
        Coroutine rolling;
        float extraWidth;

        public string AmountText => amount.text;

        /// <summary>打开商店的按钮。商店页自己的余额不能点，为 null。</summary>
        public PressButton Button { get; private set; }

        /// <param name="corner">贴着父节点的哪个上角。</param>
        /// <param name="onClick">为 null 时只显示。</param>
        /// <param name="showPlus">末尾带加号。只有首页带，其他页顶栏太挤。</param>
        internal static CoinBadge Create(Transform parent, UiContext ui, Vector2 corner, Vector2 position, UnityAction onClick = null, bool showPlus = false)
        {
            var rect = UiKit.AddRect(parent, "Coins");
            UiKit.Place(rect, corner, position, new Vector2(0f, Height));
            var badge = rect.gameObject.AddComponent<CoinBadge>();
            badge.ui = ui;
            var body = rect;
            if (onClick != null)
            {
                badge.Button = PressButton.Create(rect, "Button");
                UiKit.Stretch((RectTransform)badge.Button.transform, -TapMargin);
                UiKit.Stretch(badge.Button.Body, TapMargin);
                UiKit.Connect(badge.Button, ui, onClick);
                body = badge.Button.Body;
            }

            UiKit.AddPanel(body, "Panel", ui.Skin, UiColors.Panel, Height / 2f);
            if (showPlus)
            {
                badge.extraWidth = PlusSize + IconGap - 2f;
                var plus = UiKit.AddImage(body, "Plus", UiColors.Accent, ui.Skin.iconPlus);
                UiKit.Place(plus.rectTransform, new Vector2(1f, 0.5f), new Vector2(-8f, 0f), Vector2.one * PlusSize);
            }

            var left = new Vector2(0f, 0.5f);
            UiKit.Place(UiKit.AddImage(body, "Icon", Color.white, ui.Skin.iconCoin).rectTransform, left, new Vector2(Padding, 0f), Vector2.one * IconSize);
            badge.amount = UiKit.AddText(body, "Amount", ui.Skin.titleFont, 16, UiColors.TextPrimary);
            badge.amount.alignment = TextAnchor.MiddleLeft;
            badge.amount.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Place(badge.amount.rectTransform, left, new Vector2(Padding + IconSize + IconGap, 0f), new Vector2(0f, Height));
            return badge;
        }

        internal void Show(long balance)
        {
            StopRolling();
            Write(balance);
        }

        /// <summary>数字从当前值滚到新值。</summary>
        internal void RollTo(long balance)
        {
            StopRolling();
            var from = shown;
            if (from != balance)
            {
                rolling = StartCoroutine(Motion.Run(0f, MotionSpec.CoinRollSeconds, t => Write(Motion.Roll(from, balance, t))));
            }
        }

        void StopRolling()
        {
            if (rolling != null)
            {
                StopCoroutine(rolling);
                rolling = null;
            }
        }

        void Write(long value)
        {
            shown = value;
            amount.text = ui.Strings.Get("coins.amount", value);
            var rect = (RectTransform)transform;
            rect.sizeDelta = new Vector2(2f * Padding + IconSize + IconGap + Mathf.Ceil(amount.preferredWidth) + extraWidth, Height);
        }
    }
}
