using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace MakeupSort.Core.Tests
{
    public sealed class StringTableTests
    {
        static readonly string Json = File.ReadAllText("Assets/MakeupSort/Config/strings.json");

        /// <summary>文案表里出现过的语言，每条都要有译文，占位符也要一致。</summary>
        [Test]
        public void EveryText_IsTranslatedWithTheSamePlaceholders()
        {
            var languages = Load("en").Languages;
            var entries = GameJson.Parse<Dictionary<string, Dictionary<string, string>>>(Json);
            Assert.That(languages, Is.EqualTo(new[] { "en", "zh-Hans", "de", "fr", "ja" }));
            foreach (var entry in entries)
            {
                Assert.That(entry.Value.Keys, Is.EquivalentTo(languages), entry.Key);
                foreach (var text in entry.Value.Values)
                {
                    Assert.That(text, Is.Not.Empty, entry.Key);
                    Assert.That(Placeholders(text), Is.EqualTo(Placeholders(entry.Value["en"])), entry.Key);
                }
            }
        }

        [TestCase("zh-Hans", "zh-Hans")]
        [TestCase("zh-Hans-CN", "zh-Hans")]
        [TestCase("zh-Hans-US", "zh-Hans")]
        [TestCase("de-AT", "de")]
        [TestCase("fr-CA", "fr")]
        [TestCase("ja-JP", "ja")]
        [TestCase("zh-Hant-TW", "en")]
        [TestCase("en-GB", "en")]
        [TestCase("ko-KR", "en")]
        [TestCase("", "en")]
        public void PreferredLanguage_PicksASupportedOne(string preferred, string expected)
        {
            Assert.That(Load(preferred).Language, Is.EqualTo(expected));
        }

        [Test]
        public void MissingTranslation_FallsBackToEnglishAndIsReported()
        {
            var missing = new List<string>();
            var table = new StringTable("{\"a\":{\"en\":\"A {0:N0}\",\"de\":\"Ä {0:N0}\"},\"b\":{\"en\":\"B\"}}", "de-AT", missing.Add);

            Assert.That(table.Language, Is.EqualTo("de"));
            Assert.That(table.Get("a", 1550), Is.EqualTo("Ä 1.550"));
            Assert.That(table.Get("b"), Is.EqualTo("B"));
            Assert.That(missing, Is.EqualTo(new[] { "b" }));
        }

        /// <summary>
        /// 直接查字体文件，不用 Font.HasCharacter：动态字体缺字时会悄悄换成系统字体，那样查不出来。
        /// 失败时重新运行 tools/fonts/build_fonts.py。
        /// </summary>
        [TestCase("en", "Montserrat", true)]
        [TestCase("de", "Montserrat", true)]
        [TestCase("fr", "Montserrat", true)]
        [TestCase("zh-Hans", "MakeupSortSansSC", false)]
        [TestCase("ja", "MakeupSortSansJP", false)]
        public void EveryCharacter_IsInTheFontOfItsLanguage(string language, string font, bool hasDisplayFont)
        {
            var entries = GameJson.Parse<Dictionary<string, Dictionary<string, string>>>(Json);
            var characters = entries.Values.SelectMany(texts => texts[language]).Concat("0123456789,.+-…—")
                .Concat(Load(language).Get("coins.amount", 1800)).Where(c => c != '\n').Distinct().ToArray();
            var files = new List<string> { font + "-Medium", font + "-SemiBold" };
            if (hasDisplayFont)
            {
                files.Add("PlayfairDisplay-SemiBold");
            }

            foreach (var file in files)
            {
                var error = FontEngine.LoadFontFace(AssetDatabase.LoadAssetAtPath<Font>($"Assets/MakeupSort/Fonts/{file}.ttf"));
                Assert.That(error, Is.EqualTo(FontEngineError.Success), file);
                Assert.That(characters.Where(c => !FontEngine.TryGetGlyphIndex(c, out var glyph) || glyph == 0), Is.Empty, file);
            }
        }

        [TestCase("en", "1,800")]
        [TestCase("zh-Hans", "1,800")]
        [TestCase("de", "1.800")]
        [TestCase("fr", "1\u00a0800")]
        [TestCase("ja", "1,800")]
        public void Numbers_UseTheSeparatorOfTheLanguage(string language, string expected)
        {
            Assert.That(Load(language).Get("coins.amount", 1800), Is.EqualTo(expected));
        }

        static string[] Placeholders(string text) =>
            Regex.Matches(text, @"\{[^}]*\}").Select(match => match.Value).OrderBy(value => value).ToArray();

        static StringTable Load(string preferred) => new StringTable(Json, preferred, id => Assert.Fail($"{id} 缺译文"));
    }
}
