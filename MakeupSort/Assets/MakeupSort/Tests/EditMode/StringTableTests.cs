using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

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
            Assert.That(languages, Does.Contain("en").And.Contain("zh-Hans"));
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

        static string[] Placeholders(string text) =>
            Regex.Matches(text, @"\{[^}]*\}").Select(match => match.Value).OrderBy(value => value).ToArray();

        static StringTable Load(string preferred) => new StringTable(Json, preferred, id => Assert.Fail($"{id} 缺译文"));
    }
}
