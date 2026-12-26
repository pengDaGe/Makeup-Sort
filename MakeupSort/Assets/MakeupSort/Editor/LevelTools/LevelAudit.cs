using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;

namespace MakeupSort.LevelTools
{
    /// <summary>入库前的完整检查：基础校验，加上需要求解器和关卡表的部分。</summary>
    public static class LevelAudit
    {
        /// <summary>返回全部问题。空列表表示可以入库。</summary>
        public static IReadOnlyList<string> Check(LevelData level, LevelTable table)
        {
            var errors = LevelValidator.Validate(level).ToList();
            if (errors.Count > 0)
            {
                return errors;
            }

            var board = level.CreateBoard();
            if (!TeachingRules.IsSatisfied(level.LevelId, board, level.GetWitnessMoves()))
            {
                errors.Add("不满足这一关的教学约束");
            }

            var metrics = LevelAnalyzer.Analyze(board, table.Budget);
            if (metrics == null)
            {
                errors.Add("求解预算用尽，未证明");
            }
            else if (!LevelFactory.IsInBand(metrics, table.Get(level.LevelId).TargetBand))
            {
                errors.Add($"最短 {metrics.ShortestMoves} 步、难度分 {metrics.Score}，不在关卡表的目标带内");
            }

            return errors;
        }
    }
}
