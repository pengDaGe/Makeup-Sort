using System.Linq;
using NUnit.Framework;

namespace MakeupSort.Core.Tests
{
    public sealed class GameProgressTests
    {
        [Test]
        public void NewGame_StartsAtLevelOneWithPaidLevelsLocked()
        {
            var progress = new GameProgress();

            Assert.That(progress.CurrentLevelId, Is.EqualTo(1));
            Assert.That(progress.GetStatus(1, false), Is.EqualTo(LevelStatus.Current));
            Assert.That(Enumerable.Range(2, 9).All(id => progress.GetStatus(id, false) == LevelStatus.Upcoming), Is.True);
            Assert.That(Enumerable.Range(11, 20).All(id => progress.GetStatus(id, false) == LevelStatus.PaidLocked), Is.True);
            Assert.That(Enumerable.Range(11, 20).All(id => progress.GetStatus(id, true) == LevelStatus.Upcoming), Is.True);
        }

        [Test]
        public void Clear_AdvancesAndReplayingAnOldLevelDoesNotGoBack()
        {
            var progress = new GameProgress();
            progress.Clear(1);
            progress.Clear(2);
            progress.Clear(1);

            Assert.That(progress.CurrentLevelId, Is.EqualTo(3));
            Assert.That(progress.GetStatus(1, false), Is.EqualTo(LevelStatus.Cleared));
            Assert.That(progress.GetStatus(3, false), Is.EqualTo(LevelStatus.Current));
            Assert.That(progress.GetStatus(4, false), Is.EqualTo(LevelStatus.Upcoming));
        }

        [Test]
        public void ClearingLevelTen_DoesNotOpenTheGate()
        {
            var progress = new GameProgress();
            for (var id = 1; id <= 10; id++)
            {
                progress.Clear(id);
            }

            Assert.That(progress.CurrentLevelId, Is.EqualTo(11));
            Assert.That(GameProgress.CanEnter(11, false), Is.False);
            Assert.That(progress.GetStatus(11, false), Is.EqualTo(LevelStatus.PaidLocked));
            Assert.That(progress.GetStatus(11, true), Is.EqualTo(LevelStatus.Current));
        }

        [Test]
        public void ClearingTheLastLevel_StaysThere()
        {
            var progress = new GameProgress();
            progress.Clear(30);

            Assert.That(progress.CurrentLevelId, Is.EqualTo(30));
            Assert.That(progress.GetStatus(30, true), Is.EqualTo(LevelStatus.Cleared));
        }
    }
}
