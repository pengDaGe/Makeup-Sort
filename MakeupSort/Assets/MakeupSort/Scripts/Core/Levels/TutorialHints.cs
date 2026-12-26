using System.Linq;

namespace MakeupSort.Core
{
    /// <summary>一条教学提示：一行英文，加上要高亮的源盒和目标盒。</summary>
    public readonly struct TutorialHint
    {
        public TutorialHint(string text, Move move)
        {
            Text = text;
            Move = move;
        }

        public string Text { get; }

        public Move Move { get; }
    }

    /// <summary>
    /// 前 3 关的教学提示。只判断新规则此刻是否出现，每关只提示一次由调用方记录。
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
                    hint = new TutorialHint("Tap a box, then tap another to move matching items.", level.GetWitnessMoves()[0]);
                    return true;
                case 2 when movesMade == 0:
                    hint = new TutorialHint("An empty box can hold items while you free the shade you need.", level.GetWitnessMoves()[0]);
                    return true;
                case 3:
                    var partial = SortRules.ListLegalMoves(board)
                        .Where(m => m.Count < SortRules.GetTopRun(board.GetBox(m.From)).Length)
                        .ToArray();
                    if (partial.Length == 0)
                    {
                        return false;
                    }

                    hint = new TutorialHint("If the target box has fewer empty slots, only some items will move.", partial[0]);
                    return true;
                default:
                    return false;
            }
        }
    }
}
