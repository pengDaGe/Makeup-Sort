using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace MakeupSort.Core
{
    /// <summary>
    /// 把本机和各次安装的备份合成一份，规则见技术文档第 8.4 节。
    /// 结果与传入顺序无关，对已经合并过的数据再合并一次也不变。
    /// 正在使用的外观例外：每台设备各选各的，排在前面的记录优先，本机要放在第一个。
    /// </summary>
    public static class BackupMerge
    {
        public static PlayerRecord Merge(IEnumerable<PlayerRecord> records)
        {
            var merged = new PlayerRecord();
            foreach (var record in records)
            {
                merged.ClearedLevelIds.UnionWith(record.ClearedLevelIds);
                merged.TutorialHintSeen.UnionWith(record.TutorialHintSeen);
                merged.UsedFreeTools.UnionWith(record.UsedFreeTools);
                Union(merged.Income, record.Income, Math.Max);
                Union(merged.Spent, record.Spent, Math.Max);
                Union(merged.OwnedCosmetics, record.OwnedCosmetics, Math.Min);
                foreach (var pair in record.EquippedCosmetics)
                {
                    merged.EquippedCosmetics.TryAdd(pair.Key, pair.Value);
                }
            }

            CoverShortfall(merged);
            return merged;
        }

        static void Union(IDictionary<string, long> target, IDictionary<string, long> source, Func<long, long, long> pick)
        {
            foreach (var pair in source)
            {
                target[pair.Key] = target.TryGetValue(pair.Key, out var amount) ? pick(amount, pair.Value) : pair.Value;
            }
        }

        /// <summary>
        /// 两台设备离线时花掉同一笔金币，合并后会不够。补一笔收入让余额回到 0，差额不从以后的收入里扣。
        /// 编号由其余账目算出，各台设备面对同样的账目会得到同一个编号，不会补两次。
        /// </summary>
        static void CoverShortfall(PlayerRecord record)
        {
            var balance = record.Balance;
            if (balance < 0)
            {
                record.Income.Add("adjust:" + GetChecksum(record), -balance);
            }
        }

        static string GetChecksum(PlayerRecord record)
        {
            var accounts = GameJson.SerializeCompact(record.Income)
                + GameJson.SerializeCompact(record.Spent)
                + GameJson.SerializeCompact(record.OwnedCosmetics);
            using (var sha = SHA256.Create())
            {
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(accounts)).Take(8).Select(b => b.ToString("x2")));
            }
        }
    }
}
