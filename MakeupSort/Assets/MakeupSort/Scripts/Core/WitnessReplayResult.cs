namespace MakeupSort.Core
{
    public enum WitnessReplayStatus
    {
        /// <summary>每一步都合法、件数一致，且终局完成。</summary>
        Solved,

        /// <summary>某一步在当前盘面不合法。</summary>
        IllegalMove,

        /// <summary>某一步合法，但实际放入件数与见证解不同。</summary>
        CountMismatch,

        /// <summary>全部步骤走完，整关仍未完成。</summary>
        NotSolved
    }

    public readonly struct WitnessReplayResult
    {
        public WitnessReplayResult(WitnessReplayStatus status, int failedStep, BoardState finalState)
        {
            Status = status;
            FailedStep = failedStep;
            FinalState = finalState;
        }

        public WitnessReplayStatus Status { get; }

        /// <summary>出错步骤的下标，从 0 起。没有具体出错步骤时为 -1。</summary>
        public int FailedStep { get; }

        /// <summary>重放停止时的盘面。</summary>
        public BoardState FinalState { get; }

        public bool IsSuccess => Status == WitnessReplayStatus.Solved;
    }
}
