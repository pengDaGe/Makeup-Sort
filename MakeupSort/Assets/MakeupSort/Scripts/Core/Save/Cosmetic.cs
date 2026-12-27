using System.Collections.Generic;
using System.Linq;

namespace MakeupSort.Core
{
    /// <summary>通关后解锁物品的 4 关，见产品文档第 11.2 节。</summary>
    public static class Milestones
    {
        public const int CollectorLipstick = 3;
        public const int BrushHolder = 5;
        public const int Eyeshadow = 10;
        public const int Foundation = 20;

        public static readonly IReadOnlyList<int> LevelIds = new[] { CollectorLipstick, BrushHolder, Eyeshadow, Foundation };
    }

    /// <summary>一款外观。只改样子，不影响规则。价格在 economy.json。</summary>
    public sealed class Cosmetic
    {
        public const string BoxSlot = "box";
        public const string TableSlot = "table";
        public const string TraySlot = "tray";

        /// <summary>全部外观，也是梳妆台列表的顺序。每一类的第一款是默认款。</summary>
        public static readonly IReadOnlyList<Cosmetic> All = new[]
        {
            new Cosmetic("box_classic", BoxSlot, true),
            new Cosmetic("box_clear", BoxSlot, false, Milestones.BrushHolder),
            new Cosmetic("box_champagne", BoxSlot),
            new Cosmetic("box_rose_gold", BoxSlot),
            new Cosmetic("table_classic", TableSlot, true),
            new Cosmetic("table_marble", TableSlot),
            new Cosmetic("tray_none", TraySlot, true),
            new Cosmetic("tray_velvet", TraySlot)
        };

        Cosmetic(string id, string slot, bool isDefault = false, int? milestoneLevelId = null)
        {
            Id = id;
            Slot = slot;
            IsDefault = isDefault;
            MilestoneLevelId = milestoneLevelId;
        }

        /// <summary>写进存档，不能改名。</summary>
        public string Id { get; }

        /// <summary>同一类只能用一款。</summary>
        public string Slot { get; }

        public bool IsDefault { get; }

        /// <summary>通关送的外观对应的关号。用金币买的为 null。</summary>
        public int? MilestoneLevelId { get; }

        public static Cosmetic Get(string id) => All.Single(c => c.Id == id);

        public static Cosmetic GetDefault(string slot) => All.First(c => c.Slot == slot && c.IsDefault);
    }
}
