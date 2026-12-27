using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MakeupSort.LevelTools;
using NUnit.Framework;

namespace MakeupSort.Core.Tests
{
    /// <summary>本机存档、金币账本和备份合并，对应技术文档第 11.3 节。</summary>
    public sealed class PlayerSaveTests
    {
        const string EconomyPath = "Assets/MakeupSort/Config/economy.json";

        readonly List<string> logs = new List<string>();
        readonly Dictionary<PlayerSave, FakeBackup> stores = new Dictionary<PlayerSave, FakeBackup>();
        string folder;
        FakeBackup cloud;

        [SetUp]
        public void CreateFolder()
        {
            folder = Path.Combine(Path.GetTempPath(), "MakeupSortSaveTests");
            DeleteFolder();
            Directory.CreateDirectory(folder);
            cloud = new FakeBackup();
            logs.Clear();
        }

        [TearDown]
        public void DeleteFolder()
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public void NewSave_StartsAtLevelOneWithStartCoins()
        {
            var save = Open("a");

            Assert.That(save.Balance, Is.EqualTo(300));
            Assert.That(save.CurrentLevelId, Is.EqualTo(1));
            Assert.That(save.GetStatus(1), Is.EqualTo(LevelStatus.Current));
            Assert.That(Enumerable.Range(2, 29).All(id => save.GetStatus(id) == LevelStatus.Upcoming), Is.True);
            Assert.That(save.CanEnter(2), Is.False);
        }

        /// <summary>M3、M14：不花钱能依次进入全部 30 关，余额与产品文档第 11.4 节一致。</summary>
        [Test]
        public void ClearingEveryLevel_NeverHitsAGateAndPaysTheDocumentedCoins()
        {
            var save = Open("a");
            var balances = new Dictionary<int, long>();
            for (var id = 1; id <= LevelCurve.LevelCount; id++)
            {
                Assert.That(save.CanEnter(id), Is.True, $"第 {id} 关");
                save.RecordWin(id, LevelLibrary.LoadLevel(id).Difficulty);
                balances[id] = save.Balance;
            }

            Assert.That(balances[10], Is.EqualTo(730));
            Assert.That(balances[20], Is.EqualTo(1140));
            Assert.That(balances[30], Is.EqualTo(1550));
            Assert.That(save.CurrentLevelId, Is.EqualTo(30));
            Assert.That(save.GetStatus(30), Is.EqualTo(LevelStatus.Cleared));
        }

        [Test]
        public void Win_ReportsRewardOnceAndReplayPaysNothing()
        {
            var save = Open("a");
            ClearThrough(save, 9);
            Assert.That(save.GetPendingReward(10, "Hard"), Is.EqualTo(50));
            Assert.That(save.HasPendingMilestone(10), Is.True);

            var first = save.RecordWin(10, "Hard");
            Assert.That((first.Coins, first.MilestoneCoins), Is.EqualTo((50L, 100L)));
            var balance = save.Balance;

            var replay = save.RecordWin(10, "Hard");
            save.RecordWin(1, "Normal");
            Assert.That((replay.Coins, replay.MilestoneCoins), Is.EqualTo((0L, 0L)));
            Assert.That(save.Balance, Is.EqualTo(balance));
            Assert.That(save.CurrentLevelId, Is.EqualTo(11), "重玩旧关不会后退。");
            Assert.That(save.GetPendingReward(10, "Hard"), Is.Zero);
            Assert.That(save.HasPendingMilestone(10), Is.False);
        }

        /// <summary>T9、M5：重新打开后进度、金币、提示记录和设置都在。</summary>
        [Test]
        public void Reopen_RestoresEverything()
        {
            var save = Open("a");
            ClearThrough(save, 3);
            save.TrySpend(40);
            save.MarkHintSeen("hint.level1");
            save.Settings.sfxEnabled = false;
            save.RememberLevel(4, 400123);

            cloud = new FakeBackup();
            var reopened = Open("a");
            Assert.That(reopened.CurrentLevelId, Is.EqualTo(4));
            Assert.That(reopened.Balance, Is.EqualTo(300 + 60 + 50 - 40));
            Assert.That(reopened.HasSeenHint("hint.level1"), Is.True);
            Assert.That(reopened.HasSeenHint("hint.level2"), Is.False);
            Assert.That(reopened.Settings.sfxEnabled, Is.False);
            Assert.That((reopened.LastLevelId, reopened.LastSeed), Is.EqualTo((4, 400123)));
        }

        [Test]
        public void ToolUse_SpendsFreeUseThenCoinsAndKeepsTheMatch()
        {
            var save = Open("a");
            var match = new ActiveMatch
            {
                LevelId = 4,
                Boxes = new[] { new[] { 1, 2 }, new[] { 2, 1 }, Array.Empty<int>() },
                Hidden = Array.Empty<int>(),
                History = Array.Empty<MatchStep>(),
                Undo = Array.Empty<MatchBoard>(),
                HintFrom = -1,
                HintTo = -1
            };

            Assert.That(save.GetToolPrice("undo", 0), Is.Zero);
            Assert.That(save.TryUseTool("undo", 0, match), Is.True);
            Assert.That(save.Balance, Is.EqualTo(300));
            Assert.That(save.HasFreeTool("undo"), Is.False);

            var reopened = Open("a");
            Assert.That(reopened.ActiveMatch.LevelId, Is.EqualTo(4));
            Assert.That(reopened.GetToolPrice("undo", 0), Is.EqualTo(40));
            Assert.That(reopened.TryUseTool("undo", 0, match), Is.True);
            Assert.That(reopened.Balance, Is.EqualTo(260));

            reopened.RecordWin(4, "Normal");
            Assert.That(Open("a").ActiveMatch, Is.Null);
        }

        [Test]
        public void SameTransaction_IsCreditedOnce()
        {
            var save = Open("a");

            Assert.That(save.TryAddIncome("iap:1000", 500), Is.True);
            Assert.That(save.TryAddIncome("iap:1000", 500), Is.True);
            Assert.That(save.Balance, Is.EqualTo(800));
        }

        /// <summary>M15：余额不足时拒绝，账目不变。</summary>
        [Test]
        public void Spending_NeverGoesBelowZero()
        {
            var save = Open("a");

            Assert.That(save.TrySpend(301), Is.False);
            Assert.That(save.TryBuyCosmetic(Cosmetic.Get("box_rose_gold")), Is.False);
            Assert.That(save.Balance, Is.EqualTo(300));
            Assert.That(save.TryAddIncome("test", 200), Is.True);
            Assert.That(save.TrySpend(200), Is.True);
            Assert.That(save.TryBuyCosmetic(Cosmetic.Get("box_champagne")), Is.True);
            Assert.That(save.TryBuyCosmetic(Cosmetic.Get("box_champagne")), Is.True, "已经拥有，不再扣款。");
            Assert.That(save.Balance, Is.Zero);
            Assert.That(save.TrySpend(1), Is.False);
        }

        [Test]
        public void FailedWrite_KeepsTheOldState()
        {
            var save = Open("a");

            // 目录没了，写盘必然失败。
            Directory.Delete(folder, true);
            Assert.That(save.TrySpend(100), Is.False);
            Assert.That(save.TryAddIncome("iap:1", 500), Is.False);
            Assert.That(save.RecordWin(1, "Normal").Coins, Is.Zero);
            Assert.That(save.Balance, Is.EqualTo(300));
            Assert.That(save.CurrentLevelId, Is.EqualTo(1));
            Assert.That(logs, Is.Not.Empty);

            Directory.CreateDirectory(folder);
            Assert.That(save.RecordWin(1, "Normal").Coins, Is.EqualTo(20), "恢复后可以重试。");
        }

        [TestCase("{\"record\":{\"schemaVersion\":1,\"inco")]
        [TestCase("")]
        [TestCase("{\"record\":{\"schemaVersion\":1,\"income\":{\"start\":-5}},\"settings\":{},\"lastLevelId\":0,\"lastSeed\":0}")]
        public void BrokenSave_IsKeptAsideAndRecoveredFromTheBackup(string broken)
        {
            ClearThrough(Open("a"), 5);
            File.WriteAllText(SavePath("a"), broken);

            var save = Open("a");
            Assert.That(save.CurrentLevelId, Is.EqualTo(6));
            Assert.That(save.Balance, Is.EqualTo(500));
            Assert.That(File.ReadAllText(SavePath("a") + ".broken"), Is.EqualTo(broken));
            Assert.That(logs, Is.Not.Empty);
        }

        /// <summary>重装后是新存档和新编号，与旧备份合并后开局赠送和通关奖励都不重复。</summary>
        [Test]
        public void Reinstall_RestoresProgressWithoutPayingTwice()
        {
            var old = Open("old");
            ClearThrough(old, 10);
            old.TrySpend(200);

            var fresh = new FakeBackup();
            var save = Open("new", fresh);
            save.RecordWin(1, "Normal");
            Assert.That(save.Balance, Is.EqualTo(320), "云端数据还没到。");

            fresh.CopyFrom(cloud);
            Assert.That(save.Sync(), Is.True);
            Assert.That(save.CurrentLevelId, Is.EqualTo(11));
            Assert.That(save.Balance, Is.EqualTo(300 + 10 * 20 + 50 + 50 + 100 - 200));
            Assert.That(save.Sync(), Is.False, "再合并一次没有变化。");
        }

        /// <summary>两台设备离线超支后余额为 0，之后买 500 就正好是 500。</summary>
        [Test]
        public void OfflineOverspend_EndsAtZeroAndLaterCoinsAreKept()
        {
            var a = Open("a", new FakeBackup());
            var b = Open("b", new FakeBackup());
            a.TrySpend(300);
            b.TrySpend(250);

            Exchange(a, b);
            Assert.That((a.Balance, b.Balance), Is.EqualTo((0L, 0L)));
            Assert.That(a.TryAddIncome("iap:7", 500), Is.True);
            Exchange(a, b);
            Assert.That((a.Balance, b.Balance), Is.EqualTo((500L, 500L)));
        }

        [Test]
        public void SameCosmeticOnTwoDevices_IsChargedOnceAtTheLowerPrice()
        {
            var a = Open("a", new FakeBackup());
            var b = Open("b", new FakeBackup());
            a.TryBuyCosmetic(Cosmetic.Get("box_champagne"));
            b.Economy.Cosmetics["box_champagne"] = 280;
            b.TryBuyCosmetic(Cosmetic.Get("box_champagne"));

            Exchange(a, b);
            Assert.That((a.Balance, b.Balance), Is.EqualTo((20L, 20L)));
        }

        /// <summary>M5、M20：买下就换上，换回默认款不丢；没买的换不上；重开后都还在。</summary>
        [Test]
        public void Cosmetics_AreEquippedOnPurchaseAndKeptAfterRelaunch()
        {
            var save = Open("a");
            var champagne = Cosmetic.Get("box_champagne");
            Assert.That(save.GetEquipped(Cosmetic.BoxSlot).Id, Is.EqualTo("box_classic"));
            Assert.That(save.TryEquip(champagne), Is.False);
            Assert.That(save.TryBuyCosmetic(champagne), Is.True);
            Assert.That(save.GetEquipped(Cosmetic.BoxSlot), Is.SameAs(champagne));
            Assert.That(Open("a").GetEquipped(Cosmetic.BoxSlot), Is.SameAs(champagne));

            Assert.That(save.TryEquip(Cosmetic.Get("box_classic")), Is.True);
            var reopened = Open("a");
            Assert.That(reopened.GetEquipped(Cosmetic.BoxSlot).Id, Is.EqualTo("box_classic"));
            Assert.That(reopened.OwnsCosmetic(champagne), Is.True);
        }

        /// <summary>M18：高透收纳盒通关第 5 关获得，不能用金币买；每个里程碑只提示一次。</summary>
        [Test]
        public void Milestones_UnlockOnceAndGiveTheClearBox()
        {
            var save = Open("a");
            var clear = Cosmetic.Get("box_clear");
            ClearThrough(save, 4);
            Assert.That(save.OwnsCosmetic(clear), Is.False);
            Assert.That(save.TryBuyCosmetic(clear), Is.False);
            Assert.That(Milestones.LevelIds.Where(save.IsUnlocked), Is.EqualTo(new[] { 3 }));

            ClearThrough(save, 20);
            Assert.That(save.TryEquip(clear), Is.True);
            Assert.That(Milestones.LevelIds.Where(save.HasUnseenUnlock), Is.EqualTo(new[] { 3, 5, 10, 20 }));
            Assert.That(save.HasUnseenUnlock(4), Is.False);
            save.MarkUnlockSeen(5);
            save.RecordWin(5, "Normal");
            Assert.That(Milestones.LevelIds.Where(Open("a").HasUnseenUnlock), Is.EqualTo(new[] { 3, 10, 20 }));
        }

        /// <summary>M21：重装后找回物品和外观；另一台设备已经自己选过外观时，不被备份改掉。</summary>
        [Test]
        public void Backup_RestoresCosmeticsButKeepsTheLocalChoice()
        {
            var old = Open("old");
            ClearThrough(old, 5);
            old.TryBuyCosmetic(Cosmetic.Get("box_champagne"));

            var fresh = Open("fresh");
            Assert.That(fresh.GetEquipped(Cosmetic.BoxSlot).Id, Is.EqualTo("box_champagne"));
            Assert.That(fresh.IsUnlocked(Milestones.BrushHolder), Is.True);

            fresh.TryEquip(Cosmetic.Get("box_clear"));
            old.Sync();
            fresh.Sync();
            Assert.That(old.GetEquipped(Cosmetic.BoxSlot).Id, Is.EqualTo("box_champagne"));
            Assert.That(fresh.GetEquipped(Cosmetic.BoxSlot).Id, Is.EqualTo("box_clear"));
            Assert.That(old.Sync() || fresh.Sync(), Is.False, "再次合并不应有变化。");
        }

        [Test]
        public void Merge_IgnoresOrderAndRepetition()
        {
            var a = Record(r =>
            {
                r.ClearedLevelIds.UnionWith(new[] { 1, 2 });
                r.Income["start"] = 300;
                r.Income["level:1"] = 20;
                r.Spent["a"] = 320;
                r.OwnedCosmetics["x"] = 0;
            });
            var b = Record(r =>
            {
                r.ClearedLevelIds.UnionWith(new[] { 1, 2, 3 });
                r.TutorialHintSeen.Add("hint.level1");
                r.Income["start"] = 300;
                r.Income["level:1"] = 25;
                r.Spent["a"] = 100;
                r.Spent["b"] = 280;
            });
            var c = Record(r =>
            {
                r.UsedFreeTools.Add("undo");
                r.Income["start"] = 300;
                r.Spent["c"] = 10;
                r.OwnedCosmetics["x"] = 5;
            });

            var expected = BackupMerge.Merge(new[] { a, b, c });
            Assert.That(expected.ClearedLevelIds, Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(expected.Income["level:1"], Is.EqualTo(25));
            Assert.That(expected.Spent["a"], Is.EqualTo(320));
            Assert.That(expected.Balance, Is.Zero);
            foreach (var order in new[] { new[] { a, c, b }, new[] { b, a, c }, new[] { b, c, a }, new[] { c, a, b }, new[] { c, b, a } })
            {
                Assert.That(BackupMerge.Merge(order).ToJson(), Is.EqualTo(expected.ToJson()));
            }

            Assert.That(BackupMerge.Merge(new[] { expected, b, expected, a, c }).ToJson(), Is.EqualTo(expected.ToJson()));
        }

        /// <summary>更高版本或损坏的备份都跳过，本机数据不变。自己名下的更高版本也不改写。</summary>
        [Test]
        public void NewerOrBrokenBackups_AreSkippedAndNotOverwritten()
        {
            const string newer = "{\"schemaVersion\":2,\"income\":\"changed\"}";
            cloud.Values["save:a"] = newer;
            cloud.Values["save:b"] = "not json";
            cloud.Values["save:c"] = "{\"income\":{\"gift\":999}}";
            cloud.Values["other"] = "{\"schemaVersion\":1,\"income\":{\"gift\":999}}";

            var save = Open("a");
            save.RecordWin(1, "Normal");
            Assert.That(save.Balance, Is.EqualTo(320));
            Assert.That(cloud.Values["save:a"], Is.EqualTo(newer));
            Assert.That(logs.Count, Is.EqualTo(3));
        }

        [Test]
        public void Backup_IsWrittenOnlyWhenItChanges()
        {
            var save = Open("a");
            Assert.That(cloud.WriteCount, Is.EqualTo(1));
            save.Settings.hapticsEnabled = false;
            save.SaveLocalState();
            save.Sync();
            Assert.That(cloud.WriteCount, Is.EqualTo(1), "设置不备份，没有变化也不重写。");
            Assert.That(cloud.Values["save:a"], Does.Not.Contain("hapticsEnabled"));

            save.RecordWin(1, "Normal");
            Assert.That(cloud.WriteCount, Is.EqualTo(2));
        }

        static void ClearThrough(PlayerSave save, int levelId)
        {
            for (var id = 1; id <= levelId; id++)
            {
                save.RecordWin(id, "Normal");
            }
        }

        /// <summary>两台设备互相收到对方的备份，来回一次后应当稳定。</summary>
        void Exchange(PlayerSave a, PlayerSave b)
        {
            stores[a].CopyFrom(stores[b]);
            a.Sync();
            stores[b].CopyFrom(stores[a]);
            b.Sync();
            stores[a].CopyFrom(stores[b]);
            Assert.That(a.Sync(), Is.False);
        }

        /// <summary>M21：同一笔交易只入账一次，重新打开存档后也一样。</summary>
        [Test]
        public void Purchase_IsCreditedOncePerTransaction()
        {
            var save = Open("a");
            Assert.That(save.TryAddPurchase("t1", 500, out var credited), Is.True);
            Assert.That(credited, Is.EqualTo(500));

            save = Open("a");
            Assert.That(save.TryAddPurchase("t1", 500, out credited), Is.True, "已经入账，可以确认。");
            Assert.That(credited, Is.Zero);
            Assert.That(save.TryAddPurchase("t2", 500, out credited), Is.True);
            Assert.That(save.Balance, Is.EqualTo(1300));
        }

        [Test]
        public void Purchase_ThatCannotBeSavedIsNotCredited()
        {
            var save = Open("a");
            var path = SavePath("a");
            File.Delete(path);
            Directory.CreateDirectory(path);

            Assert.That(save.TryAddPurchase("t1", 500, out var credited), Is.False);
            Assert.That(credited, Is.Zero);
            Assert.That(save.Balance, Is.EqualTo(300));

            Directory.Delete(path);
            Assert.That(save.TryAddPurchase("t1", 500, out credited), Is.True);
            Assert.That(save.Balance, Is.EqualTo(800));
        }

        /// <summary>收入事件只报本机新赚的，从备份合并来的不报。</summary>
        [Test]
        public void Earned_ReportsNewLocalIncomeOnly()
        {
            var a = Open("a");
            a.TryAddPurchase("t1", 500, out _);
            a.RecordWin(1, LevelLibrary.LoadLevel(1).Difficulty);
            a.Sync();

            var earned = new List<string>();
            var b = Open("b", earned: (id, _) => earned.Add(id));
            b.Sync();
            Assert.That(b.Balance, Is.EqualTo(a.Balance));
            Assert.That(earned, Has.None.StartsWith("iap:").And.None.StartsWith("level:"));

            earned.Clear();
            b.TryAddPurchase("t2", 500, out _);
            b.TryAddPurchase("t2", 500, out _);
            Assert.That(earned, Is.EqualTo(new[] { "iap:t2" }));
        }

        static PlayerRecord Record(System.Action<PlayerRecord> fill)
        {
            var record = new PlayerRecord();
            fill(record);
            return record;
        }

        string SavePath(string installId) => Path.Combine(folder, installId + ".json");

        PlayerSave Open(string installId, FakeBackup backup = null, Action<string, long> earned = null)
        {
            var economy = GameJson.Parse<EconomyConfig>(File.ReadAllText(EconomyPath));
            var save = new PlayerSave(new SaveFile(SavePath(installId)), installId, economy, backup ?? cloud, logs.Add, earned);
            stores[save] = backup ?? cloud;
            return save;
        }

        sealed class FakeBackup : IBackupStore
        {
            public Dictionary<string, string> Values { get; } = new Dictionary<string, string>();

            public int WriteCount { get; private set; }

            public IReadOnlyDictionary<string, string> ReadAll() => new Dictionary<string, string>(Values);

            public void Write(string key, string value)
            {
                Values[key] = value;
                WriteCount++;
            }

            public void CopyFrom(FakeBackup other)
            {
                foreach (var pair in other.Values)
                {
                    Values[pair.Key] = pair.Value;
                }
            }
        }
    }
}
