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
        readonly List<BoardState> undo = new List<BoardState>();
        readonly int openingBoxes;
        int selectedBox = NoSelection;

        public MatchSession(BoardState start)
        {
            Board = start ?? throw new ArgumentNullException(nameof(start));
            openingBoxes = start.BoxCount;
            Outcome = SortRules.GetOutcome(start);
        }

        /// <summary>从存档恢复一局。undoStates 从早到晚，最后一项是当前盘面的上一步。</summary>
        public MatchSession(BoardState board, IReadOnlyList<Move> moves, IReadOnlyList<BoardState> undoStates, int extraBoxes)
        {
            Board = board ?? throw new ArgumentNullException(nameof(board));
            history.AddRange(moves);
            undo.AddRange(undoStates);
            ExtraBoxes = extraBoxes;
            openingBoxes = board.BoxCount - extraBoxes;
            Outcome = SortRules.GetOutcome(board);
        }

        public BoardState Board { get; private set; }

        public BoardOutcome Outcome { get; private set; }

        /// <summary>当前选中的盒号，没有选中时为 null。</summary>
        public int? SelectedBox => selectedBox == NoSelection ? (int?)null : selectedBox;

        /// <summary>已经生效的移动。撤回会去掉最后一步。</summary>
        public IReadOnlyList<Move> History => history.AsReadOnly();

        /// <summary>撤回用的历史盘面，从早到晚。</summary>
        public IReadOnlyList<BoardState> UndoStates => undo.AsReadOnly();

        /// <summary>本局已经加上的空盒数。</summary>
        public int ExtraBoxes { get; private set; }

        public bool CanUndo => Outcome == BoardOutcome.Playing && undo.Count > 0;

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

        /// <summary>回到上一步之前。已加的空盒留在末尾。失败或胜利后不可用。</summary>
        public bool Undo()
        {
            if (!CanUndo)
            {
                return false;
            }

            selectedBox = NoSelection;
            Board = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            history.RemoveAt(history.Count - 1);
            while (Board.BoxCount < openingBoxes + ExtraBoxes)
            {
                Board = Board.WithExtraBox();
            }

            Outcome = SortRules.GetOutcome(Board);
            return true;
        }

        /// <summary>在末尾加一只空盒。失败时回到进行中；还能走但已无解时也可用。原物品和步历史不变。</summary>
        public bool AddEmptyBox()
        {
            if (Outcome == BoardOutcome.Won)
            {
                return false;
            }

            selectedBox = NoSelection;
            Board = Board.WithExtraBox();
            ExtraBoxes++;
            Outcome = SortRules.GetOutcome(Board);
            return Outcome == BoardOutcome.Playing;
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
            undo.Add(Board);
            Board = next;
            history.Add(move);
            var completedBox = SortRules.IsBoxComplete(next.RawBox(target), next.Capacity);
            Outcome = SortRules.GetOutcome(next);
            return TapResult.Moved(move, completedBox, Outcome);
        }

        int SelectedCount(int box) => SortRules.GetTopRun(Board, box).Length;
    }
}
