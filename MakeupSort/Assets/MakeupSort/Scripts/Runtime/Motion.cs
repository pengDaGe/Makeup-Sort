using System;
using System.Collections;
using UnityEngine;

namespace MakeupSort.Runtime
{
    /// <summary>
    /// 动效时长和幅度，单位是秒和 pt。取自 Design.md 第 10、11 节的建议值，试玩后可调整。
    /// 标注“锁定”的值来自产品文档，不能改出区间。
    /// </summary>
    static class MotionSpec
    {
        public const float LiftDistance = 16f;
        public const float LiftScale = 1.1f; // 锁定
        public const float LiftSeconds = 0.12f;
        public const float LiftFollowDelay = 0.03f;

        public const float MoveSeconds = 0.24f; // 锁定：整叠落完要在 0.2 到 0.3 秒之间
        public const float MoveStagger = 0.025f;
        public const float FastMoveSeconds = 0.15f;
        public const float FastMoveStagger = 0.015f;
        public const float ArcHeightRatio = 0.25f;
        public const float MinArcHeight = 36f;
        public const float BounceDistance = 4f;
        public const float BounceSeconds = 0.08f;

        public const float RejectSeconds = 0.2f; // 锁定
        public const float RejectDistance = 6f;
        public const int RejectSwings = 3;

        public const float BoxSlideSeconds = 0.3f;
        public const float BoxSlideDistance = 420f;
        public const float SpendFloatSeconds = 0.7f;
        public const float SpendFloatDistance = 22f;

        // 提示演示：比真实移动慢，看得清从哪盒去哪盒。
        public const float DemoStartDelay = 0.2f;
        public const float DemoLiftSeconds = 0.2f;
        public const float DemoFlySeconds = 0.5f;
        public const float DemoStagger = 0.06f;
        public const float DemoHoldSeconds = 0.35f;
        public const float DemoFadeSeconds = 0.2f;
        public const float DemoPauseSeconds = 0.3f;

        public const float BoxGlowSeconds = 0.35f;
        public const float WinSeconds = 0.9f;
        public const float WinSweepSeconds = 0.5f;
        public const float WinSweepStagger = 0.03f;

        public const float ShowcaseSeconds = 0.35f;
        public const float ShowcaseScale = 0.12f;
        public const float LockedShakeSeconds = 0.25f;
        public const float LockedShakeDistance = 3f;

        public const float PopupOpenSeconds = 0.28f;
        public const float PopupCloseSeconds = 0.18f;
        public const float PopupStartScale = 0.8f;
        public const float PageFadeSeconds = 0.15f;
        public const float CoinRollSeconds = 0.5f; // 锁定：不超过 0.6 秒
        public const float GuideTurnSeconds = 0.25f; // 锁定：不超过 0.3 秒
    }

    static class Motion
    {
        /// <summary>先等 delay 秒，再在 seconds 秒内把 0 到 1 的进度交给 step。最后一次必为 1。</summary>
        public static IEnumerator Run(float delay, float seconds, Action<float> step)
        {
            for (var elapsed = 0f; elapsed < delay + seconds; elapsed += Time.deltaTime)
            {
                if (elapsed >= delay)
                {
                    step((elapsed - delay) / seconds);
                }

                yield return null;
            }

            step(1f);
        }

        public static float EaseOut(float t) => 1f - (1f - t) * (1f - t);

        /// <summary>略微冲过终点再回来。</summary>
        public static float EaseOutBack(float t)
        {
            const float overshoot = 1.7f;
            var u = t - 1f;
            return 1f + u * u * ((overshoot + 1f) * u + overshoot);
        }

        /// <summary>数字滚动，t 为 1 时必为终值。</summary>
        public static long Roll(long from, long to, float t) => t >= 1f ? to : from + (long)((to - from) * (double)EaseOut(t));

        public static float EaseInOut(float t) => t * t * (3f - 2f * t);

        /// <summary>二次贝塞尔弧线。控制点在两端连线上方。</summary>
        public static Vector2 Arc(Vector2 from, Vector2 to, float t)
        {
            var height = Mathf.Max(MotionSpec.MinArcHeight, Mathf.Abs(to.x - from.x) * MotionSpec.ArcHeightRatio);
            var control = new Vector2((from.x + to.x) / 2f, Mathf.Max(from.y, to.y) + 2f * height);
            return (1f - t) * (1f - t) * from + 2f * t * (1f - t) * control + t * t * to;
        }
    }
}
