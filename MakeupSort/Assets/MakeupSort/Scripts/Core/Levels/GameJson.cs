using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace MakeupSort.Core
{
    /// <summary>
    /// JSON 的唯一读写入口。关卡和配置用 Parse，缺字段、多字段或类型不符都会抛 JsonException。
    /// 存档用 ParseLenient，忽略不认识的字段，这样以后加字段时旧存档仍能读。
    /// </summary>
    public static class GameJson
    {
        static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            ContractResolver = new DefaultContractResolver { NamingStrategy = new CamelCaseNamingStrategy() },
            MissingMemberHandling = MissingMemberHandling.Error
        };

        static readonly JsonSerializerSettings LenientSettings = new JsonSerializerSettings
        {
            ContractResolver = Settings.ContractResolver
        };

        public static T Parse<T>(string json) => Parse<T>(json, Settings);

        public static T ParseLenient<T>(string json) => Parse<T>(json, LenientSettings);

        static T Parse<T>(string json, JsonSerializerSettings settings)
        {
            return JsonConvert.DeserializeObject<T>(json, settings)
                ?? throw new JsonSerializationException("JSON 内容为空。");
        }

        /// <summary>单行输出，用于存档和备份。</summary>
        public static string SerializeCompact(object value) => JsonConvert.SerializeObject(value, LenientSettings);

        /// <summary>
        /// 固定格式输出，便于看 diff：顶层每个字段一行，数组里的每个对象或数组各占一行。
        /// </summary>
        public static string Serialize(object value)
        {
            var root = JObject.FromObject(value, JsonSerializer.Create(Settings));
            var text = new StringBuilder("{\n");
            text.Append(string.Join(",\n", root.Properties().Select(p => $"  \"{p.Name}\": {Format(p.Value)}")));
            return text.Append("\n}\n").ToString();
        }

        static string Format(JToken token)
        {
            if (token is JArray array && array.Any(item => item is JContainer))
            {
                return "[\n" + string.Join(",\n", array.Select(item => "    " + Inline(item))) + "\n  ]";
            }

            return Inline(token);
        }

        static string Inline(JToken token) => token.ToString(Formatting.None);
    }
}
