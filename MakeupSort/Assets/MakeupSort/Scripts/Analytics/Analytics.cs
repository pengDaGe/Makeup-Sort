using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MakeupSort.Runtime
{
    /// <summary>事件名，见技术文档第 10.1 节。</summary>
    public static class AnalyticsEvents
    {
        public const string LevelStart = "level_start";
        public const string LevelComplete = "level_complete";
        public const string LevelFail = "level_fail";
        public const string LevelRetry = "level_retry";
        public const string SettingsToggle = "settings_toggle";
        public const string CoinsEarned = "coins_earned";
        public const string CoinsSpent = "coins_spent";
        public const string ToolUsed = "tool_used";
        public const string ItemUnlocked = "item_unlocked";
        public const string ShopImpression = "shop_impression";
        public const string PurchaseSuccess = "purchase_success";
        public const string PurchaseCancel = "purchase_cancel";
        public const string PurchaseFail = "purchase_fail";

        // 预留，第一版不报。
        public const string AdRequest = "ad_request";
        public const string AdComplete = "ad_complete";
    }

    /// <summary>一个事件的去处。</summary>
    public delegate void AnalyticsSink(string name, IReadOnlyDictionary<string, object> data);

    /// <summary>
    /// 事件的唯一出口。还没选定分析服务，第一版只在调试包里写日志。
    /// 出错不影响对局、存档和购买。
    /// </summary>
    public sealed class Analytics
    {
        readonly AnalyticsSink sink;

        public Analytics(AnalyticsSink sink) => this.sink = sink;

        public void Track(string name, params (string Key, object Value)[] data)
        {
            try
            {
                sink?.Invoke(name, data.ToDictionary(item => item.Key, item => item.Value));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"事件 {name} 没有记下：{e.Message}");
            }
        }

        /// <summary>本机新入账的一笔收入。编号里的交易号不外传，只报来源。</summary>
        public void TrackIncome(string incomeId, long amount)
        {
            var parts = incomeId.Split(':');
            Track(AnalyticsEvents.CoinsEarned, ("source", parts[0]), ("amount", amount));
            if (parts[0] == "milestone")
            {
                Track(AnalyticsEvents.ItemUnlocked, ("level", int.Parse(parts[1])));
            }
        }

        public static void WriteToLog(string name, IReadOnlyDictionary<string, object> data) =>
            Debug.Log($"[analytics] {name} {string.Join(", ", data.Select(item => $"{item.Key}={item.Value}"))}");
    }
}
