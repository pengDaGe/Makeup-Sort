using System;
using System.Collections.Generic;

namespace MakeupSort.Core
{
    /// <summary>
    /// 一局对局：当前盘面、选中盒和步历史。点选顺序对应技术文档第 4.2 节。
    /// 每次点选都立即结算。动画期间的输入锁由表现层负责，不进入这里。
    /// </summary>
    public sealed class MatchSession
    {
        const int NoSelection = -1;

        readonly List<Move> history = new List<Move>();
        int selectedBox = NoSelection;

        public MatchSession(BoardState start)
        {
            Board = start ?? throw new ArgumentNullException(nameof(start));
            Outcome = SortRules.GetOutcome(start);
        }

        public BoardState Board { get; private set; }

        public BoardOutcome Outcome { get; private set; }

        /// <summary>当前选中的盒号，没有选中时为 null。</summary>
        public int? SelectedBox => selectedBox == NoSelection ? (int?)null : selectedBox;

        /// <summary>已经生效的移动。第一版只记录，不提供撤回。</summary>
        public IReadOnlyList<Move> History => history.AsReadOnly();

        /// <summary>点选一只盒子。</summary>
        public TapResult TapBox(int box)
        {
            if (!Board.Contains(box))
            {
                throw new ArgumentOutOfRangeException(nameof(box), box, "盒号不在当前盘面内。");
            }

            if (Outcome != BoardOutcome.Playing)
            {
                return TapResult.Ignored(Outcome);
            }

            if (selectedBox == NoSelection)
            {
                return TrySelect(box);
            }

            return selectedBox == box ? Deselect() : MoveSelectedTo(box);
        }

        /// <summary>点空白：有选中时取消选中，不消耗步数。</summary>
        public TapResult TapBlank()
        {
            return selectedBox == NoSelection ? TapResult.Ignored(Outcome) : Deselect();
        }

        TapResult TrySelect(int box)
        {
            var items = Board.RawBox(box);
            if (items.Length == 0 || SortRules.IsBoxComplete(items, Board.Capacity))
            {
                return TapResult.Ignored(Outcome);
            }

            selectedBox = box;
            return TapResult.Selected(box, SelectedCount(box), Outcome);
        }

        TapResult Deselect()
        {
            var box = selectedBox;
            selectedBox = NoSelection;
            return TapResult.Deselected(box, SelectedCount(box), Outcome);
        }

        TapResult MoveSelectedTo(int target)
        {
            var source = selectedBox;
            selectedBox = NoSelection;

            if (!SortRules.TryApplyMove(Board, source, target, out var next, out var movedCount))
            {
                return TapResult.Rejected(source, target, SelectedCount(source), Outcome);
            }

            var move = new Move(source, target, movedCount);
            Board = next;
            history.Add(move);
            var completedBox = SortRules.IsBoxComplete(next.RawBox(target), next.Capacity);
            Outcome = SortRules.GetOutcome(next);
            return TapResult.Moved(move, completedBox, Outcome);
        }

        int SelectedCount(int box) => SortRules.GetTopRun(Board.RawBox(box)).Length;
    }
}
