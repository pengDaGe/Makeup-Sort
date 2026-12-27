using System;
using System.Collections.Generic;

namespace MakeupSort.Runtime
{
    /// <summary>广告位名称，规则见产品文档第 11.9 节。第一版只留名称。</summary>
    public static class AdPlacements
    {
        public const string WinDouble = "rewarded_win_double";
        public const string Hint = "rewarded_hint";
        public const string Continue = "rewarded_continue";
        public const string Daily = "rewarded_daily";
        public const string LevelEnd = "interstitial_level_end";

        public static readonly IReadOnlyList<string> All = new[] { WinDouble, Hint, Continue, Daily, LevelEnd };
    }

    /// <summary>
    /// 广告的预留接口。第一版没有广告 SDK，总开关关闭，三个接口一律返回未启用，界面上也没有入口。
    /// </summary>
    public static class Ads
    {
        const bool AdsEnabled = false; // 锁定：第一版不上广告

        public static bool IsEnabled(string placement) => AdsEnabled;

        public static bool IsReady(string placement) => AdsEnabled;

        /// <param name="onFinished">true 表示完整看完，可以发奖励。</param>
        public static void Play(string placement, Action<bool> onFinished) => onFinished(false);
    }
}
