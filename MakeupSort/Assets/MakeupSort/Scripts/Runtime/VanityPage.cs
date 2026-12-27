using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>
    /// 梳妆台：上半部分摆 4 件里程碑物品，点一下听声；下半部分是外观，先预览，再购买或换上。
    /// 预览只改这一页的画面，离开或选别的就还原。
    /// </summary>
    public sealed class VanityPage : Page
    {
        /// <summary>物品切图的画布，台面接触点离顶边 108 pt。与 render_vanity.py 一致。</summary>
        internal static readonly Vector2 ItemCanvas = new Vector2(110f, 140f);

        const float ItemBase = 108f;
        const float ContentWidth = 358f;
        const float SceneHeight = 240f;
        const float CardWidth = 100f;
        const float CardHeight = 124f;
        const float CardGap = 10f;
        const float NoticeSeconds = 3f;

        // 台面接触点在场景里的位置，原点左上。后排在前，先画，前排盖住后排。
        static readonly (int LevelId, float X, float Y, Vector2 TapSize)[] Spots =
        {
            (Milestones.BrushHolder, 95f, 162f, new Vector2(56f, 104f)),
            (Milestones.Foundation, 236f, 166f, new Vector2(56f, 100f)),
            (Milestones.CollectorLipstick, 40f, 196f, new Vector2(56f, 100f)),
            (Milestones.Eyeshadow, 163f, 198f, new Vector2(88f, 92f))
        };

        static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        readonly List<Spot> spots = new List<Spot>();
        readonly List<StyleCard> cards = new List<StyleCard>();
        UiContext ui;
        GameApp app;
        Image table;
        Image tray;
        Image boxBack;
        Image boxFront;
        Image redLipstick;
        ScrollRect scroll;
        Text styleName;
        Text notice;
        Text actionLabel;
        Image actionCoin;
        Coroutine noticeTimer;

        // 去商店之前选中的外观，回来后仍停在它上面。
        Cosmetic resume;

        public PressButton BackButton { get; private set; }

        public CoinBadge Coins { get; private set; }

        /// <summary>正在预览的外观。</summary>
        public Cosmetic Preview { get; private set; }

        /// <summary>预览外观的购买、使用或取下按钮。</summary>
        public PressButton ActionButton { get; private set; }

        public string ActionText => actionLabel.text;

        public string StyleName => styleName.text;

        public string Notice => notice.text;

        public PressButton GetItem(int milestoneLevelId) => spots.Single(s => s.LevelId == milestoneLevelId).Button;

        public PressButton GetStyle(string cosmeticId) => cards.Single(c => c.Cosmetic.Id == cosmeticId).Button;

        internal static VanityPage Create(Transform parent, UiContext ui, GameApp app)
        {
            var page = Create<VanityPage>(parent);
            page.ui = ui;
            page.app = app;
            page.BackButton = UiKit.AddTopBar(page.transform, ui, ui.Skin.displayFont, 22, app.Back, out var title);
            title.text = ui.Strings.Get("vanity.title");
            page.Coins = CoinBadge.Create(page.transform, ui, Vector2.one, new Vector2(-16f, -13f), page.OpenShop);

            // 顶栏以下整体居中，高度按最矮的 iPhone 能放下来定。
            var content = UiKit.AddRect(page.transform, "Content");
            UiKit.Place(content, Center, new Vector2(0f, -30f), new Vector2(ContentWidth, 512f));
            page.BuildScene(content);
            page.BuildStyles(content);
            return page;
        }

        void BuildScene(Transform content)
        {
            var scene = UiKit.AddRect(content, "Scene");
            UiKit.Place(scene, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(ContentWidth, SceneHeight));
            UiKit.AddShadow(scene, ui.Skin, 20f, 4f);
            table = UiKit.AddImage(scene, "Table", Color.white);
            UiKit.Stretch(table.rectTransform);
            tray = UiKit.AddImage(scene, "Tray", Color.white);
            UiKit.Stretch(tray.rectTransform);
            BuildBox(scene);
            foreach (var spot in Spots)
            {
                spots.Add(new Spot(scene, ui, spot.LevelId, new Vector2(spot.X, spot.Y), spot.TapSize, () => TapItem(spot.LevelId)));
            }
        }

        /// <summary>右边的收纳盒，装三支口红，用来看收纳盒外观。</summary>
        void BuildBox(Transform scene)
        {
            var box = UiKit.AddRect(scene, "Box");
            UiKit.Place(box, TopLeft, new Vector2(272f, -54f), new Vector2(72f, BoxView.Height));
            boxBack = AddBoxArt(box, "Back");
            var patterns = new[] { "pattern_heart", "pattern_dot", "pattern_bar" };
            var lipstick = ui.Skin.GetTheme(LevelThemes.Lipstick);
            for (var i = 0; i < patterns.Length; i++)
            {
                var item = UiKit.AddImage(box, patterns[i], Color.white, ui.Skin.GetItem(lipstick, patterns[i], true, false));
                UiKit.Place(item.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 6f + i * 40f), ItemView.Size);
                redLipstick = i == 0 ? item : redLipstick;
            }

            boxFront = AddBoxArt(box, "Front");
        }

        static Image AddBoxArt(Transform box, string name)
        {
            var image = UiKit.AddImage(box, name, Color.white);
            UiKit.Stretch(image.rectTransform, -BoxView.ArtMargin);
            return image;
        }

        void BuildStyles(Transform content)
        {
            var heading = UiKit.AddText(content, "Styles", ui.Skin.titleFont, 17, UiColors.TextPrimary);
            heading.text = ui.Strings.Get("vanity.styles");
            heading.alignment = TextAnchor.MiddleLeft;
            UiKit.Place(heading.rectTransform, TopLeft, new Vector2(4f, -SceneHeight - 14f), new Vector2(200f, 24f));

            var viewport = UiKit.AddImage(content, "Style List", Color.clear, null, true);
            UiKit.Place(viewport.rectTransform, TopLeft, new Vector2(0f, -SceneHeight - 44f), new Vector2(ContentWidth, CardHeight));
            viewport.gameObject.AddComponent<RectMask2D>();
            var styles = Cosmetic.All.Where(c => ui.Skin.GetCosmetic(c.Id).thumb != null).ToArray();
            var row = UiKit.AddRect(viewport.transform, "Row");
            UiKit.Place(row, TopLeft, Vector2.zero, new Vector2(styles.Length * (CardWidth + CardGap) - CardGap, CardHeight));
            for (var i = 0; i < styles.Length; i++)
            {
                var style = styles[i];
                var card = new StyleCard(row, ui, style, () => Select(style));
                UiKit.Place((RectTransform)card.Button.transform, TopLeft, new Vector2(i * (CardWidth + CardGap), 0f), new Vector2(CardWidth, CardHeight));
                cards.Add(card);
            }

            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = row;
            scroll.viewport = viewport.rectTransform;
            scroll.vertical = false;

            const float detailTop = -SceneHeight - 44f - CardHeight - 18f;
            styleName = UiKit.AddText(content, "Style Name", ui.Skin.titleFont, 17, UiColors.TextPrimary);
            styleName.alignment = TextAnchor.MiddleLeft;
            UiKit.Place(styleName.rectTransform, TopLeft, new Vector2(4f, detailTop - 2f), new Vector2(196f, 44f));
            notice = UiKit.AddText(content, "Notice", ui.Skin.bodyFont, 13, UiColors.TextPrimary);
            notice.alignment = TextAnchor.MiddleLeft;
            UiKit.Place(notice.rectTransform, TopLeft, new Vector2(4f, detailTop - 48f), new Vector2(220f, 20f));

            ActionButton = UiKit.AddButton(content, "Action", ui, ButtonStyle.Primary, "", Act, out actionLabel);
            UiKit.Place((RectTransform)ActionButton.transform, Vector2.one, new Vector2(0f, detailTop), new Vector2(150f, 48f));
            actionLabel.resizeTextForBestFit = true;
            actionLabel.resizeTextMinSize = 12;
            actionLabel.resizeTextMaxSize = 17;
            actionCoin = UiKit.AddImage(ActionButton.Body, "Coin", Color.white, ui.Skin.iconCoin);
            UiKit.Place(actionCoin.rectTransform, Center, Vector2.zero, new Vector2(20f, 20f));
        }

        protected override void OnOpen()
        {
            Coins.Show(app.Save.Balance);
            scroll.StopMovement();
            Select(resume ?? app.Save.GetEquipped(Cosmetic.BoxSlot));
            resume = null;
            ScrollTo(Preview);
            foreach (var spot in spots)
            {
                spot.Rest();
            }
        }

        void OpenShop()
        {
            resume = Preview;
            app.OpenShop("vanity");
        }

        /// <summary>让这张卡片完整露出来。</summary>
        void ScrollTo(Cosmetic style)
        {
            var right = (cards.FindIndex(c => c.Cosmetic == style) + 1) * (CardWidth + CardGap) - CardGap;
            scroll.content.anchoredPosition = new Vector2(-Mathf.Max(0f, right - ContentWidth), 0f);
        }

        internal override void OnSaveChanged()
        {
            Coins.RollTo(app.Save.Balance);
            Refresh();
        }

        void Select(Cosmetic style)
        {
            Preview = style;
            HideNotice();
            Refresh();
        }

        void Refresh()
        {
            foreach (var spot in spots)
            {
                spot.Show(app.Save.IsUnlocked(spot.LevelId));
            }

            foreach (var card in cards)
            {
                card.Show(card.Cosmetic == Preview, GetStateText(card.Cosmetic, out var price), price);
            }

            ShowScene();
            ShowAction();
        }

        /// <summary>场景里每一类用正在预览的那款，其余用已经换上的。</summary>
        void ShowScene()
        {
            GameSkin.CosmeticArt Art(string slot) =>
                ui.Skin.GetCosmetic(Preview.Slot == slot ? Preview.Id : app.Save.GetEquipped(slot).Id);

            var box = Art(Cosmetic.BoxSlot);
            boxBack.sprite = box.sprite;
            boxFront.sprite = box.frontSprite;
            table.sprite = Art(Cosmetic.TableSlot).sprite;
            tray.sprite = Art(Cosmetic.TraySlot).sprite;
            tray.enabled = tray.sprite != null;
            redLipstick.sprite = ui.Skin.GetItem(ui.Skin.GetTheme(LevelThemes.Lipstick), "pattern_heart", true,
                app.Save.IsUnlocked(Milestones.CollectorLipstick));
        }

        void ShowAction()
        {
            styleName.text = ui.Strings.Get("style." + Preview.Id);
            var owned = app.Save.OwnsCosmetic(Preview);
            var equipped = app.Save.GetEquipped(Preview.Slot) == Preview;
            var price = owned || Preview.MilestoneLevelId != null ? 0 : app.Save.Economy.Cosmetics[Preview.Id];

            // 收纳盒总要用一款，换回经典款即可。台面和托盘没有默认款的卡片，直接取下。
            var removable = equipped && Preview.Slot != Cosmetic.BoxSlot;
            actionLabel.text = price > 0 ? ui.Strings.Get("tool.price", price)
                : !owned ? ui.Strings.Get("vanity.clearLevel", Preview.MilestoneLevelId)
                : removable ? ui.Strings.Get("vanity.remove")
                : equipped ? ui.Strings.Get("vanity.inUse")
                : ui.Strings.Get("vanity.use");
            ActionButton.interactable = price > 0 || (owned && (!equipped || removable));
            actionCoin.enabled = price > 0;
            actionLabel.rectTransform.anchoredPosition = new Vector2(price > 0 ? 12f : 0f, 0f);
            actionCoin.rectTransform.anchoredPosition = new Vector2(-actionLabel.preferredWidth / 2f - 2f, 0f);
        }

        /// <summary>卡片上的状态。要花金币时 price 大于 0。</summary>
        string GetStateText(Cosmetic style, out long price)
        {
            price = 0;
            if (app.Save.GetEquipped(style.Slot) == style)
            {
                return ui.Strings.Get("vanity.inUse");
            }

            if (app.Save.OwnsCosmetic(style))
            {
                return ui.Strings.Get("vanity.owned");
            }

            if (style.MilestoneLevelId is int levelId)
            {
                return ui.Strings.Get("vanity.locked", levelId);
            }

            price = app.Save.Economy.Cosmetics[style.Id];
            return ui.Strings.Get("tool.price", price);
        }

        void Act()
        {
            HideNotice();
            if (app.Save.GetEquipped(Preview.Slot) == Preview)
            {
                app.Save.TryEquip(Cosmetic.GetDefault(Preview.Slot));

                // 取下后场景要露出默认款，预览转回收纳盒。
                Select(app.Save.GetEquipped(Cosmetic.BoxSlot));
                return;
            }

            var price = app.Save.OwnsCosmetic(Preview) ? 0 : app.Save.Economy.Cosmetics[Preview.Id];
            if (price > app.Save.Balance)
            {
                OpenShop();
                return;
            }

            if (!app.Save.TryBuyCosmetic(Preview))
            {
                notice.text = ui.Strings.Get("common.saveFailed");
                noticeTimer = StartCoroutine(HideNoticeLater());
                return;
            }

            if (price > 0)
            {
                app.Analytics.Track(AnalyticsEvents.CoinsSpent, ("purpose", Preview.Id), ("amount", price));
            }

            Coins.RollTo(app.Save.Balance);
            Refresh();
        }

        IEnumerator HideNoticeLater()
        {
            yield return new WaitForSeconds(NoticeSeconds);
            noticeTimer = null;
            notice.text = "";
        }

        void HideNotice()
        {
            if (noticeTimer != null)
            {
                StopCoroutine(noticeTimer);
                noticeTimer = null;
            }

            notice.text = "";
        }

        void TapItem(int levelId)
        {
            var spot = spots.Single(s => s.LevelId == levelId);
            if (!app.Save.IsUnlocked(levelId))
            {
                spot.Play(this, MotionSpec.LockedShakeSeconds, t =>
                    spot.Offset(Mathf.Sin(t * 4f * Mathf.PI) * MotionSpec.LockedShakeDistance * (1f - t)));
                return;
            }

            ui.Feedback.Showcase(ui.Skin.GetMilestone(levelId).sound);
            spot.Play(this, MotionSpec.ShowcaseSeconds, t => spot.Scale(1f + MotionSpec.ShowcaseScale * Mathf.Sin(t * Mathf.PI) * (1f - 0.4f * t)));
        }

        /// <summary>台面上的一个固定位置。</summary>
        sealed class Spot
        {
            readonly Image picture;
            readonly GameObject label;
            readonly GameSkin.MilestoneArt art;
            Coroutine motion;

            public Spot(Transform scene, UiContext ui, int levelId, Vector2 contact, Vector2 tapSize, UnityEngine.Events.UnityAction onTap)
            {
                LevelId = levelId;
                art = ui.Skin.GetMilestone(levelId);
                Button = PressButton.Create(scene, $"Item {levelId}");
                var rect = (RectTransform)Button.transform;
                UiKit.Place(rect, TopLeft, Vector2.zero, tapSize);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.anchoredPosition = new Vector2(contact.x, -contact.y - 10f);
                Button.onClick.AddListener(onTap);

                // 以台面接触点为轴，弹起时底部不离开台面。
                picture = UiKit.AddImage(Button.Body, "Picture", Color.white);
                UiKit.Place(picture.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, ItemCanvas);
                picture.rectTransform.pivot = new Vector2(0.5f, 1f - ItemBase / ItemCanvas.y);
                picture.rectTransform.anchoredPosition = new Vector2(0f, 10f);

                var pill = UiKit.AddPanel(Button.Body, "Locked", ui.Skin, UiColors.Panel, 10f);
                UiKit.Place(pill.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(54f, 20f));
                var text = UiKit.AddText(pill.transform, "Level", ui.Skin.bodyFont, 12, UiColors.TextPrimary);
                text.text = ui.Strings.Get("vanity.locked", levelId);
                UiKit.Stretch(text.rectTransform);
                label = pill.gameObject;
            }

            public int LevelId { get; }

            public PressButton Button { get; }

            public void Show(bool unlocked)
            {
                picture.sprite = unlocked ? art.sprite : art.shape;
                picture.color = unlocked ? Color.white : UiColors.Silhouette;
                label.SetActive(!unlocked);
            }

            public void Play(MonoBehaviour host, float seconds, System.Action<float> step)
            {
                if (motion != null)
                {
                    host.StopCoroutine(motion);
                }

                Rest();
                motion = host.StartCoroutine(Motion.Run(0f, seconds, step));
            }

            public void Scale(float scale) => picture.rectTransform.localScale = Vector3.one * scale;

            public void Offset(float x) => picture.rectTransform.anchoredPosition = new Vector2(x, 10f);

            public void Rest()
            {
                Scale(1f);
                Offset(0f);
            }
        }

        /// <summary>外观列表里的一张卡片。点一下预览。</summary>
        sealed class StyleCard
        {
            const float CoinSize = 14f;

            readonly Image ring;
            readonly Text state;
            readonly Image coin;

            public StyleCard(Transform row, UiContext ui, Cosmetic cosmetic, UnityEngine.Events.UnityAction onClick)
            {
                Cosmetic = cosmetic;
                Button = PressButton.Create(row, cosmetic.Id);
                Button.AddFace(ui.Skin, UiColors.Panel, 16f, false);
                ring = UiKit.AddRing(Button.Body, "Ring", ui.Skin, UiColors.Accent, 16f);
                var thumb = UiKit.AddImage(Button.Body, "Thumb", Color.white, ui.Skin.GetCosmetic(cosmetic.Id).thumb);
                UiKit.Place(thumb.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(84f, 84f));
                state = UiKit.AddText(Button.Body, "State", ui.Skin.bodyFont, 12, UiColors.TextPrimary);
                UiKit.Place(state.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(CardWidth, 18f));
                coin = UiKit.AddImage(Button.Body, "Coin", Color.white, ui.Skin.iconCoin);
                UiKit.Place(coin.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(CoinSize, CoinSize));
                UiKit.Connect(Button, ui, onClick);
            }

            public Cosmetic Cosmetic { get; }

            public PressButton Button { get; }

            public void Show(bool selected, string text, long price)
            {
                ring.enabled = selected;
                state.text = text;
                coin.enabled = price > 0;
                state.rectTransform.anchoredPosition = new Vector2(price > 0 ? 9f : 0f, 8f);
                coin.rectTransform.anchoredPosition = new Vector2(-state.preferredWidth / 2f, 10f);
            }
        }
    }
}
