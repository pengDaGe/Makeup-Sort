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
    /// 关卡页灰盒。点击交给 MatchSession 结算，再按结算后的盘面整体重画。
    /// 移动没有动画，所以这里没有输入锁。
    /// </summary>
    public sealed class LevelPage : MonoBehaviour, IPointerClickHandler
    {
        const int MaxBoxCount = 10;
        const int MaxSingleRowBoxes = 4;
        const float BoardWidth = 358f;
        const float MaxBoxWidth = 72f;
        const float ColumnGap = 10f;
        const float RowGap = 40f;
        const float HintSeconds = 3f;

        [SerializeField] LevelCatalog catalog;
        [SerializeField, Range(1, LevelCurve.LevelCount)] int startLevelId = 1;

        readonly List<BoxView> boxes = new List<BoxView>();

        // 只在本次运行内记住。跨启动保存在里程碑 7 的存档里接上。
        readonly HashSet<int> seenHints = new HashSet<int>();

        Dictionary<int, ShadeStyle> styles;
        Text title;
        Text hintText;
        Move? hintMove;
        Coroutine hintTimer;

        public LevelData Level { get; private set; }

        public MatchSession Session { get; private set; }

        /// <summary>本关使用的盒子，下标与盘面盒号一致。</summary>
        public IReadOnlyList<BoxView> Boxes => boxes.Take(Session.Board.BoxCount).ToArray();

        public ResultPanel Result { get; private set; }

        public Button RetryButton { get; private set; }

        /// <summary>正在显示的教学提示，没有时为空字符串。</summary>
        public string Hint => hintText.text;

        void Awake()
        {
            styles = catalog.LoadShades().ToDictionary(shade => shade.ShadeId, shade => new ShadeStyle(shade));
            BuildUi();
            LoadLevel(startLevelId);
        }

        /// <summary>从随包 JSON 载入一关。重开也走这里，因此总是同一盘。</summary>
        public void LoadLevel(int levelId)
        {
            Level = catalog.LoadLevel(levelId);
            Session = new MatchSession(Level.CreateBoard());
            title.text = $"Level {levelId}";
            Result.Hide();
            HideHint();
            LayOutBoxes(Session.Board.BoxCount);
            ShowHintIfNew();
            Refresh();
        }

        public void Retry() => LoadLevel(Level.LevelId);

        /// <summary>点到盒子以外的空白处。</summary>
        public void OnPointerClick(PointerEventData eventData) => Handle(Session.TapBlank());

        void Handle(TapResult tap)
        {
            if (tap.Kind == TapKind.Ignored)
            {
                return;
            }

            // 玩家一动手，就由选中和可放入高亮接管。提示文字仍按时间消失。
            hintMove = null;
            if (tap.Kind == TapKind.Moved)
            {
                ShowHintIfNew();
            }

            Refresh();
            if (tap.Outcome == BoardOutcome.Won)
            {
                ShowWin();
            }
            else if (tap.Outcome == BoardOutcome.Lost)
            {
                Result.Show("No More Moves", $"Level {Level.LevelId}", "Retry", Retry);
            }
        }

        void ShowWin()
        {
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

        void Refresh()
        {
            var board = Session.Board;
            var source = Session.SelectedBox ?? hintMove?.From;
            var targets = Session.SelectedBox is int selected
                ? SortRules.ListLegalMoves(board).Where(m => m.From == selected).Select(m => m.To).ToArray()
                : hintMove is Move hinted ? new[] { hinted.To } : new int[0];

            for (var i = 0; i < board.BoxCount; i++)
            {
                var box = board.GetBox(i);
                var highlight = i == source ? BoxHighlight.Selected
                    : targets.Contains(i) ? BoxHighlight.Target
                    : SortRules.IsBoxComplete(box, board.Capacity) ? BoxHighlight.Completed
                    : BoxHighlight.None;
                var raised = i == Session.SelectedBox ? SortRules.GetTopRun(box).Length : 0;
                boxes[i].Show(box, raised, highlight, shadeId => styles[shadeId]);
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
            Refresh();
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
            title = UiKit.AddText(transform, "Level Title", 20, UiColors.TextPrimary);
            UiKit.Place(title.rectTransform, top, new Vector2(0f, -8f), new Vector2(160f, 44f));

            var topRight = new Vector2(1f, 1f);
            RetryButton = UiKit.AddButton(transform, "Retry", UiColors.PanelStroke, UiColors.TextPrimary, Retry, out var retryLabel);
            retryLabel.text = "Retry";
            UiKit.Place((RectTransform)RetryButton.transform, topRight, new Vector2(-16f, -8f), new Vector2(76f, 44f));

            hintText = UiKit.AddText(transform, "Hint", 15, UiColors.TextPrimary);
            UiKit.Place(hintText.rectTransform, top, new Vector2(0f, -64f), new Vector2(BoardWidth, 44f));

            for (var i = 0; i < MaxBoxCount; i++)
            {
                var index = i;
                boxes.Add(BoxView.Create(transform, index, () => Handle(Session.TapBox(index))));
            }

            Result = ResultPanel.Create(transform);
        }

        /// <summary>4 盒以内排一行，更多时排两行，上行多放一盒。</summary>
        void LayOutBoxes(int count)
        {
            var columns = count <= MaxSingleRowBoxes ? count : (count + 1) / 2;
            var rows = count <= columns ? 1 : 2;
            var width = Mathf.Min(MaxBoxWidth, (BoardWidth - (columns - 1) * ColumnGap) / columns);
            for (var i = 0; i < boxes.Count; i++)
            {
                boxes[i].gameObject.SetActive(i < count);
                if (i >= count)
                {
                    continue;
                }

                var row = i / columns;
                var inRow = row == 0 ? columns : count - columns;
                var x = (i % columns - (inRow - 1) / 2f) * (width + ColumnGap);
                var y = ((rows - 1) / 2f - row) * (BoxView.Height + RowGap);
                UiKit.Place((RectTransform)boxes[i].transform, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(width, BoxView.Height));
            }
        }
    }
}
