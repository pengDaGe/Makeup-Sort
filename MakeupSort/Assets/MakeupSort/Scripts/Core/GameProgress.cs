using System;
using System.Collections.Generic;

namespace MakeupSort.Core
{
    public enum LevelStatus
    {
        Cleared,

        /// <summary>已解锁、还没通关的那一关，也是 Continue 进入的关。</summary>
        Current,

        /// <summary>前面还有没通关的关。</summary>
        Upcoming,

        /// <summary>需要买断。优先于其他状态。</summary>
        PaidLocked
    }

    /// <summary>通关进度。字段含义见技术文档第 8.2 节，目前只在内存里，存档在里程碑 7 接上。</summary>
    public sealed class GameProgress
    {
        readonly HashSet<int> clearedLevelIds = new HashSet<int>();

        /// <summary>继续游戏进入的关。重玩旧关不会让它后退。</summary>
        public int CurrentLevelId { get; private set; } = 1;

        /// <summary>记录一次通关，并把当前关推进到下一关。第 30 关之后停在第 30 关。</summary>
        public void Clear(int levelId)
        {
            clearedLevelIds.Add(levelId);
            CurrentLevelId = Math.Max(CurrentLevelId, Math.Min(levelId + 1, LevelCurve.LevelCount));
        }

        public LevelStatus GetStatus(int levelId, bool ownsFullGame)
        {
            if (!CanEnter(levelId, ownsFullGame))
            {
                return LevelStatus.PaidLocked;
            }

            return clearedLevelIds.Contains(levelId) ? LevelStatus.Cleared
                : levelId <= CurrentLevelId ? LevelStatus.Current
                : LevelStatus.Upcoming;
        }

        /// <summary>买断门：免费关或已买断才能进入。只管付费，不管前面的关是否通过。</summary>
        public static bool CanEnter(int levelId, bool ownsFullGame) => levelId <= LevelCurve.FreeLevelCount || ownsFullGame;
    }
}
