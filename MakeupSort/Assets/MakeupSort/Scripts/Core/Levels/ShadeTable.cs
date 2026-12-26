using Newtonsoft.Json;

namespace MakeupSort.Core
{
    /// <summary>色号表配置。每关启用前 N 个色号，图案与色号一一对应。</summary>
    [JsonObject(ItemRequired = Required.Always)]
    public sealed class ShadeTable
    {
        public int SchemaVersion { get; set; }

        public ShadeDefinition[] Shades { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class ShadeDefinition
    {
        public int ShadeId { get; set; }

        public string Name { get; set; }

        /// <summary>#RRGGBB。</summary>
        public string Color { get; set; }

        public string PatternId { get; set; }

        public string MaterialSfx { get; set; }
    }
}
