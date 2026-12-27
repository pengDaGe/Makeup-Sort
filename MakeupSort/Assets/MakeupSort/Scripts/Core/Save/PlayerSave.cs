using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MakeupSort.Core
{
    public enum LevelStatus
    {
        Cleared,

        /// <summary>已解锁、还没通关的那一关，也是 Continue 进入的关。</summary>
        Current,

        /// <summary>前面还有没通关的关。</summary>
        Upcoming
    }

    /// <summary>一次通关实际入账的金币。重玩时两项都是 0。</summary>
    public readonly struct WinReward
    {
        public WinReward(long coins, long milestoneCoins)
        {
            Coins = coins;
            MilestoneCoins = milestoneCoins;
        }

        public long Coins { get; }

        public long MilestoneCoins { get; }
    }

    /// <summary>备份来源。正式环境是 iCloud 键值存储。</summary>
    public interface IBackupStore
    {
        IReadOnlyDictionary<string, string> ReadAll();

        void Write(string key, string value);
    }

    /// <summary>
    /// 进度和金币的唯一入口。每次改动先在副本上做，写盘成功才生效，失败则保持原样。
    /// 运行时只读本机数据，备份只在合并时读取。
    /// </summary>
    public sealed class PlayerSave
    {
        public const string BackupKeyPrefix = "save:";
        public const string StartIncomeId = "start";

        readonly SaveFile file;
        readonly string installId;
        readonly string backupKey;
        readonly EconomyConfig economy;
        readonly IBackupStore backup;
        readonly Action<string> log;
        readonly Action<string, long> earned;
        PlayerRecord record = new PlayerRecord();
        string writtenText;
        string backedUpText;
        bool canWriteBackup;

        /// <param name="installId">本次安装的编号。花费按它分开累计，备份也写在它名下。</param>
        /// <param name="log">诊断日志。存档和备份的问题都不打扰玩家。</param>
        /// <param name="earned">本机新入账一笔收入后调用，给出编号和金额。从备份合并来的旧账不算。</param>
        public PlayerSave(SaveFile file, string installId, EconomyConfig economy, IBackupStore backup, Action<string> log,
            Action<string, long> earned = null)
        {
            this.file = file;
            this.installId = installId;
            backupKey = BackupKeyPrefix + installId;
            this.economy = economy;
            this.backup = backup;
            this.log = log;
            this.earned = earned;
            Load();
            TryAddIncome(StartIncomeId, economy.Start);
            Sync();
        }

        public long Balance => record.Balance;

        public int CurrentLevelId => record.CurrentLevelId;

        /// <summary>设置开关。直接修改，再调用 SaveLocalState。</summary>
        public PlaySettings Settings { get; private set; } = new PlaySettings();

        /// <summary>最近进入的关号和种子，排查问题时用。</summary>
        public int LastLevelId { get; private set; }

        public int LastSeed { get; private set; }

        /// <summary>用过道具、尚未结束的一局。没有时为 null。</summary>
        public ActiveMatch ActiveMatch { get; private set; }

        public EconomyConfig Economy => economy;

        public bool CanEnter(int levelId) => levelId <= CurrentLevelId;

        public LevelStatus GetStatus(int levelId)
        {
            return record.ClearedLevelIds.Contains(levelId) ? LevelStatus.Cleared
                : CanEnter(levelId) ? LevelStatus.Current
                : LevelStatus.Upcoming;
        }

        /// <summary>这一关首次通关能拿到的金币，已经领过则为 0。</summary>
        public long GetPendingReward(int levelId, string difficulty)
        {
            return record.Income.ContainsKey(LevelIncomeId(levelId)) ? 0 : economy.LevelRewards[difficulty];
        }

        /// <summary>这一关是否还有没领的里程碑奖励。</summary>
        public bool HasPendingMilestone(int levelId)
        {
            return economy.Milestones.ContainsKey(levelId) && !record.Income.ContainsKey(MilestoneIncomeId(levelId));
        }

        /// <summary>记录一次通关并发放首次奖励，进度和金币一次写入。重复调用不会重复发放。</summary>
        public WinReward RecordWin(int levelId, string difficulty)
        {
            var reward = default(WinReward);
            var previous = ActiveMatch;
            if (ActiveMatch != null && ActiveMatch.LevelId == levelId)
            {
                ActiveMatch = null;
            }

            var saved = Commit(next =>
            {
                next.ClearedLevelIds.Add(levelId);
                economy.Milestones.TryGetValue(levelId, out var milestone);
                reward = new WinReward(
                    Credit(next, LevelIncomeId(levelId), economy.LevelRewards[difficulty]),
                    Credit(next, MilestoneIncomeId(levelId), milestone));
            });
            if (!saved)
            {
                ActiveMatch = previous;
            }

            return saved ? reward : default;
        }

        /// <summary>入账。返回 true 表示这笔收入已在存档里，包括之前就入过账的情况。</summary>
        public bool TryAddIncome(string id, long amount) => Commit(next => Credit(next, id, amount));

        /// <summary>
        /// 金币包入账。返回 true 表示这笔交易已在存档里，可以向商店确认；false 是没存成，不能确认。
        /// </summary>
        /// <param name="credited">这一次实际加上的金币。同一笔重复下发时为 0。</param>
        public bool TryAddPurchase(string transactionId, long coins, out long credited)
        {
            var added = 0L;
            var saved = Commit(next => added = Credit(next, $"iap:{transactionId}", coins));
            credited = saved ? added : 0;
            return saved;
        }

        /// <summary>扣金币。余额不足或写盘失败时返回 false，账目不变。</summary>
        public bool TrySpend(long amount)
        {
            if (amount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "花费必须大于 0。");
            }

            return amount <= Balance && Commit(next =>
            {
                next.Spent.TryGetValue(installId, out var total);
                next.Spent[installId] = total + amount;
            });
        }

        /// <summary>里程碑物品由已通关关号推出，不另外保存。</summary>
        public bool IsUnlocked(int milestoneLevelId) => record.ClearedLevelIds.Contains(milestoneLevelId);

        /// <summary>这个里程碑已经解锁，但还没给玩家看过解锁弹层。</summary>
        public bool HasUnseenUnlock(int levelId)
        {
            return Milestones.LevelIds.Contains(levelId) && IsUnlocked(levelId) && !HasSeenHint(UnlockHintId(levelId));
        }

        public void MarkUnlockSeen(int levelId) => MarkHintSeen(UnlockHintId(levelId));

        public bool OwnsCosmetic(Cosmetic cosmetic)
        {
            return cosmetic.IsDefault
                || record.OwnedCosmetics.ContainsKey(cosmetic.Id)
                || (cosmetic.MilestoneLevelId is int levelId && IsUnlocked(levelId));
        }

        /// <summary>某一类正在使用的外观。没选过、不认识或还没拥有时都用默认款。</summary>
        public Cosmetic GetEquipped(string slot)
        {
            record.EquippedCosmetics.TryGetValue(slot, out var id);
            var chosen = Cosmetic.All.FirstOrDefault(c => c.Slot == slot && c.Id == id);
            return chosen != null && OwnsCosmetic(chosen) ? chosen : Cosmetic.GetDefault(slot);
        }

        /// <summary>换上已经拥有的外观。</summary>
        public bool TryEquip(Cosmetic cosmetic)
        {
            return OwnsCosmetic(cosmetic) && Commit(next => next.EquippedCosmetics[cosmetic.Slot] = cosmetic.Id);
        }

        /// <summary>买下外观并立即换上，一次落盘。已经拥有时只换上，不再扣款。余额不足或写盘失败时账目不变。</summary>
        public bool TryBuyCosmetic(Cosmetic cosmetic)
        {
            if (OwnsCosmetic(cosmetic))
            {
                return TryEquip(cosmetic);
            }

            return economy.Cosmetics.TryGetValue(cosmetic.Id, out var price) && price <= Balance && Commit(next =>
            {
                next.OwnedCosmetics.Add(cosmetic.Id, price);
                next.EquippedCosmetics[cosmetic.Slot] = cosmetic.Id;
            });
        }

        public bool HasSeenHint(string hintId) => record.TutorialHintSeen.Contains(hintId);

        public void MarkHintSeen(string hintId) => Commit(next => next.TutorialHintSeen.Add(hintId));

        public void SaveLocalState() => Commit(_ => { });

        public void RememberLevel(int levelId, int seed)
        {
            LastLevelId = levelId;
            LastSeed = seed;
            SaveLocalState();
        }

        public bool HasFreeTool(string toolId) => !record.UsedFreeTools.Contains(toolId);

        /// <summary>这一次使用要付的金币。还有免费次数时为 0。</summary>
        public long GetToolPrice(string toolId, int extraBoxesAlready)
        {
            if (HasFreeTool(toolId))
            {
                return 0;
            }

            return toolId switch
            {
                "undo" => economy.Tools.Undo,
                "hint" => economy.Tools.Hint,
                "extraBox" => economy.Tools.ExtraBox[Math.Min(extraBoxesAlready, economy.Tools.ExtraBox.Length - 1)],
                _ => throw new ArgumentOutOfRangeException(nameof(toolId), toolId, "没有这种道具。")
            };
        }

        /// <summary>
        /// 使用道具：先扣免费次数或金币，再写入进行中的盘面，一次落盘。
        /// 余额不足或写盘失败时返回 false，账目和盘面都不改。
        /// </summary>
        public bool TryUseTool(string toolId, int extraBoxesAlready, ActiveMatch match)
        {
            var price = GetToolPrice(toolId, extraBoxesAlready);
            if (price > Balance)
            {
                return false;
            }

            var previous = ActiveMatch;
            ActiveMatch = match;
            var saved = Commit(next =>
            {
                if (price == 0)
                {
                    next.UsedFreeTools.Add(toolId);
                }
                else
                {
                    next.Spent.TryGetValue(installId, out var total);
                    next.Spent[installId] = total + price;
                }
            });
            if (!saved)
            {
                ActiveMatch = previous;
            }

            return saved;
        }

        /// <summary>只更新进行中的盘面，不再次收费。用于之后的每一步。</summary>
        public void SaveActiveMatch(ActiveMatch match)
        {
            ActiveMatch = match;
            SaveLocalState();
        }

        public void ClearActiveMatch()
        {
            if (ActiveMatch == null)
            {
                return;
            }

            ActiveMatch = null;
            SaveLocalState();
        }

        /// <summary>调试包用。正式包不会调用。</summary>
        public void AddDebugCoins(long amount) => TryAddIncome($"adjust:debug:{DateTime.UtcNow.Ticks}", amount);

        /// <summary>与备份合并。先写本机，再更新自己名下的那一份。返回本机数据是否有变化。</summary>
        public bool Sync()
        {
            var records = new List<PlayerRecord> { record };
            canWriteBackup = true;
            backedUpText = null;
            foreach (var entry in backup.ReadAll().OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                if (!entry.Key.StartsWith(BackupKeyPrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                var result = PlayerRecord.TryParse(entry.Value, out var stored);
                if (result == RecordReadResult.Ok)
                {
                    records.Add(stored);
                }
                else
                {
                    log($"跳过备份 {entry.Key}：{result}");
                }

                if (entry.Key == backupKey)
                {
                    backedUpText = entry.Value;
                    canWriteBackup = result != RecordReadResult.Newer;
                }
            }

            var merged = BackupMerge.Merge(records);
            var changed = merged.ToJson() != record.ToJson();
            return Save(merged) && changed;
        }

        static string LevelIncomeId(int levelId) => $"level:{levelId}";

        static string UnlockHintId(int levelId) => $"unlock:{levelId}";

        static string MilestoneIncomeId(int levelId) => $"milestone:{levelId}";

        /// <summary>返回实际入账的金额，编号已存在时为 0。</summary>
        static long Credit(PlayerRecord target, string id, long amount)
        {
            if (amount <= 0 || target.Income.ContainsKey(id))
            {
                return 0;
            }

            target.Income.Add(id, amount);
            return amount;
        }

        void Load()
        {
            if (!file.Exists)
            {
                return;
            }

            try
            {
                var text = file.Read();
                var document = GameJson.ParseLenient<SaveDocument>(text);
                var result = PlayerRecord.TryParse(document.Record.ToString(), out var loaded);
                if (result == RecordReadResult.Ok)
                {
                    record = loaded;
                    Settings = document.Settings;
                    LastLevelId = document.LastLevelId;
                    LastSeed = document.LastSeed;
                    ActiveMatch = document.ActiveMatch;
                    writtenText = text;
                    return;
                }

                log($"存档不可用：{result}，已另存为 {file.BrokenPath}");
            }
            catch (Exception e) when (e is JsonException || IsFileError(e))
            {
                log($"存档读取失败，已另存为 {file.BrokenPath}：{e.Message}");
            }

            try
            {
                file.SetAsideAsBroken();
            }
            catch (Exception e) when (IsFileError(e))
            {
                log($"无法另存损坏的存档：{e.Message}");
            }
        }

        bool Commit(Action<PlayerRecord> edit)
        {
            var previous = record;
            var next = record.Clone();
            edit(next);
            if (!Save(next))
            {
                return false;
            }

            if (earned != null)
            {
                foreach (var entry in next.Income.Where(entry => !previous.Income.ContainsKey(entry.Key)))
                {
                    earned(entry.Key, entry.Value);
                }
            }

            return true;
        }

        bool Save(PlayerRecord next)
        {
            var nextJson = next.ToJson();
            var text = GameJson.SerializeCompact(new SaveDocument
            {
                Record = new JRaw(nextJson),
                Settings = Settings,
                LastLevelId = LastLevelId,
                LastSeed = LastSeed,
                ActiveMatch = ActiveMatch
            });
            if (text != writtenText)
            {
                try
                {
                    file.Write(text);
                }
                catch (Exception e) when (IsFileError(e))
                {
                    log($"存档写入失败：{e.Message}");
                    return false;
                }

                writtenText = text;
            }

            record = next;

            // 第一次合并之前不写备份，免得存档损坏后用空数据盖掉自己名下的那一份。
            if (canWriteBackup && nextJson != backedUpText)
            {
                backup.Write(backupKey, nextJson);
                backedUpText = nextJson;
            }

            return true;
        }

        static bool IsFileError(Exception e) => e is IOException || e is UnauthorizedAccessException;

        /// <summary>存档文件的内容。Record 会备份，其余只留在本机。</summary>
        sealed class SaveDocument
        {
            [JsonProperty(Required = Required.Always)]
            public JToken Record { get; set; }

            [JsonProperty(Required = Required.Always)]
            public PlaySettings Settings { get; set; }

            [JsonProperty(Required = Required.Always)]
            public int LastLevelId { get; set; }

            [JsonProperty(Required = Required.Always)]
            public int LastSeed { get; set; }

            public ActiveMatch ActiveMatch { get; set; }
        }
    }
}
