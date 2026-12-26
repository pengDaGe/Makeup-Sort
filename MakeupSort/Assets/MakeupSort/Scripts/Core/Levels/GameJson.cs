using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace MakeupSort.Core
{
    /// <summary>
    /// 关卡和配置 JSON 的唯一读写入口。缺字段、多字段或类型不符都会抛 JsonException。
    /// </summary>
    public static class GameJson
    {
        static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            ContractResolver = new DefaultContractResolver { NamingStrategy = new CamelCaseNamingStrategy() },
            MissingMemberHandling = MissingMemberHandling.Error
        };

        public static T Parse<T>(string json)
        {
            return JsonConvert.DeserializeObject<T>(json, Settings)
                ?? throw new JsonSerializationException("JSON 内容为空。");
        }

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
