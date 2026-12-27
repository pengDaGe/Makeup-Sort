using System.IO;
using System.Linq;
using MakeupSort.LevelTools;
using Newtonsoft.Json;
using NUnit.Framework;
using static MakeupSort.Core.Tests.Boards;

namespace MakeupSort.Core.Tests
{
    /// <summary>已入库 30 关的回归测试。任何一关失败都应阻止出包。</summary>
    public sealed class LevelLibraryTests
    {
        static readonly int[] LevelIds = Enumerable.Range(1, LevelCurve.LevelCount).ToArray();

        /// <summary>按产品文档第 10.9 节逐关表手抄，独立于 LevelCurve 的实现。</summary>
        static readonly (int Shades, int Empty)[] DocumentedCurve =
        {
            (2, 1), (3, 1), (3, 1), (3, 2), (3, 2), (4, 2), (4, 2), (5, 2), (5, 2), (5, 1),
            (5, 2), (5, 2), (5, 2), (5, 2), (6, 2), (6, 2), (6, 2), (6, 2), (6, 1), (6, 1),
            (6, 1), (6, 1), (7, 1), (7, 1), (7, 1), (7, 1), (8, 1), (8, 1), (8, 1), (8, 2)
        };

        [TestCaseSource(nameof(LevelIds))]
        public void Level_PassesFullAudit(int levelId)
        {
            Assert.That(LevelAudit.Check(LevelLibrary.LoadLevel(levelId), LevelLibrary.LoadLevelTable()), Is.Empty);
        }

        [TestCaseSource(nameof(LevelIds))]
        public void Level_MatchesDocumentedCurve(int levelId)
        {
            var level = LevelLibrary.LoadLevel(levelId);
            var expected = DocumentedCurve[levelId - 1];

            Assert.That(level.LevelId, Is.EqualTo(levelId));
            Assert.That(level.Boxes.SelectMany(box => box).Distinct().Count(), Is.EqualTo(expected.Shades));
            Assert.That(level.Boxes.Count(box => box.Length == 0), Is.EqualTo(expected.Empty));
            Assert.That(level.Boxes.Length, Is.EqualTo(expected.Shades + expected.Empty));
            Assert.That(level.Capacity, Is.EqualTo(4));
            Assert.That(level.HiddenMask.Length, Is.EqualTo(HiddenCounts[levelId - 1]));
            Assert.That(level.Theme, Is.EqualTo(new[] { 11, 13, 16, 19, 25, 28 }.Contains(levelId) ? "eyeshadow"
                : new[] { 21, 23, 26, 30 }.Contains(levelId) ? "foundation" : "lipstick"));
        }

        static readonly int[] HiddenCounts =
        {
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 2, 0, 0, 3, 0, 4, 0, 0, 4,
            0, 6, 0, 5, 0, 0, 6, 0, 8, 0
        };

        /// <summary>同一份关卡表重新生成，得到的文件必须逐字相同。手工改过的关需要从这里排除。</summary>
        [TestCaseSource(nameof(LevelIds))]
        public void Level_IsReproducibleFromTable(int levelId)
        {
            var regenerated = LevelFactory.Generate(levelId, LevelLibrary.LoadLevelTable(), LevelLibrary.LoadShadeTable());

            Assert.That(GameJson.Serialize(regenerated), Is.EqualTo(File.ReadAllText(LevelLibrary.GetLevelPath(levelId))));
        }

        /// <summary>沿求解器给出的下一步一直走，每步都合法，并且最终完成。</summary>
        [TestCaseSource(nameof(LevelIds))]
        public void FollowingSuggestedMoves_SolvesLevel(int levelId)
        {
            var state = LevelLibrary.LoadLevel(levelId).CreateBoard();
            for (var step = 0; step < 100 && !SortRules.IsSolved(state); step++)
            {
                Assert.That(LevelSolver.TryGetNextMove(state, LevelLibrary.LoadLevelTable().Budget, out var move), Is.True);
                Assert.That(SortRules.ListLegalMoves(state), Does.Contain(move));
                SortRules.TryApplyMove(state, move.From, move.To, out state, out _);
            }

            Assert.That(SortRules.IsSolved(state), Is.True);
        }

        [Test]
        public void Levels_AreAllDifferent()
        {
            var keys = LevelIds.Select(id => LevelSolver.GetCanonicalKey(LevelLibrary.LoadLevel(id).CreateBoard()));

            Assert.That(keys, Is.Unique);
        }

        [Test]
        public void ShadeTable_HasEightShadesWithDistinctPatternsAndColors()
        {
            var shades = LevelLibrary.LoadShadeTable().Shades;

            Assert.That(shades.Select(s => s.ShadeId), Is.EqualTo(Enumerable.Range(1, LevelCurve.MaxShadeCount)));
            Assert.That(shades.Select(s => s.PatternId), Is.Unique);
            Assert.That(shades.Select(s => s.Color), Is.Unique);
        }

        [Test]
        public void Validator_RejectsBrokenLevels()
        {
            AssertRejected(level => level.Witness[0].K++);
            AssertRejected(level => level.Witness = level.Witness.Take(level.Witness.Length - 1).ToArray());
            AssertRejected(level => level.HiddenMask = new[] { 1 });
            AssertRejected(level => level.Theme = "eyeshadow");
            AssertRejected(level => level.ShadeTable[0].MaterialSfx = "eyeshadow_magnetic");
            AssertRejected(level => level.EmptyBoxCount = 2);
            AssertRejected(level => level.Boxes[0] = Box(1, 1, 1, 1, 1));
            AssertRejected(level => level.Boxes = new[] { Box(1, 1, 1, 1), Box(2, 2, 2, 2), Box() });
        }

        [Test]
        public void Validator_RejectsBoxCompletedAtStart()
        {
            var level = LevelLibrary.LoadLevel(2);
            level.Boxes = new[] { Box(1, 1, 1, 1), Box(2, 3, 2, 3), Box(3, 2, 3, 2), Box() };

            Assert.That(LevelValidator.Validate(level), Has.Some.Contains("已经完成的盒子"));
        }

        [Test]
        public void Json_RejectsMissingAndUnknownFields()
        {
            var json = File.ReadAllText(LevelLibrary.GetLevelPath(1));

            Assert.Throws<JsonSerializationException>(() => GameJson.Parse<LevelData>(json.Replace("\"seed\"", "\"sead\"")));
            Assert.Throws<JsonSerializationException>(() => GameJson.Parse<LevelData>(json.Replace("{\n  \"schema", "{\n  \"extra\": 1,\n  \"schema")));
        }

        static void AssertRejected(System.Action<LevelData> breakLevel)
        {
            var level = LevelLibrary.LoadLevel(1);
            Assert.That(LevelValidator.Validate(level), Is.Empty);
            breakLevel(level);
            Assert.That(LevelValidator.Validate(level), Is.Not.Empty);
        }
    }
}
