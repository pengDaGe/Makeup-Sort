#if UNITY_IOS
using System.IO;
using MakeupSort.Core;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace MakeupSort.Editor
{
    /// <summary>导出 Xcode 工程后加上 iCloud 键值存储和 App 内购买能力，声明应用支持的语言、桌面短名称和加密情况。</summary>
    static class IosPostBuild
    {
        const string EntitlementsFile = "MakeupSort.entitlements";

        [PostProcessBuild]
        static void Configure(BuildTarget target, string folder)
        {
            if (target != BuildTarget.iOS)
            {
                return;
            }

            var projectPath = PBXProject.GetPBXProjectPath(folder);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            var capabilities = new ProjectCapabilityManager(projectPath, EntitlementsFile, null, project.GetUnityMainTargetGuid());
            capabilities.AddiCloud(enableKeyValueStorage: true, enableiCloudDocument: false, enablecloudKit: false,
                addDefaultContainers: false, customContainers: null);
            capabilities.AddInAppPurchase();
            capabilities.WriteToFile();

            // 有了这一项，iPhone「设置」里才会出现本应用的语言选项。只列可以给玩家看的语言。
            var plistPath = Path.Combine(folder, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            var languages = plist.root.CreateArray("CFBundleLocalizations");
            foreach (var language in StringTable.ShippedLanguages)
            {
                languages.AddString(language);
            }

            // 完整主标题在桌面图标下放不下。
            plist.root.SetString("CFBundleDisplayName", "Makeup Sort");

            // 只用系统自带的 HTTPS，不需要出口合规文件。写明后每次上传不再询问。
            plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            plist.WriteToFile(plistPath);
        }
    }
}
#endif
