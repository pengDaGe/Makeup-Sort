using UnityEngine;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>金币余额：图标加数字，宽度随数字变化。只显示，不改余额。</summary>
    public sealed class CoinBadge : MonoBehaviour
    {
        const float Height = 34f;
        const float Padding = 10f;
        const float IconSize = 20f;
        const float IconGap = 6f;

        UiContext ui;
        Text amount;
        long shown;
        Coroutine rolling;

        public string AmountText => amount.text;

        /// <param name="corner">贴着父节点的哪个上角。</param>
        internal static CoinBadge Create(Transform parent, UiContext ui, Vector2 corner, Vector2 position)
        {
            var rect = UiKit.AddRect(parent, "Coins");
            UiKit.Place(rect, corner, position, new Vector2(0f, Height));
            var badge = rect.gameObject.AddComponent<CoinBadge>();
            badge.ui = ui;
            UiKit.AddPanel(rect, "Panel", ui.Skin, UiColors.Panel, Height / 2f);

            var left = new Vector2(0f, 0.5f);
            UiKit.Place(UiKit.AddImage(rect, "Icon", Color.white, ui.Skin.iconCoin).rectTransform, left, new Vector2(Padding, 0f), Vector2.one * IconSize);
            badge.amount = UiKit.AddText(rect, "Amount", ui.Skin.titleFont, 16, UiColors.TextPrimary);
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
            rect.sizeDelta = new Vector2(2f * Padding + IconSize + IconGap + Mathf.Ceil(amount.preferredWidth), Height);
        }
    }
}
