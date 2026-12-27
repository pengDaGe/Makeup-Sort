using System.Collections.Generic;
using Newtonsoft.Json;

namespace MakeupSort.Core
{
    /// <summary>金币数值，来自 Config/economy.json。初值见产品文档第 11.4 节。</summary>
    [JsonObject(ItemRequired = Required.Always)]
    public sealed class EconomyConfig
    {
        /// <summary>开局赠送。</summary>
        public int Start { get; set; }

        /// <summary>首次通关奖励，键为关卡的 difficulty。</summary>
        public Dictionary<string, int> LevelRewards { get; set; }

        /// <summary>里程碑额外奖励，键为关号。</summary>
        public Dictionary<int, int> Milestones { get; set; }

        public ToolPrices Tools { get; set; }

        /// <summary>要花金币买的外观，键为外观编号。</summary>
        public Dictionary<string, int> Cosmetics { get; set; }

        /// <summary>金币包，按商店页的顺序。价格由商店返回，这里只有数量。</summary>
        public CoinPack[] CoinPacks { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class CoinPack
    {
        /// <summary>App Store Connect 里的商品 ID。</summary>
        public string Id { get; set; }

        public int Coins { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class ToolPrices
    {
        public int Undo { get; set; }

        public int Hint { get; set; }

        /// <summary>同一局第一次、第二次加空盒的价格。</summary>
        public int[] ExtraBox { get; set; }

        public int UndoLevel { get; set; }

        public int HintLevel { get; set; }

        public int ExtraBoxLevel { get; set; }
    }
}
