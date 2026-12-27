using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MakeupSort.Core
{
    public enum RecordReadResult
    {
        Ok,

        /// <summary>由更新版本的应用写出，不能改写。</summary>
        Newer,

        Broken
    }

    /// <summary>
    /// 需要备份的玩家数据，字段含义见技术文档第 8.2 节。余额和当前关都由账目推出，不单独保存。
    /// </summary>
    public sealed class PlayerRecord
    {
        public const int CurrentSchemaVersion = 1;

        [JsonProperty(Required = Required.Always)]
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;

        public SortedSet<int> ClearedLevelIds { get; } = new SortedSet<int>();

        public SortedSet<string> TutorialHintSeen { get; } = new SortedSet<string>(StringComparer.Ordinal);

        /// <summary>收入编号到金额。</summary>
        public SortedDictionary<string, long> Income { get; } = NewAccount();

        /// <summary>安装编号到累计花费。外观不算在内。</summary>
        public SortedDictionary<string, long> Spent { get; } = NewAccount();

        /// <summary>外观编号到实付金币。</summary>
        public SortedDictionary<string, long> OwnedCosmetics { get; } = NewAccount();

        /// <summary>外观类别到正在使用的外观编号。没选过的类别不写，留给备份补上。</summary>
        public SortedDictionary<string, string> EquippedCosmetics { get; } = new SortedDictionary<string, string>(StringComparer.Ordinal);

        public SortedSet<string> UsedFreeTools { get; } = new SortedSet<string>(StringComparer.Ordinal);

        [JsonIgnore]
        public long Balance => Income.Values.Sum() - Spent.Values.Sum() - OwnedCosmetics.Values.Sum();

        /// <summary>继续游戏进入的关。重玩旧关不会让它后退，全部通关后停在最后一关。</summary>
        [JsonIgnore]
        public int CurrentLevelId => Math.Min(ClearedLevelIds.Max + 1, LevelCurve.LevelCount);

        public string ToJson() => GameJson.SerializeCompact(this);

        public PlayerRecord Clone() => GameJson.ParseLenient<PlayerRecord>(ToJson());

        /// <summary>读取一份备份。先看版本号，更新版本的内容不再解析。</summary>
        public static RecordReadResult TryParse(string json, out PlayerRecord record)
        {
            record = null;
            try
            {
                if ((int?)JObject.Parse(json)["schemaVersion"] > CurrentSchemaVersion)
                {
                    return RecordReadResult.Newer;
                }

                var parsed = GameJson.ParseLenient<PlayerRecord>(json);
                if (!parsed.IsValid())
                {
                    return RecordReadResult.Broken;
                }

                record = parsed;
                return RecordReadResult.Ok;
            }
            catch (Exception e) when (e is JsonException || e is FormatException || e is OverflowException
                || e is InvalidCastException || e is ArgumentException)
            {
                return RecordReadResult.Broken;
            }
        }

        bool IsValid()
        {
            // 上限远高于正常数值，只用来挡住会让合计溢出的损坏数据。
            const long maxAmount = 1_000_000_000;
            return SchemaVersion >= 1
                && ClearedLevelIds.All(id => id >= 1)
                && Income.Values.Concat(Spent.Values).Concat(OwnedCosmetics.Values).All(amount => amount >= 0 && amount <= maxAmount);
        }

        static SortedDictionary<string, long> NewAccount() => new SortedDictionary<string, long>(StringComparer.Ordinal);
    }
}
