using System.Linq;

namespace MakeupSort.Core
{
    /// <summary>一条教学提示：文案编号，加上要高亮的源盒和目标盒。</summary>
    public readonly struct TutorialHint
    {
        public TutorialHint(string textId, Move move)
        {
            TextId = textId;
            Move = move;
        }

        /// <summary>文案表里的编号，也用来记录是否已经展示过。</summary>
        public string TextId { get; }

        public Move Move { get; }
    }

    /// <summary>
    /// 前 3 关的教学提示。只判断新规则此刻是否出现，每关只提示一次由存档记录。
    /// </summary>
    public static class TutorialHints
    {
        /// <param name="movesMade">本局已经走了几步。</param>
        public static bool TryFind(LevelData level, BoardState board, int movesMade, out TutorialHint hint)
        {
            hint = default;
            switch (level.LevelId)
            {
                case 1 when movesMade == 0:
                    hint = new TutorialHint("hint.level1", level.GetWitnessMoves()[0]);
                    return true;
                case 2 when movesMade == 0:
                    hint = new TutorialHint("hint.level2", level.GetWitnessMoves()[0]);
                    return true;
                case 12 when movesMade == 0:
                    hint = new TutorialHint("hint.level12", level.GetWitnessMoves()[0]);
                    return true;
                case 3:
                    var partial = SortRules.ListLegalMoves(board)
                        .Where(m => m.Count < SortRules.GetTopRun(board, m.From).Length)
                        .ToArray();
                    if (partial.Length == 0)
                    {
                        return false;
                    }

                    hint = new TutorialHint("hint.level3", partial[0]);
                    return true;
                default:
                    return false;
            }
        }
    }
}
