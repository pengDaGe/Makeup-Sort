using System.Collections;
using System.Collections.Generic;
using System.Linq;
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

        readonly ComboPitch combo = new ComboPitch();

        UiContext ui;
        GameApp app;
        LevelCatalog catalog;
        BoardView board;
        Text title;
        Text introText;
        Text hintText;
        Move? hintMove;

        // 口红正飞向的盒子。落定之前不提前亮出它的完成外观。
        int? landingBox;
        Coroutine hintTimer;
        Coroutine winTimer;
        Coroutine introTimer;
        WinReward reward;

        public LevelData Level { get; private set; }

        public MatchSession Session { get; private set; }

        public PlaySettings Settings => ui.Settings;

        public GameFeedback Feedback => ui.Feedback;

        /// <summary>移动或非法反馈正在播放，此时忽略对盘面的点击。</summary>
        public bool IsInputLocked { get; private set; }

        /// <summary>本关使用的盒子，下标与盘面盒号一致。</summary>
        public IReadOnlyList<BoxView> Boxes => board.Boxes;

        public ResultPanel Result { get; private set; }

        public PressButton HomeButton { get; private set; }

        public PressButton RetryButton { get; private set; }

        public PressButton SettingsButton { get; private set; }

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

        /// <summary>从设置页返回：盘面照旧，被打断的动画直接到结果。</summary>
        protected override void OnOpen()
        {
            if (Session == null)
            {
                return;
            }

            Coins.Show(app.Save.Balance);
            ShowBoard();
            introText.text = "";
            if (Hint.Length > 0)
            {
                hintTimer = StartCoroutine(HideHintLater());
            }

            RefreshHighlights();
            if (Session.Outcome != BoardOutcome.Playing && !Result.IsVisible)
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

            CancelMotion();
        }

        /// <summary>从随包 JSON 载入一关，并中断正在播放的表现。重开也走这里，因此总是同一盘。</summary>
        public void LoadLevel(int levelId)
        {
            Level = catalog.LoadLevel(levelId);
            Session = new MatchSession(Level.CreateBoard());
            reward = default;
            Coins.Show(app.Save.Balance);
            app.Save.RememberLevel(levelId, Level.Seed);
            title.text = ui.Strings.Get("level.title", levelId);
            CancelMotion();
            Result.Hide();
            HideHint();
            ShowIntro();
            ShowBoard();
            ShowHintIfNew();
            RefreshHighlights();
        }

        /// <summary>丢掉上一局。从首页进入新的一关之前调用，免得旧盘面和旧弹层闪一下。</summary>
        internal void Discard()
        {
            Session = null;
            HideHint();
            Result.HideNow();
        }

        void CancelMotion()
        {
            if (winTimer != null)
            {
                StopCoroutine(winTimer);
                winTimer = null;
            }

            IsInputLocked = false;
            landingBox = null;
            combo.Reset();
        }

        void ShowBoard() => board.Show(Session.Board, Settings.colorBlindAssistEnabled);

        public void Retry() => LoadLevel(Level.LevelId);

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
                Result.Show(strings.Get("result.lost"), title.text, default, strings.Get("result.retry"), Retry, home, app.GoHome);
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
            if (introTimer != null)
            {
                StopCoroutine(introTimer);
                introTimer = null;
            }

            introText.text = "";
            if (ui.GetDifficultyName(Level.Difficulty) is string difficulty)
            {
                var coins = app.Save.GetPendingReward(Level.LevelId, Level.Difficulty);
                introText.text = coins > 0 ? ui.Strings.Get("level.difficultyReward", difficulty, coins) : difficulty;
                introTimer = StartCoroutine(HideIntroLater());
            }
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
            HomeButton = UiKit.AddTopBar(transform, ui, skin.titleFont, 20, app.GoHome, out title);

            // 右侧要放余额和两个按钮，关卡号靠左，数字变长也不会相碰。
            var topLeft = new Vector2(0f, 1f);
            title.alignment = TextAnchor.MiddleLeft;
            UiKit.Place(title.rectTransform, topLeft, new Vector2(70f, -8f), new Vector2(120f, 44f));
            introText = UiKit.AddText(transform, "Intro", skin.bodyFont, 13, UiColors.TextPrimary);
            introText.alignment = TextAnchor.MiddleLeft;
            UiKit.Place(introText.rectTransform, topLeft, new Vector2(70f, -44f), new Vector2(240f, 18f));

            var topRight = Vector2.one;
            var iconSize = new Vector2(44f, 44f);
            SettingsButton = UiKit.AddIconButton(transform, "Settings", ui, skin.iconSettings, app.OpenSettings);
            UiKit.Place((RectTransform)SettingsButton.transform, topRight, new Vector2(-16f, -8f), iconSize);
            RetryButton = UiKit.AddIconButton(transform, "Retry", ui, skin.iconRestart, Retry);
            UiKit.Place((RectTransform)RetryButton.transform, topRight, new Vector2(-68f, -8f), iconSize);
            Coins = CoinBadge.Create(transform, ui, topRight, new Vector2(-120f, -13f));

            hintText = UiKit.AddText(transform, "Hint", skin.bodyFont, 15, UiColors.TextPrimary);
            UiKit.Place(hintText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(358f, 44f));

            var patterns = catalog.LoadShades().ToDictionary(shade => shade.ShadeId, shade => shade.PatternId);
            board = BoardView.Create(transform, skin, patterns, TapBox);
            Result = ResultPanel.Create(transform, ui);
        }
    }
}
