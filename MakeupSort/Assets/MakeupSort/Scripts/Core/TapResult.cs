namespace MakeupSort.Core
{
    public enum TapKind
    {
        /// <summary>这次点选没有效果，例如没有选中时点空盒、完成盒或空白，或对局已结束。</summary>
        Ignored,

        Selected,

        Deselected,

        /// <summary>移动已结算，盘面已是移动后的结果。</summary>
        Moved,

        /// <summary>目标非法。盘面不变，选中叠回到源盒。</summary>
        Rejected
    }

    /// <summary>
    /// 一次点选的结算结果，供表现层播放。表现层不需要再判断规则。
    /// </summary>
    public readonly struct TapResult
    {
        TapResult(TapKind kind, int sourceBox, int targetBox, int itemCount, bool completedBox, BoardOutcome outcome)
        {
            Kind = kind;
            SourceBox = sourceBox;
            TargetBox = targetBox;
            ItemCount = itemCount;
            CompletedBox = completedBox;
            Outcome = outcome;
        }

        public TapKind Kind { get; }

        /// <summary>选中叠所在的盒号。Ignored 时为 -1。</summary>
        public int SourceBox { get; }

        /// <summary>目标盒号。只在 Moved 和 Rejected 时有效，其余为 -1。</summary>
        public int TargetBox { get; }

        /// <summary>Moved 时为实际放入件数；Selected、Deselected、Rejected 时为选中叠的件数。</summary>
        public int ItemCount { get; }

        /// <summary>这次移动是否让目标盒变成完成盒。</summary>
        public bool CompletedBox { get; }

        /// <summary>这次点选结算后的对局结果。</summary>
        public BoardOutcome Outcome { get; }

        internal static TapResult Ignored(BoardOutcome outcome) =>
            new TapResult(TapKind.Ignored, -1, -1, 0, false, outcome);

        internal static TapResult Selected(int box, int itemCount, BoardOutcome outcome) =>
            new TapResult(TapKind.Selected, box, -1, itemCount, false, outcome);

        internal static TapResult Deselected(int box, int itemCount, BoardOutcome outcome) =>
            new TapResult(TapKind.Deselected, box, -1, itemCount, false, outcome);

        internal static TapResult Moved(Move move, bool completedBox, BoardOutcome outcome) =>
            new TapResult(TapKind.Moved, move.From, move.To, move.Count, completedBox, outcome);

        internal static TapResult Rejected(int from, int to, int itemCount, BoardOutcome outcome) =>
            new TapResult(TapKind.Rejected, from, to, itemCount, false, outcome);
    }
}
