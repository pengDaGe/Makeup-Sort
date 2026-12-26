using UnityEngine;

namespace MakeupSort.Runtime
{
    /// <summary>
    /// 连续正确放入时逐级升调。停顿、取消、非法操作或重开后回到起点。
    /// </summary>
    public sealed class ComboPitch
    {
        public const float BreakSeconds = 2.5f;

        // 大调音阶，相对起点的半音数。升 7 级后保持最高。
        static readonly int[] Semitones = { 0, 2, 4, 5, 7, 9, 11, 12 };

        int nextStep;
        float lastTime = float.NegativeInfinity;

        /// <summary>记一次正确放入，返回这次落入声的音高倍率。</summary>
        public float Next(float now)
        {
            if (now - lastTime > BreakSeconds)
            {
                nextStep = 0;
            }

            lastTime = now;
            var pitch = Mathf.Pow(2f, Semitones[nextStep] / 12f);
            nextStep = Mathf.Min(nextStep + 1, Semitones.Length - 1);
            return pitch;
        }

        public void Reset() => nextStep = 0;
    }
}
