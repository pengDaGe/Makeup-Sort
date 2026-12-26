using UnityEngine;

namespace MakeupSort.Runtime
{
    /// <summary>买断页入口。目前只说明解锁内容；价格、购买和恢复在里程碑 7 接商店，按钮先保持不可点。</summary>
    public sealed class PaywallPage : Page
    {
        public PressButton BackButton { get; private set; }

        public PressButton BuyButton { get; private set; }

        internal static PaywallPage Create(Transform parent, UiContext ui, GameApp app)
        {
            var page = Create<PaywallPage>(parent);
            page.BackButton = UiKit.AddTopBar(page.transform, ui, ui.Skin.displayFont, 22, app.Back, out _);

            var top = new Vector2(0.5f, 1f);
            var card = UiKit.AddRect(page.transform, "Card");
            UiKit.Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(334f, 372f));
            UiKit.AddShadow(card, ui.Skin, 24f, 8f);
            UiKit.AddPanel(card, "Panel", ui.Skin, UiColors.Panel, 24f);

            var title = UiKit.AddText(card, "Title", ui.Skin.displayFont, 28, UiColors.TextPrimary);
            title.text = HomePage.GameTitle;
            UiKit.Place(title.rectTransform, top, new Vector2(0f, -28f), new Vector2(302f, 80f));
            var content = UiKit.AddText(card, "Content", ui.Skin.titleFont, 18, UiColors.TextPrimary);
            content.text = "Unlock Levels 11–30";
            UiKit.Place(content.rectTransform, top, new Vector2(0f, -128f), new Vector2(302f, 28f));
            var terms = UiKit.AddText(card, "Terms", ui.Skin.bodyFont, 16, UiColors.TextPrimary);
            terms.text = "One purchase.\nUnlocked forever.";
            UiKit.Place(terms.rectTransform, top, new Vector2(0f, -164f), new Vector2(302f, 48f));

            page.BuyButton = UiKit.AddButton(card, "Buy", ui, ButtonStyle.Primary, "Buy", () => { }, out _);
            page.BuyButton.interactable = false;
            UiKit.Place((RectTransform)page.BuyButton.transform, top, new Vector2(0f, -236f), new Vector2(260f, 50f));
            var restore = UiKit.AddButton(card, "Restore", ui, ButtonStyle.Secondary, "Restore Purchases", () => { }, out _);
            restore.interactable = false;
            UiKit.Place((RectTransform)restore.transform, top, new Vector2(0f, -298f), new Vector2(260f, 50f));
            return page;
        }
    }
}
