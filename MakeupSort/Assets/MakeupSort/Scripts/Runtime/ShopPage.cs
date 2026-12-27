using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>商店页：三档金币包、余额和一句备份说明。结果提示由 GameApp 统一弹出。</summary>
    public sealed class ShopPage : Page
    {
        const float ContentWidth = 358f;
        const float CardHeight = 108f;
        const float CardGap = 14f;
        const float NoteHeight = 84f;

        readonly List<PackCard> cards = new List<PackCard>();
        UiContext ui;
        GameApp app;
        Text notice;

        public PressButton BackButton { get; private set; }

        public CoinBadge Coins { get; private set; }

        /// <summary>价格没取到时的提示，平时为空字符串。</summary>
        public string Notice => notice.text;

        /// <summary>三档金币包的价格按钮，顺序与 economy.json 相同。</summary>
        public IReadOnlyList<PressButton> BuyButtons => cards.Select(card => card.Button).ToArray();

        public IReadOnlyList<string> PriceTexts => cards.Select(card => card.PriceText).ToArray();

        internal static ShopPage Create(Transform parent, UiContext ui, GameApp app)
        {
            var page = Create<ShopPage>(parent);
            page.ui = ui;
            page.app = app;
            page.BackButton = UiKit.AddTopBar(page.transform, ui, ui.Skin.displayFont, 22, app.Back, out var title);
            title.text = ui.Strings.Get("shop.title");
            page.Coins = CoinBadge.Create(page.transform, ui, Vector2.one, new Vector2(-16f, -13f));

            var packs = app.Shop.Packs;
            var top = new Vector2(0.5f, 1f);
            var listHeight = packs.Count * (CardHeight + CardGap);
            var content = UiKit.AddRect(page.transform, "Content");
            UiKit.Place(content, new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(ContentWidth, 28f + listHeight + NoteHeight));

            // 提示占的位置一直留着，出现时卡片不会跳动。
            page.notice = UiKit.AddText(content, "Notice", ui.Skin.bodyFont, 14, UiColors.TextPrimary);
            UiKit.Place(page.notice.rectTransform, top, Vector2.zero, new Vector2(ContentWidth, 20f));
            for (var i = 0; i < packs.Count; i++)
            {
                page.cards.Add(new PackCard(content, ui, packs[i], ui.Skin.coinPacks[i], -28f - i * (CardHeight + CardGap), app.Shop));
            }

            var note = UiKit.AddText(content, "Note", ui.Skin.bodyFont, 13, UiColors.TextPrimary);
            note.text = ui.Strings.Get("shop.note");
            note.alignment = TextAnchor.UpperCenter;
            note.lineSpacing = 1.1f;
            UiKit.Place(note.rectTransform, top, new Vector2(0f, -28f - listHeight - 4f), new Vector2(ContentWidth - 16f, NoteHeight));
            app.Shop.Changed += page.Refresh;
            return page;
        }

        protected override void OnOpen()
        {
            Coins.Show(app.Save.Balance);
            Refresh();
        }

        internal override void OnSaveChanged() => Coins.RollTo(app.Save.Balance);

        void Refresh()
        {
            notice.text = app.Shop.State == ShopState.Unavailable ? ui.Strings.Get("shop.unavailable") : "";
            foreach (var card in cards)
            {
                card.Show(app.Shop);
            }
        }

        /// <summary>一档金币包：左边图，中间数量，右边价格按钮。</summary>
        sealed class PackCard
        {
            readonly CoinPack pack;
            readonly Text price;

            public PackCard(Transform content, UiContext ui, CoinPack pack, Sprite art, float y, CoinShop shop)
            {
                this.pack = pack;
                var card = UiKit.AddRect(content, pack.Id);
                UiKit.Place(card, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(ContentWidth, CardHeight));
                UiKit.AddShadow(card, ui.Skin, 20f, 4f);
                UiKit.AddPanel(card, "Panel", ui.Skin, UiColors.Panel, 20f);
                var left = new Vector2(0f, 0.5f);
                UiKit.Place(UiKit.AddImage(card, "Picture", Color.white, art).rectTransform, left, new Vector2(8f, 0f), new Vector2(124f, 92f));

                var amount = UiKit.AddText(card, "Amount", ui.Skin.titleFont, 22, UiColors.TextPrimary);
                amount.text = ui.Strings.Get("coins.amount", pack.Coins);
                amount.alignment = TextAnchor.LowerLeft;
                UiKit.Place(amount.rectTransform, left, new Vector2(142f, 12f), new Vector2(90f, 28f));
                var unit = UiKit.AddText(card, "Unit", ui.Skin.bodyFont, 14, UiColors.TextMuted);
                unit.text = ui.Strings.Get("shop.unit");
                unit.alignment = TextAnchor.UpperLeft;
                UiKit.Place(unit.rectTransform, left, new Vector2(142f, -14f), new Vector2(90f, 20f));

                // 有的地区价格很长，字号自动缩小。
                Button = UiKit.AddButton(card, "Buy", ui, ButtonStyle.Primary, "", () => shop.Buy(pack), out price);
                UiKit.Place((RectTransform)Button.transform, new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(108f, 48f));
                price.rectTransform.offsetMin = new Vector2(8f, 0f);
                price.rectTransform.offsetMax = new Vector2(-8f, 0f);
                price.resizeTextForBestFit = true;
                price.resizeTextMinSize = 11;
                price.resizeTextMaxSize = 17;
                price.verticalOverflow = VerticalWrapMode.Truncate;
            }

            public PressButton Button { get; }

            public string PriceText => price.text;

            public void Show(CoinShop shop)
            {
                var found = shop.GetPrice(pack.Id);
                price.text = found ?? (shop.State == ShopState.Loading ? "…" : "—");
                Button.interactable = found != null && !shop.IsBusy;
            }
        }
    }
}
