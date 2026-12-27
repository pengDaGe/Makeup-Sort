using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MakeupSort.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>
    /// 关卡页。点击先交给 MatchSession 结算，再播放表现，所以动画途中盘面数据已是最终结果。
    /// 移动和非法反馈期间锁输入；上浮、落回、回弹和完成高光不锁，连续操作不用等。
    /// </summary>
    public sealed class LevelPage : Page, IPointerClickHandler
    {
        const float HintSeconds = 3f;
        const float IntroSeconds = 3f;
        const int MaxExtraBoxes = 2;
        const string UndoTool = "undo";
        const string HintTool = "hint";
        const string ExtraBoxTool = "extraBox";

        readonly ComboPitch combo = new ComboPitch();

        UiContext ui;
        GameApp app;
        LevelCatalog catalog;
        BoardView board;
        Text title;
        Text introText;
        Text hintText;
        Text spendText;
        Coroutine spending;
        Move? hintMove;
        RectTransform tools;
        PressButton undoButton;
        PressButton hintButton;
        Text undoPrice;
        Text hintPrice;
        Image undoCoin;
        Image hintCoin;
        GameObject confirm;
        Text confirmText;
        PressButton confirmButton;
        PressButton cancelButton;
        int solveGeneration;
        bool hintBusy;
        bool extraBoxOffered;
        bool matchSaved;

        // 已经付过费、还没走的那一步。走步之前再点提示只重播，不收费。
        Move? paidHint;

        // 口红正飞向的盒子。落定之前不提前亮出它的完成外观。
        int? landingBox;
        Coroutine hintTimer;
        Coroutine winTimer;
        Coroutine introTimer;
        WinReward reward;

        // 解锁弹层开着时，开局提示先不出，等它关掉。
        bool guidancePending;

        public LevelData Level { get; private set; }

        public MatchSession Session { get; private set; }

        public PlaySettings Settings => ui.Settings;

        public GameFeedback Feedback => ui.Feedback;

        /// <summary>移动或非法反馈正在播放，此时忽略对盘面的点击。</summary>
        public bool IsInputLocked { get; private set; }

        /// <summary>本关使用的盒子，下标与盘面盒号一致。</summary>
        public IReadOnlyList<BoxView> Boxes => board.Boxes;

        public ResultPanel Result { get; private set; }

        /// <summary>里程碑关过后，进入下一关时盖在盘面上的解锁弹层。</summary>
        public UnlockPanel Unlock { get; private set; }

        public PressButton HomeButton { get; private set; }

        public PressButton RetryButton { get; private set; }

        public PressButton SettingsButton { get; private set; }

        public PressButton UndoButton => undoButton;

        public PressButton HintButton => hintButton;

        public CoinBadge Coins { get; private set; }

        /// <summary>难关开局时关卡号下方的难度和奖励，没有时为空字符串。</summary>
        public string Intro => introText.text;

        /// <summary>正在显示的教学提示，没有时为空字符串。</summary>
        public string Hint => hintText.text;

        internal static LevelPage Create(Transform parent, UiContext ui, GameApp app, LevelCatalog catalog)
        {
            var page = Create<LevelPage>(parent);
            page.ui = ui;
            page.app = app;
            page.catalog = catalog;
            page.BuildUi();
            return page;
        }

        /// <summary>从设置页或商店返回：盘面照旧，被打断的动画直接到结果。</summary>
        protected override void OnOpen()
        {
            if (Session == null)
            {
                return;
            }

            Coins.Show(app.Save.Balance);
            ShowBoard();
            RefreshTools();
            introText.text = "";
            if (Hint.Length > 0)
            {
                hintTimer = StartCoroutine(HideHintLater());
            }

            if (guidancePending)
            {
                ShowGuidance();
            }

            RefreshHighlights();
            if (Session.Outcome == BoardOutcome.Lost || (Session.Outcome == BoardOutcome.Won && !Result.IsVisible))
            {
                ShowResult();
            }
        }

        internal override void OnSaveChanged() => Coins.RollTo(app.Save.Balance);

        /// <summary>离开页面会停掉所有协程，这里把等它们收尾的状态一并清掉。</summary>
        protected override void OnClose()
        {
            if (Session.SelectedBox != null)
            {
                Session.TapBlank();
            }

            // 离开页面会停掉求解协程，按钮不能停在等待状态。
            hintBusy = false;
            solveGeneration++;
            CancelMotion();
        }

        /// <summary>开始一关。</summary>
        public void LoadLevel(int levelId)
        {
            app.Analytics.Track(AnalyticsEvents.LevelStart, ("level", levelId));
            Load(levelId);
        }

        /// <summary>从随包 JSON 载入一关，并中断正在播放的表现。重开也走这里，因此总是同一盘。</summary>
        void Load(int levelId)
        {
            Level = catalog.LoadLevel(levelId);
            Session = RestoreMatch(levelId) ?? new MatchSession(Level.CreateBoard());
            matchSaved = app.Save.ActiveMatch != null && app.Save.ActiveMatch.LevelId == levelId;
            reward = default;
            hintBusy = false;
            paidHint = null;
            extraBoxOffered = false;
            solveGeneration++;
            Coins.Show(app.Save.Balance);
            app.Save.RememberLevel(levelId, Level.Seed);
            title.text = ui.Strings.Get("level.title", levelId);
            CancelMotion();
            Result.Hide();
            HideConfirm();
            HideHint();
            HideIntro();
            Feedback.SetTheme(ui.Skin.GetTheme(Level.Theme));
            ShowBoard();
            RestoreHintHighlight();
            guidancePending = true;
            if (app.Save.HasUnseenUnlock(levelId - 1))
            {
                Unlock.Show(levelId - 1, CloseUnlock, OpenVanityFromUnlock);
            }
            else
            {
                Unlock.HideNow();
                ShowGuidance();
            }

            RefreshHighlights();
            RefreshTools();
            if (Session.Outcome != BoardOutcome.Playing)
            {
                ShowResult();
            }
        }

        /// <summary>开局的难度说明和教学提示。</summary>
        void ShowGuidance()
        {
            guidancePending = false;
            ShowIntro();
            ShowHintIfNew();
            ShowToolIntro();
        }

        void CloseUnlock()
        {
            app.Save.MarkUnlockSeen(Level.LevelId - 1);
            Unlock.Hide();
            ShowGuidance();
            RefreshHighlights();
        }

        /// <summary>从梳妆台返回时回到这一关，开局提示那时再出。</summary>
        void OpenVanityFromUnlock()
        {
            app.Save.MarkUnlockSeen(Level.LevelId - 1);
            Unlock.HideNow();
            app.OpenVanity();
        }

        /// <summary>丢掉上一局。从首页进入新的一关之前调用，免得旧盘面和旧弹层闪一下。</summary>
        internal void Discard()
        {
            Session = null;
            HideHint();
            Result.HideNow();
            Unlock.HideNow();
        }

        void CancelMotion()
        {
            if (winTimer != null)
            {
                StopCoroutine(winTimer);
                winTimer = null;
            }

            if (spending != null)
            {
                StopCoroutine(spending);
                spending = null;
            }

            spendText.text = "";
            IsInputLocked = false;
            landingBox = null;
            combo.Reset();
        }

        void ShowBoard()
        {
            var showTools = Level.LevelId >= app.Save.Economy.Tools.UndoLevel;
            board.SetLift(showTools ? 36f : 0f);
            board.SetLook(ui.Skin.GetTheme(Level.Theme), app.Save.IsUnlocked(Milestones.CollectorLipstick),
                ui.Skin.GetCosmetic(app.Save.GetEquipped(Cosmetic.BoxSlot).Id));
            board.Show(Session.Board, Settings.colorBlindAssistEnabled);
        }

        public void Retry()
        {
            if (Session != null && Session.ExtraBoxes > 0 && (confirm == null || !confirm.activeSelf))
            {
                ShowConfirm();
                return;
            }

            HideConfirm();
            app.Save.ClearActiveMatch();
            app.Analytics.Track(AnalyticsEvents.LevelRetry, ("level", Level.LevelId));
            Load(Level.LevelId);
        }

        /// <summary>点到盒子以外的空白处。</summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (!IsInputLocked)
            {
                Play(Session.TapBlank());
            }
        }

        void TapBox(int box)
        {
            if (!IsInputLocked)
            {
                Play(Session.TapBox(box));
            }
        }

        void Play(TapResult tap)
        {
            switch (tap.Kind)
            {
                case TapKind.Ignored:
                    return;
                case TapKind.Selected:
                    board.Boxes[tap.SourceBox].Raise(tap.ItemCount);
                    Feedback.PickUp();
                    break;
                case TapKind.Deselected:
                    combo.Reset();
                    board.Boxes[tap.SourceBox].Settle();
                    break;
                case TapKind.Rejected:
                    combo.Reset();
                    IsInputLocked = true;
                    board.Boxes[tap.SourceBox].Shake(() => IsInputLocked = false);
                    Feedback.Reject();
                    break;
                case TapKind.Moved:
                    IsInputLocked = true;
                    landingBox = tap.TargetBox;
                    if (tap.Outcome == BoardOutcome.Won)
                    {
                        // 先记进度再播表现，中途离开也算通关。
                        reward = app.Save.RecordWin(Level.LevelId, Level.Difficulty);
                        app.Analytics.Track(AnalyticsEvents.LevelComplete, ("level", Level.LevelId), ("moves", Session.History.Count));
                    }
                    else if (tap.Outcome == BoardOutcome.Lost)
                    {
                        app.Analytics.Track(AnalyticsEvents.LevelFail, ("level", Level.LevelId), ("moves", Session.History.Count));
                    }

                    // 与结算同时落盘，动画途中离开也不丢这一步。通关时盘面已随进度一起清掉。
                    paidHint = null;
                    if (matchSaved && tap.Outcome != BoardOutcome.Won)
                    {
                        app.Save.SaveActiveMatch(CaptureMatch());
                    }

                    var pitch = combo.Next(Time.time);
                    board.Move(tap.SourceBox, tap.TargetBox, tap.ItemCount, Settings.fastMoveEnabled, last =>
                    {
                        Feedback.Land(pitch);
                        if (last)
                        {
                            FinishMove(tap);
                        }
                    });
                    if (board.RevealToMatch(Session.Board, Settings.colorBlindAssistEnabled))
                    {
                        Feedback.Reveal();
                    }
                    break;
            }

            // 玩家一动手，就由选中和可放入高亮接管。提示文字仍按时间消失。
            hintMove = null;
            RefreshHighlights();
        }

        /// <summary>最后一件落入后的收尾。胜负早已由规则层判定，这里只展示。</summary>
        void FinishMove(TapResult move)
        {
            IsInputLocked = false;
            landingBox = null;
            if (move.CompletedBox)
            {
                board.Boxes[move.TargetBox].Glow();
                Feedback.BoxComplete();
            }

            ShowHintIfNew();
            RefreshHighlights();
            RefreshTools();
            if (move.Outcome == BoardOutcome.Won)
            {
                winTimer = StartCoroutine(CelebrateThenShowWin());
            }
            else if (move.Outcome == BoardOutcome.Lost)
            {
                ShowResult();
            }
        }

        IEnumerator CelebrateThenShowWin()
        {
            board.Celebrate();
            Feedback.LevelComplete();
            yield return new WaitForSeconds(MotionSpec.WinSeconds);
            winTimer = null;
            ShowResult();
        }

        void ShowResult()
        {
            var strings = ui.Strings;
            var home = strings.Get("common.home");
            Coins.RollTo(app.Save.Balance);
            if (Session.Outcome == BoardOutcome.Lost)
            {
                var checking = CanOfferExtraBox();
                extraBoxOffered = false;
                ShowLost(checking, false);
                if (checking)
                {
                    StartCoroutine(SolveExtraBox(++solveGeneration));
                }
            }
            else if (Level.LevelId < catalog.LevelCount)
            {
                Result.Show(strings.Get("result.won"), title.text, reward, strings.Get("result.next"), OpenNextLevel, home, app.GoHome);
            }
            else
            {
                Result.Show(strings.Get("result.won"), title.text, reward, home, app.GoHome);
            }
        }

        void OpenNextLevel()
        {
            // 通关时若写盘失败，在这里补记一次，否则下一关打不开。已经记过则没有影响。
            app.Save.RecordWin(Level.LevelId, Level.Difficulty);
            app.OpenLevel(Level.LevelId + 1);
        }

        /// <summary>难关开局时标明难度和奖励，几秒后收起。奖励已经领过就只写难度。</summary>
        void ShowIntro()
        {
            HideIntro();
            if (ui.GetDifficultyName(Level.Difficulty) is string difficulty)
            {
                var coins = app.Save.GetPendingReward(Level.LevelId, Level.Difficulty);
                introText.text = coins > 0 ? ui.Strings.Get("level.difficultyReward", difficulty, coins) : difficulty;
                introTimer = StartCoroutine(HideIntroLater());
            }
        }

        void HideIntro()
        {
            if (introTimer != null)
            {
                StopCoroutine(introTimer);
                introTimer = null;
            }

            introText.text = "";
        }

        IEnumerator HideIntroLater()
        {
            yield return new WaitForSeconds(IntroSeconds);
            introTimer = null;
            introText.text = "";
        }

        void RefreshHighlights()
        {
            var state = Session.Board;
            var source = Session.SelectedBox ?? hintMove?.From;
            var targets = Session.SelectedBox is int selected
                ? SortRules.ListLegalMoves(state).Where(m => m.From == selected).Select(m => m.To).ToArray()
                : hintMove is Move hinted ? new[] { hinted.To } : new int[0];

            for (var i = 0; i < state.BoxCount; i++)
            {
                var completed = i != landingBox && SortRules.IsBoxComplete(state.GetBox(i), state.Capacity);
                board.Boxes[i].SetHighlight(i == source ? BoxHighlight.Selected
                    : targets.Contains(i) ? BoxHighlight.Target
                    : completed ? BoxHighlight.Completed
                    : BoxHighlight.None);
            }

            board.SetDemo(GetDemoMove());
        }

        /// <summary>要演示的那一步，件数按当前盘面算。玩家选中了盒子就不演示。</summary>
        Move? GetDemoMove()
        {
            if (Session.SelectedBox == null && hintMove is Move hinted
                && SortRules.TryApplyMove(Session.Board, hinted.From, hinted.To, out _, out var count))
            {
                return new Move(hinted.From, hinted.To, count);
            }

            return null;
        }

        void ShowHintIfNew()
        {
            if (!TutorialHints.TryFind(Level, Session.Board, Session.History.Count, out var hint)
                || app.Save.HasSeenHint(hint.TextId))
            {
                return;
            }

            app.Save.MarkHintSeen(hint.TextId);
            hintText.text = ui.Strings.Get(hint.TextId);
            hintMove = hint.Move;
            if (Level.LevelId == 12)
            {
                board.FlashHidden();
            }

            hintTimer = StartCoroutine(HideHintLater());
        }

        void ShowToolIntro()
        {
            var textId = Level.LevelId == app.Save.Economy.Tools.UndoLevel ? "hint.undo"
                : Level.LevelId == app.Save.Economy.Tools.HintLevel ? "hint.tool" : null;
            if (textId == null || app.Save.HasSeenHint(textId) || Hint.Length > 0)
            {
                return;
            }

            app.Save.MarkHintSeen(textId);
            hintText.text = ui.Strings.Get(textId);
            hintTimer = StartCoroutine(HideHintLater());
        }

        IEnumerator HideHintLater()
        {
            yield return new WaitForSeconds(HintSeconds);
            hintTimer = null;
            HideHint();
            RefreshHighlights();
        }

        void HideHint()
        {
            if (hintTimer != null)
            {
                StopCoroutine(hintTimer);
                hintTimer = null;
            }

            hintText.text = "";
            hintMove = null;
        }

        void BuildUi()
        {
            // 透明底板接住盒子以外的点击。
            var blank = gameObject.AddComponent<Image>();
            blank.color = Color.clear;

            var skin = ui.Skin;
            HomeButton = UiKit.AddTopBar(transform, ui, ui.TitleFont, 20, app.GoHome, out title);

            // 右侧要放余额和两个按钮，关卡号靠左，数字变长也不会相碰。
            var topLeft = new Vector2(0f, 1f);
            title.alignment = TextAnchor.MiddleLeft;
            UiKit.Place(title.rectTransform, topLeft, new Vector2(70f, -8f), new Vector2(120f, 44f));
            introText = UiKit.AddText(transform, "Intro", ui.BodyFont, 13, UiColors.TextPrimary);
            introText.alignment = TextAnchor.MiddleLeft;
            UiKit.Place(introText.rectTransform, topLeft, new Vector2(70f, -52f), new Vector2(240f, 16f));

            var topRight = Vector2.one;
            var iconSize = new Vector2(44f, 44f);
            SettingsButton = UiKit.AddIconButton(transform, "Settings", ui, skin.iconSettings, app.OpenSettings);
            UiKit.Place((RectTransform)SettingsButton.transform, topRight, new Vector2(-16f, -8f), iconSize);
            RetryButton = UiKit.AddIconButton(transform, "Retry", ui, skin.iconRestart, Retry);
            UiKit.Place((RectTransform)RetryButton.transform, topRight, new Vector2(-68f, -8f), iconSize);
            Coins = CoinBadge.Create(transform, ui, topRight, new Vector2(-120f, -13f), () => app.OpenShop("level"));

            hintText = UiKit.AddText(transform, "Hint", ui.BodyFont, 15, UiColors.TextPrimary);
            UiKit.Place(hintText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(358f, 44f));

            var patterns = catalog.LoadShades().ToDictionary(shade => shade.ShadeId, shade => shade.PatternId);
            board = BoardView.Create(transform, skin, patterns, TapBox);
            BuildTools();
            spendText = UiKit.AddText(transform, "Spend", ui.TitleFont, 15, UiColors.TextPrimary);
            BuildConfirm();
            Result = ResultPanel.Create(transform, ui);
            Unlock = UnlockPanel.Create(transform, ui);
        }

        void BuildTools()
        {
            tools = UiKit.AddRect(transform, "Tools");
            UiKit.Place(tools, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(240f, 78f));
            undoButton = AddTool(tools, "Undo", ui.Skin.iconUndo, -58f, "tool.undo", UseUndo, out undoPrice, out undoCoin);
            hintButton = AddTool(tools, "Hint", ui.Skin.iconHint, 58f, "tool.hint", UseHint, out hintPrice, out hintCoin);
        }

        PressButton AddTool(Transform parent, string name, Sprite icon, float x, string labelId, UnityEngine.Events.UnityAction onClick, out Text price, out Image coin)
        {
            var button = PressButton.Create(parent, name);
            UiKit.Place((RectTransform)button.transform, new Vector2(0.5f, 0.5f), new Vector2(x, 8f), new Vector2(72f, 56f));
            button.AddFace(ui.Skin, UiColors.Panel, 16f, true);
            UiKit.Place(UiKit.AddImage(button.Body, "Icon", UiColors.TextPrimary, icon).rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(24f, 24f));
            var caption = UiKit.AddText(button.Body, "Caption", ui.BodyFont, 11, UiColors.TextPrimary);
            caption.text = ui.Strings.Get(labelId);
            UiKit.Place(caption.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(68f, 16f));
            price = UiKit.AddText(parent, name + " Price", ui.BodyFont, 12, UiColors.TextMuted);
            UiKit.Place(price.rectTransform, new Vector2(0.5f, 0f), new Vector2(x, 0f), new Vector2(80f, 16f));
            coin = UiKit.AddImage(price.transform, "Coin", Color.white, ui.Skin.iconCoin);
            UiKit.Place(coin.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(13f, 13f));
            UiKit.Connect(button, ui, onClick);
            return button;
        }

        void BuildConfirm()
        {
            var veil = UiKit.AddImage(transform, "Confirm", UiColors.Veil, null, true);
            UiKit.Stretch(veil.rectTransform, -200f);
            confirm = veil.gameObject;
            var card = UiKit.AddRect(veil.transform, "Card");
            UiKit.Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 224f));
            UiKit.AddPanel(card, "Panel", ui.Skin, UiColors.Panel, 24f);
            confirmText = UiKit.AddText(card, "Text", ui.BodyFont, 16, UiColors.TextPrimary);
            UiKit.Place(confirmText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(260f, 56f));
            confirmButton = UiKit.AddButton(card, "Confirm", ui, ButtonStyle.Primary, "", Retry, out var confirmLabel);
            confirmLabel.text = ui.Strings.Get("confirm.retry");
            UiKit.Place((RectTransform)confirmButton.transform, new Vector2(0.5f, 0f), new Vector2(0f, 76f), new Vector2(236f, 50f));
            cancelButton = UiKit.AddButton(card, "Cancel", ui, ButtonStyle.Secondary, "", HideConfirm, out var cancelLabel);
            cancelLabel.text = ui.Strings.Get("confirm.keep");
            UiKit.Place((RectTransform)cancelButton.transform, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(236f, 50f));
            confirm.SetActive(false);
        }

        MatchSession RestoreMatch(int levelId)
        {
            var match = app.Save.ActiveMatch;
            if (match == null || match.LevelId != levelId)
            {
                return null;
            }

            try
            {
                var boardState = new BoardState(Level.Capacity, match.Boxes, match.Hidden);
                var moves = match.History.Select(step => new Move(step.From, step.To, step.K)).ToArray();
                var undos = match.Undo.Select(saved => new BoardState(Level.Capacity, saved.Boxes, saved.Hidden)).ToArray();
                var restored = new MatchSession(boardState, moves, undos, match.ExtraBoxes);
                if (restored.Outcome != BoardOutcome.Won)
                {
                    return restored;
                }

                app.Save.ClearActiveMatch();
                return null;
            }
            catch (System.Exception)
            {
                app.Save.ClearActiveMatch();
                return null;
            }
        }

        void RestoreHintHighlight()
        {
            var match = app.Save.ActiveMatch;
            if (match == null || match.LevelId != Level.LevelId || match.HintFrom < 0)
            {
                return;
            }

            paidHint = new Move(match.HintFrom, match.HintTo, 1);
            hintMove = paidHint;
        }

        ActiveMatch CaptureMatch()
        {
            return new ActiveMatch
            {
                LevelId = Level.LevelId,
                ExtraBoxes = Session.ExtraBoxes,
                Boxes = Enumerable.Range(0, Session.Board.BoxCount).Select(i => Session.Board.GetBox(i).ToArray()).ToArray(),
                Hidden = Session.Board.GetHiddenMask(),
                History = Session.History.Select(move => new MatchStep { From = move.From, To = move.To, K = move.Count }).ToArray(),
                Undo = Session.UndoStates.Select(state => new MatchBoard
                {
                    Boxes = Enumerable.Range(0, state.BoxCount).Select(i => state.GetBox(i).ToArray()).ToArray(),
                    Hidden = state.GetHiddenMask()
                }).ToArray(),
                HintFrom = paidHint?.From ?? -1,
                HintTo = paidHint?.To ?? -1
            };
        }

        void RefreshTools()
        {
            if (tools == null || Level == null)
            {
                return;
            }

            var playing = Session != null && Session.Outcome == BoardOutcome.Playing && !Result.IsVisible;
            var showUndo = Level.LevelId >= app.Save.Economy.Tools.UndoLevel;
            var showHint = Level.LevelId >= app.Save.Economy.Tools.HintLevel;
            tools.gameObject.SetActive(showUndo);
            undoButton.gameObject.SetActive(showUndo);
            undoPrice.gameObject.SetActive(showUndo);
            hintButton.gameObject.SetActive(showHint);
            hintPrice.gameObject.SetActive(showHint);
            undoButton.interactable = playing && Session.CanUndo && !IsInputLocked;
            hintButton.interactable = playing && !hintBusy && !IsInputLocked;
            ShowPrice(UndoTool, undoPrice, undoCoin, -58f);
            ShowPrice(HintTool, hintPrice, hintCoin, 58f);
        }

        /// <summary>免费时写 Free，否则是金币图标加价格，整组对准按钮中线。</summary>
        void ShowPrice(string toolId, Text text, Image coin, float x)
        {
            var price = app.Save.GetToolPrice(toolId, 0);
            text.text = price == 0 ? ui.Strings.Get("tool.free") : ui.Strings.Get("tool.price", price);
            coin.enabled = price > 0;
            text.rectTransform.anchoredPosition = new Vector2(price > 0 ? x + 8f : x, 0f);
            coin.rectTransform.anchoredPosition = new Vector2(-text.preferredWidth / 2f - 9f, 0f);
        }

        void UseUndo()
        {
            if (IsInputLocked || Session == null || !Session.CanUndo)
            {
                return;
            }

            if (!PayFor(UndoTool, 0, CaptureAfterUndo))
            {
                return;
            }

            var undone = Session.History[Session.History.Count - 1];
            Session.Undo();
            HideHint();
            paidHint = null;
            combo.Reset();
            Result.Hide();
            IsInputLocked = true;
            board.ShowUndo(Session.Board, Settings.colorBlindAssistEnabled, undone, Settings.fastMoveEnabled, () =>
            {
                IsInputLocked = false;
                RefreshTools();
            });
            Feedback.Undo();
            RefreshHighlights();
            RefreshTools();
            Coins.RollTo(app.Save.Balance);
        }

        ActiveMatch CaptureAfterUndo()
        {
            // 先在副本上算出撤回后的盘面，收费成功再真正撤回。
            var moves = Session.History.Take(Session.History.Count - 1).ToArray();
            var undos = Session.UndoStates.Take(Session.UndoStates.Count - 1).ToArray();
            var boardState = Session.UndoStates[Session.UndoStates.Count - 1];
            while (boardState.BoxCount < Session.Board.BoxCount)
            {
                boardState = boardState.WithExtraBox();
            }

            return new ActiveMatch
            {
                LevelId = Level.LevelId,
                ExtraBoxes = Session.ExtraBoxes,
                Boxes = Enumerable.Range(0, boardState.BoxCount).Select(i => boardState.GetBox(i).ToArray()).ToArray(),
                Hidden = boardState.GetHiddenMask(),
                History = moves.Select(move => new MatchStep { From = move.From, To = move.To, K = move.Count }).ToArray(),
                Undo = undos.Select(state => new MatchBoard
                {
                    Boxes = Enumerable.Range(0, state.BoxCount).Select(i => state.GetBox(i).ToArray()).ToArray(),
                    Hidden = state.GetHiddenMask()
                }).ToArray(),
                HintFrom = -1,
                HintTo = -1
            };
        }

        void UseHint()
        {
            if (IsInputLocked || hintBusy || Session == null || Session.Outcome != BoardOutcome.Playing)
            {
                return;
            }

            if (paidHint != null)
            {
                Play(Session.TapBlank());
                HideHint();
                hintMove = paidHint;
                RefreshHighlights();
                return;
            }

            StartCoroutine(SolveHint(++solveGeneration));
        }

        IEnumerator SolveHint(int generation)
        {
            hintBusy = true;
            RefreshTools();
            var boardState = Session.Board;
            SolveResult result = null;
            yield return Solve(boardState, found => result = found);

            // 无解时接着看加空盒能不能救，弹层一次给全，按钮不会中途变动。
            var offerExtra = false;
            if (result?.Status == SolveStatus.Unsolvable && CanOfferExtraBox())
            {
                yield return Solve(boardState.WithExtraBox(), found => offerExtra = found?.Status == SolveStatus.Solved);
            }

            hintBusy = false;
            // 求解期间盘面变了，这个答案就作废，也不收费。
            if (generation != solveGeneration || Session == null || Session.Board != boardState)
            {
                RefreshTools();
                yield break;
            }

            if (result?.Status == SolveStatus.Solved && result.Moves.Count > 0)
            {
                var move = result.Moves[0];
                paidHint = move;
                if (!PayFor(HintTool, 0, CaptureMatch))
                {
                    paidHint = null;
                    RefreshTools();
                    yield break;
                }

                Play(Session.TapBlank());
                HideHint();
                hintMove = move;
                RefreshHighlights();
                Coins.RollTo(app.Save.Balance);
            }
            else if (result?.Status == SolveStatus.Unsolvable && !IsInputLocked)
            {
                Play(Session.TapBlank());
                extraBoxOffered = offerExtra;
                ShowStuck(extraBoxOffered);
            }
            else
            {
                ShowNotice(ui.Strings.Get("hint.later"));
            }

            RefreshTools();
        }

        /// <summary>在后台线程求解。出错时交回 null，按没有结论处理。</summary>
        static IEnumerator Solve(BoardState boardState, System.Action<SolveResult> onDone)
        {
            var task = Task.Run(() => LevelSolver.FindAny(boardState, SolverBudget.Default));
            while (!task.IsCompleted)
            {
                yield return null;
            }

            if (task.IsFaulted)
            {
                Debug.LogException(task.Exception);
            }

            onDone(task.IsFaulted ? null : task.Result);
        }

        bool PayFor(string toolId, int extraBoxes, System.Func<ActiveMatch> capture)
        {
            var price = app.Save.GetToolPrice(toolId, extraBoxes);
            if (price > app.Save.Balance)
            {
                app.OpenShop(toolId);
                return false;
            }

            if (!app.Save.TryUseTool(toolId, extraBoxes, capture()))
            {
                ShowNotice(ui.Strings.Get("common.saveFailed"));
                return false;
            }

            app.Analytics.Track(AnalyticsEvents.ToolUsed, ("tool", toolId), ("level", Level.LevelId), ("free", price == 0));
            if (price > 0)
            {
                app.Analytics.Track(AnalyticsEvents.CoinsSpent, ("purpose", toolId), ("amount", price));
            }

            matchSaved = true;
            ShowSpend(toolId, price);
            return true;
        }

        /// <summary>道具按钮旁浮出扣掉的金币；加空盒没有常驻按钮，从余额下方浮出。</summary>
        void ShowSpend(string toolId, long price)
        {
            if (price == 0)
            {
                return;
            }

            var corner = toolId == ExtraBoxTool ? Vector2.one : new Vector2(0.5f, 0f);
            var start = toolId == ExtraBoxTool ? new Vector2(-124f, -70f) : new Vector2(toolId == UndoTool ? -122f : 122f, 48f);
            UiKit.Place(spendText.rectTransform, corner, start, new Vector2(60f, 20f));
            spendText.text = ui.Strings.Get("tool.spend", price);
            if (spending != null)
            {
                StopCoroutine(spending);
            }

            spending = StartCoroutine(FloatSpend(start));
        }

        IEnumerator FloatSpend(Vector2 start)
        {
            yield return Motion.Run(0f, MotionSpec.SpendFloatSeconds, t =>
            {
                spendText.rectTransform.anchoredPosition = start + Vector2.up * (MotionSpec.SpendFloatDistance * Motion.EaseOut(t));
                var color = UiColors.TextPrimary;
                color.a = Mathf.Clamp01(2f - 2f * t);
                spendText.color = color;
            });
            spendText.text = "";
            spending = null;
        }

        bool CanOfferExtraBox()
        {
            return Level.LevelId >= app.Save.Economy.Tools.ExtraBoxLevel && Session.ExtraBoxes < MaxExtraBoxes;
        }

        IEnumerator SolveExtraBox(int generation)
        {
            SolveResult result = null;
            yield return Solve(Session.Board.WithExtraBox(), found => result = found);
            if (generation != solveGeneration || Session == null || Session.Outcome != BoardOutcome.Lost || !Result.IsVisible)
            {
                yield break;
            }

            extraBoxOffered = result?.Status == SolveStatus.Solved;
            ShowLost(extraBoxOffered, extraBoxOffered);
        }

        /// <param name="showExtra">是否显示加空盒。还在求解时也显示，但不能点。</param>
        internal void ShowLost(bool showExtra, bool ready)
        {
            var strings = ui.Strings;
            var home = strings.Get("common.home");
            var retry = strings.Get("result.retry");
            if (showExtra)
            {
                ShowWithExtraBox(strings.Get("result.lost"), title.text, retry, Retry, home, app.GoHome, ready, null);
            }
            else
            {
                Result.Show(strings.Get("result.lost"), title.text, default, retry, Retry, home, app.GoHome);
            }
        }

        /// <summary>还能走但已经解不开。不收费，给出加空盒、撤回和重开，点空白处可以接着自己走。</summary>
        internal void ShowStuck(bool offerExtraBox)
        {
            var strings = ui.Strings;
            var heading = strings.Get("result.stuck");
            var note = strings.Get("result.stuckNote");
            var retry = strings.Get("result.retry");
            var price = app.Save.GetToolPrice(UndoTool, 0);
            var undo = price == 0 ? strings.Get("result.undoFree") : strings.Get("result.undo", price);
            if (offerExtraBox)
            {
                ShowWithExtraBox(heading, note, undo, UseUndo, retry, Retry, true, CloseStuck);
            }
            else
            {
                Result.Show(heading, note, default, undo, UseUndo, retry, Retry, dismiss: CloseStuck);
            }
        }

        void CloseStuck()
        {
            Result.Hide();
            RefreshTools();
        }

        void ShowWithExtraBox(string heading, string subtitle, string second, System.Action onSecond, string third, System.Action onThird,
            bool ready, System.Action dismiss)
        {
            var price = app.Save.GetToolPrice(ExtraBoxTool, Session.ExtraBoxes);
            var label = ui.Strings.Get(price == 0 ? "result.addBoxFree" : "result.addBox");
            Result.Show(heading, subtitle, default, label, BuyExtraBox, second, onSecond, third, onThird,
                price, ui.Strings.Get("result.addBoxNote"), ready, dismiss);
        }

        void BuyExtraBox()
        {
            if (Session.Outcome == BoardOutcome.Won || !extraBoxOffered)
            {
                return;
            }

            var before = Session.ExtraBoxes;
            if (app.Save.GetToolPrice(ExtraBoxTool, before) > app.Save.Balance)
            {
                app.OpenShop(ExtraBoxTool);
                return;
            }

            if (!Session.AddEmptyBox())
            {
                return;
            }

            if (!PayFor(ExtraBoxTool, before, CaptureMatch))
            {
                // 没存成则把刚加上的空盒撤掉，弹层留在原处。
                Session = RestoreBoxesWithoutLastExtra();
                return;
            }

            Result.Hide();
            extraBoxOffered = false;
            IsInputLocked = true;
            board.ShowExtraBox(Session.Board, Settings.colorBlindAssistEnabled, () =>
            {
                IsInputLocked = false;
                Feedback.AddBox();
                RefreshTools();
            });
            RefreshHighlights();
            RefreshTools();
            Coins.RollTo(app.Save.Balance);
        }

        MatchSession RestoreBoxesWithoutLastExtra()
        {
            var boxes = Enumerable.Range(0, Session.Board.BoxCount - 1).Select(i => Session.Board.GetBox(i).ToArray()).ToArray();
            var hidden = Session.Board.GetHiddenMask().Where(slot => slot / Level.Capacity < boxes.Length).ToArray();
            var boardState = new BoardState(Level.Capacity, boxes, hidden);
            return new MatchSession(boardState, Session.History, Session.UndoStates, Session.ExtraBoxes - 1);
        }

        internal void ShowConfirm()
        {
            Result.Hide();
            confirmText.text = ui.Strings.Get("confirm.extraBox");
            confirm.SetActive(true);
            confirm.transform.SetAsLastSibling();
        }

        void HideConfirm()
        {
            if (confirm == null || !confirm.activeSelf)
            {
                return;
            }

            confirm.SetActive(false);
            if (Session != null && Session.Outcome == BoardOutcome.Lost)
            {
                ShowResult();
            }

            RefreshTools();
        }

        /// <summary>一句短提示。弹层开着时写在弹层里，否则和教学提示同一位置，几秒后消失。</summary>
        internal void ShowNotice(string text)
        {
            if (Result.IsVisible)
            {
                Result.ShowNotice(text);
                return;
            }

            HideHint();
            RefreshHighlights();
            hintText.text = text;
            hintTimer = StartCoroutine(HideHintLater());
        }
    }
}
