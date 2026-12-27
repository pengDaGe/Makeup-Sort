using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MakeupSort.Core
{
    /// <summary>
    /// 界面文案，来自 Config/strings.json，按“文案编号 → 各语言文字”保存。英文是原文，缺译文时显示英文。
    /// </summary>
    public sealed class StringTable
    {
        public const string SourceLanguage = "en";

        /// <summary>第一版的五种语言。加新语言时先补译文和字体，再加进这里。</summary>
        public static readonly IReadOnlyList<string> ShippedLanguages = new[] { SourceLanguage, "zh-Hans", "de", "fr", "ja" };

        readonly Dictionary<string, Dictionary<string, string>> entries;
        readonly Action<string> onMissing;
        readonly NumberFormatInfo numbers;

        /// <param name="preferredLanguage">系统的首选语言，例如 zh-Hans-CN。</param>
        /// <param name="onMissing">某条文案缺当前语言的译文时调用。</param>
        public StringTable(string json, string preferredLanguage, Action<string> onMissing)
        {
            entries = GameJson.Parse<Dictionary<string, Dictionary<string, string>>>(json);
            this.onMissing = onMissing;
            Languages = ShippedLanguages.Where(language => entries.Values.Any(texts => texts.ContainsKey(language))).ToArray();
            Language = Match(preferredLanguage, Languages);
            numbers = (NumberFormatInfo)NumberFormatInfo.InvariantInfo.Clone();
            numbers.NumberGroupSeparator = GetGroupSeparator(Language);
        }

        /// <summary>文案表里已经有译文的语言。</summary>
        public IReadOnlyList<string> Languages { get; }

        /// <summary>当前显示的语言。</summary>
        public string Language { get; }

        public IReadOnlyCollection<string> Ids => entries.Keys;

        /// <summary>取一条文案。带数字或名称的文案用 {0} 这样的占位符，数字按当前语言的习惯分隔。</summary>
        public string Get(string id, params object[] args)
        {
            var texts = entries[id];
            if (!texts.TryGetValue(Language, out var text))
            {
                onMissing(id);
                text = texts[SourceLanguage];
            }

            return args.Length == 0 ? text : string.Format(numbers, text, args);
        }

        /// <summary>
        /// 千位分隔符。不查系统的语言数据：各平台不一致，法语还可能给出字体里没有的窄空格。
        /// </summary>
        static string GetGroupSeparator(string language) => language switch
        {
            "de" => ".",
            "fr" => "\u00a0",
            _ => ","
        };

        /// <summary>在 languages 里找系统语言。地区变体归到各自语言，繁体中文等找不到的一律用英文。</summary>
        public static string Match(string preferred, IEnumerable<string> languages)
        {
            return languages.FirstOrDefault(language =>
                preferred.Equals(language, StringComparison.OrdinalIgnoreCase)
                || preferred.StartsWith(language + "-", StringComparison.OrdinalIgnoreCase)) ?? SourceLanguage;
        }
    }
}
