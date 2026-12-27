using System;
using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;

namespace MakeupSort.LevelTools
{
    /// <summary>关卡工厂：批量打乱、粗筛、求解、按目标带选关。同样的配置总是得到同样的关卡。</summary>
    public static class LevelFactory
    {
        const int SeedsPerLevel = 100000;

        public static LevelData Generate(int levelId, LevelTable table, ShadeTable shades)
        {
            var spec = LevelCurve.Get(levelId);
            var entry = table.Get(levelId);
            var band = entry.TargetBand;
            var center = (band.MinScore + band.MaxScore) / 2;

            LevelData best = null;
            var bestDistance = double.MaxValue;
            foreach (var candidate in TrimByChaos(CollectCandidates(spec, entry, table.CandidateCount), table.CheapTrimRatio))
            {
                var metrics = LevelAnalyzer.Analyze(candidate.Board, table.Budget);
                if (metrics == null || !IsInBand(metrics, band) || Math.Abs(metrics.Score - center) >= bestDistance)
                {
                    continue;
                }

                var witness = TeachingRules.BuildWitness(levelId, candidate.Board, metrics, table.Budget);
                if (witness == null)
                {
                    continue;
                }

                best = CreateLevel(spec, entry, shades, candidate.Board, witness, candidate.Seed);
                HiddenCover.Apply(best, table);
                bestDistance = Math.Abs(metrics.Score - center);
            }

            return best ?? throw new InvalidOperationException($"第 {levelId} 关没有候选落在目标带内，请调整关卡表。");
        }

        /// <summary>手工改盘后重新求解，更新见证解。盘面无解或不满足教学约束时抛出异常。</summary>
        public static LevelData Rebuild(LevelData level, int[][] boxes, LevelTable table, ShadeTable shades)
        {
            var board = new BoardState(LevelCurve.Capacity, boxes);
            var metrics = LevelAnalyzer.Analyze(board, table.Budget)
                ?? throw new InvalidOperationException("该盘无解，或在求解预算内未能证明可解。");
            var witness = TeachingRules.BuildWitness(level.LevelId, board, metrics, table.Budget)
                ?? throw new InvalidOperationException("该盘不满足这一关的教学约束。");
            var rebuilt = CreateLevel(LevelCurve.Get(level.LevelId), table.Get(level.LevelId), shades, board, witness, level.Seed);
            HiddenCover.Apply(rebuilt, table);
            return rebuilt;
        }

        public static bool IsInBand(LevelMetrics metrics, TargetBand band)
        {
            return metrics.ShortestMoves >= band.MinMoves && metrics.ShortestMoves <= band.MaxMoves
                && metrics.Score >= band.MinScore && metrics.Score <= band.MaxScore;
        }

        static List<Candidate> CollectCandidates(LevelSpec spec, LevelTableEntry entry, int count)
        {
            var candidates = new List<Candidate>();
            var seen = new HashSet<string>();
            for (var i = 0; i < SeedsPerLevel && candidates.Count < count; i++)
            {
                var seed = spec.LevelId * SeedsPerLevel + i;
                var shuffled = ReverseShuffler.TryShuffle(spec, entry.MinShuffleSteps, seed);
                if (shuffled != null && !HasCompletedBox(shuffled.Start)
                    && SortRules.GetOutcome(shuffled.Start) == BoardOutcome.Playing
                    && seen.Add(LevelSolver.GetCanonicalKey(shuffled.Start)))
                {
                    candidates.Add(new Candidate(shuffled.Start, seed));
                }
            }

            return candidates;
        }

        /// <summary>开局就完成的盒子等于白送一个色号，实际难度会低于曲线。</summary>
        static bool HasCompletedBox(BoardState board)
        {
            return Enumerable.Range(0, board.BoxCount).Any(i => SortRules.IsBoxComplete(board.GetBox(i), board.Capacity));
        }

        /// <summary>按混乱度排序后，去掉两端各一部分。</summary>
        static IEnumerable<Candidate> TrimByChaos(List<Candidate> candidates, double ratio)
        {
            var trim = (int)(candidates.Count * ratio);
            return candidates
                .OrderBy(c => LevelAnalyzer.GetChaos(c.Board)).ThenBy(c => c.Seed)
                .Skip(trim).Take(candidates.Count - 2 * trim)
                .OrderBy(c => c.Seed);
        }

        static LevelData CreateLevel(LevelSpec spec, LevelTableEntry entry, ShadeTable shades, BoardState board,
            IReadOnlyList<Move> witness, int seed)
        {
            var theme = LevelThemes.Get(spec.LevelId);
            return new LevelData
            {
                SchemaVersion = LevelData.CurrentSchemaVersion,
                LevelId = spec.LevelId,
                Theme = theme,
                Capacity = board.Capacity,
                ShadeCount = spec.ShadeCount,
                EmptyBoxCount = spec.EmptyBoxCount,
                Boxes = Enumerable.Range(0, board.BoxCount).Select(i => board.GetBox(i).ToArray()).ToArray(),
                HiddenMask = Array.Empty<int>(),
                ShadeTable = shades.Shades.Take(spec.ShadeCount).Select(s => new LevelShade
                {
                    ShadeId = s.ShadeId,
                    PatternId = s.PatternId,
                    MaterialSfx = LevelThemes.GetMaterialSfx(theme)
                }).ToArray(),
                Difficulty = entry.Difficulty,
                TargetBand = entry.TargetBand,
                Witness = witness.Select(m => new WitnessStep { From = m.From, To = m.To, K = m.Count }).ToArray(),
                Seed = seed,
                Reward = new LevelReward { Type = LevelReward.Complete }
            };
        }

        readonly struct Candidate
        {
            public Candidate(BoardState board, int seed)
            {
                Board = board;
                Seed = seed;
            }

            public BoardState Board { get; }

            public int Seed { get; }
        }
    }
}
