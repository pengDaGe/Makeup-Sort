using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MakeupSort.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MakeupSort.Runtime.Tests
{
    /// <summary>各测试共用的开场：载入 Boot 场景，等启动页走完。存档放在临时目录，不碰试玩用的存档。</summary>
    static class BootScene
    {
        static readonly string SaveFolder = Path.Combine(Path.GetTempPath(), "MakeupSortPlayTests");

        public static GameApp App { get; private set; }

        public static FakeCloud Cloud { get; private set; }

        /// <summary>批处理模式默认是横屏，按钮会落到屏幕外，这里固定成竖屏像素尺寸。默认是 iPhone 17。</summary>
        public static IEnumerator OpenHome(int width = 1206, int height = 2622, string language = "en")
        {
            if (Directory.Exists(SaveFolder))
            {
                Directory.Delete(SaveFolder, true);
            }

            Cloud = new FakeCloud();
            AppEnvironment.Language = language;
            yield return Relaunch(width, height);
        }

        /// <summary>保留存档重新启动，相当于杀掉应用再打开。</summary>
        public static IEnumerator Relaunch(int width = 1206, int height = 2622)
        {
            AppEnvironment.SaveFolder = SaveFolder;
            AppEnvironment.Cloud = Cloud;
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)width, (uint)height, "iPhone");
#endif
            SceneManager.LoadScene("Boot");
            yield return null;
            yield return null;
            App = Object.FindAnyObjectByType<GameApp>();
            while (App.Current != App.Home)
            {
                yield return null;
            }

            yield return WaitForPage();
        }

        /// <summary>直接记录通关，按真实难度发奖。解锁弹层默认当作已经看过，免得挡住其他测试。</summary>
        public static void ClearThrough(int levelId, bool unlocksSeen = true)
        {
            var catalog = Resources.FindObjectsOfTypeAll<LevelCatalog>().Single();
            for (var id = 1; id <= levelId; id++)
            {
                App.Save.RecordWin(id, catalog.LoadLevel(id).Difficulty);
                if (unlocksSeen && Milestones.LevelIds.Contains(id))
                {
                    App.Save.MarkUnlockSeen(id);
                }
            }
        }

        public static IEnumerator OpenLevel(int levelId, int width = 1206, int height = 2622)
        {
            yield return OpenHome(width, height);
            ClearThrough(levelId - 1);
            App.OpenLevel(levelId);
            yield return WaitForPage();
        }

        /// <summary>等页面淡入结束，开始接收点击。</summary>
        public static IEnumerator WaitForPage()
        {
            var group = App.Current.GetComponent<CanvasGroup>();
            while (!group.blocksRaycasts)
            {
                yield return null;
            }
        }
    }

    /// <summary>可以从测试里塞入其他设备数据的备份。</summary>
    sealed class FakeCloud : ICloudChannel
    {
        bool changed;

        public Dictionary<string, string> Values { get; } = new Dictionary<string, string>();

        public IReadOnlyDictionary<string, string> ReadAll() => new Dictionary<string, string>(Values);

        public void Write(string key, string value) => Values[key] = value;

        public void Receive(string key, string value)
        {
            Values[key] = value;
            changed = true;
        }

        public bool TakeChanged()
        {
            var result = changed;
            changed = false;
            return result;
        }
    }
}
