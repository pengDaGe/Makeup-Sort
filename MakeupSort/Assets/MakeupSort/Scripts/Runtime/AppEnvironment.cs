using System;
using System.IO;
using MakeupSort.Core;
using UnityEngine;

namespace MakeupSort.Runtime
{
    /// <summary>应用以外的依赖：存档目录、备份来源、商店、分析、安全区和系统语言。测试在载入场景之前替换。</summary>
    static class AppEnvironment
    {
        const string SaveFileName = "save.json";
        const string InstallIdFileName = "install-id.txt";

        /// <summary>为空时用正式的存档目录。</summary>
        public static string SaveFolder { get; set; }

        /// <summary>为空时用 iCloud。编辑器里没有 iCloud，等同于未登录。</summary>
        public static ICloudChannel Cloud { get; set; }

        /// <summary>为空时用平台商店。每次启动应用取一个新的。</summary>
        public static Func<ICoinStore> CreateStore { get; set; }

        /// <summary>为空时在调试包里写日志，正式包不记。</summary>
        public static AnalyticsSink Analytics { get; set; }

        /// <summary>用系统浏览器打开网页。</summary>
        public static Action<string> OpenUrl { get; set; } = Application.OpenURL;

        /// <summary>为空时用系统自带的加载指示。测试在载入场景之前替换。</summary>
        public static Action<bool> SetLoading { get; set; }

        /// <summary>屏幕安全区，像素。</summary>
        public static Func<Rect> SafeArea { get; set; } = () => Screen.safeArea;

        /// <summary>为空时用系统语言。</summary>
        public static string Language { get; set; }

        public static string PreferredLanguage => Language ?? GetSystemLanguage();

        public static PlayerSave OpenSave(EconomyConfig economy, ICloudChannel cloud, Action<string, long> earned)
        {
            var folder = SaveFolder ?? Application.persistentDataPath;
            Directory.CreateDirectory(folder);
            return new PlayerSave(new SaveFile(Path.Combine(folder, SaveFileName)), LoadInstallId(folder), economy, cloud, Debug.LogWarning, earned);
        }

        /// <summary>
        /// 本次安装的随机编号。不进整机备份，用旧手机的备份恢复新手机时，新手机会得到自己的编号。
        /// </summary>
        static string LoadInstallId(string folder)
        {
            var path = Path.Combine(folder, InstallIdFileName);
            try
            {
                if (File.Exists(path) && Guid.TryParse(File.ReadAllText(path), out var saved))
                {
                    return saved.ToString("N");
                }

                var created = Guid.NewGuid().ToString("N");
                File.WriteAllText(path, created);
#if UNITY_IOS && !UNITY_EDITOR
                UnityEngine.iOS.Device.SetNoBackupFlag(path);
#endif
                return created;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"安装编号读写失败，本次运行使用临时编号：{e.Message}");
                return Guid.NewGuid().ToString("N");
            }
        }

        static string GetSystemLanguage()
        {
#if UNITY_EDITOR
            return UnityEditor.EditorPrefs.GetString(GameApp.EditorLanguageKey, StringTable.SourceLanguage);
#elif UNITY_IOS
            return StringTable.Match(NativeBridge.GetPreferredLanguage(), StringTable.ShippedLanguages);
#else
            return StringTable.SourceLanguage;
#endif
        }
    }
}
