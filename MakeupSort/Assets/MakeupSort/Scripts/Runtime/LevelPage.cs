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
    public sealed class LevelPage : MonoBehaviour, IPointerClickHandler
    {
        const float HintSeconds = 3f;

        [SerializeField] LevelCatalog catalog;
        [SerializeField] GameSkin skin;
        [SerializeField, Range(1, LevelCurve.LevelCount)] int startLevelId = 1;
        [SerializeField] PlaySettings settings = new PlaySettings();

        readonly ComboPitch combo = new ComboPitch();

        // 只在本次运行内记住。跨启动保存在里程碑 7 的存档里接上。
        readonly HashSet<int> seenHints = new HashSet<int>();

        BoardView board;
        Text title;
        Text hintText;
        Move? hintMove;

        // 口红正飞向的盒子。落定之前不提前亮出它的完成外观。
        int? landingBox;
        Coroutine hintTimer;
        Coroutine winTimer;

        public LevelData Level { get; private set; }

        public MatchSession Session { get; private set; }

        public PlaySettings Settings => settings;

        public GameFeedback Feedback { get; private set; }

        /// <summary>移动或非法反馈正在播放，此时忽略对盘面的点击。</summary>
        public bool IsInputLocked { get; private set; }

        /// <summary>本关使用的盒子，下标与盘面盒号一致。</summary>
        public IReadOnlyList<BoxView> Boxes => board.Boxes;

        public ResultPanel Result { get; private set; }

        public Button RetryButton { get; private set; }

        /// <summary>正在显示的教学提示，没有时为空字符串。</summary>
        public string Hint => hintText.text;

        void Awake()
        {
            BuildUi();
            LoadLevel(startLevelId);
        }

        /// <summary>从随包 JSON 载入一关，并中断正在播放的表现。重开也走这里，因此总是同一盘。</summary>
        public void LoadLevel(int levelId)
        {
            Level = catalog.LoadLevel(levelId);
            Session = new MatchSession(Level.CreateBoard());
            title.text = $"Level {levelId}";
            if (winTimer != null)
            {
                StopCoroutine(winTimer);
                winTimer = null;
            }

            IsInputLocked = false;
            landingBox = null;
            combo.Reset();
            Result.Hide();
            HideHint();
            board.Show(Session.Board);
            ShowHintIfNew();
            RefreshHighlights();
        }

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
                    var pitch = combo.Next(Time.time);
                    board.Move(tap.SourceBox, tap.TargetBox, tap.ItemCount, settings.fastMoveEnabled, last =>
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
                Result.Show("No More Moves", $"Level {Level.LevelId}", "Retry", Retry);
            }
        }

        IEnumerator CelebrateThenShowWin()
        {
            board.Celebrate();
            Feedback.LevelComplete();
            yield return new WaitForSeconds(MotionSpec.WinSeconds);
            winTimer = null;

            var subtitle = $"Level {Level.LevelId}";
            if (Level.LevelId < catalog.LevelCount)
            {
                Result.Show("Level Complete", subtitle, "Next Level", () => LoadLevel(Level.LevelId + 1));
            }
            else
            {
                Result.Show("Level Complete", subtitle, "Retry", Retry);
            }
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
            if (seenHints.Contains(Level.LevelId)
                || !TutorialHints.TryFind(Level, Session.Board, Session.History.Count, out var hint))
            {
                return;
            }

            seenHints.Add(Level.LevelId);
            hintText.text = hint.Text;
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

            var top = new Vector2(0.5f, 1f);
            title = UiKit.AddText(transform, "Level Title", skin.titleFont, 20, UiColors.TextPrimary);
            UiKit.Place(title.rectTransform, top, new Vector2(0f, -8f), new Vector2(160f, 44f));

            var topRight = new Vector2(1f, 1f);
            RetryButton = UiKit.AddButton(transform, "Retry", skin, UiColors.PanelStroke, UiColors.TextPrimary, Retry, out var retryLabel);
            retryLabel.text = "Retry";
            UiKit.Place((RectTransform)RetryButton.transform, topRight, new Vector2(-16f, -8f), new Vector2(76f, 44f));

            hintText = UiKit.AddText(transform, "Hint", skin.bodyFont, 15, UiColors.TextPrimary);
            UiKit.Place(hintText.rectTransform, top, new Vector2(0f, -64f), new Vector2(358f, 44f));

            var patterns = catalog.LoadShades().ToDictionary(shade => shade.ShadeId, shade => shade.PatternId);
            board = BoardView.Create(transform, skin, patterns, TapBox);
            Feedback = GameFeedback.Create(transform, skin, settings);
            Result = ResultPanel.Create(transform, skin);
        }
    }
}
