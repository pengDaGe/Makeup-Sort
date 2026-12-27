using System.IO;
using MakeupSort.Runtime;
using UnityEditor;
using UnityEngine;

namespace MakeupSort.Editor
{
    /// <summary>编辑器里试玩用的菜单：切换语言、清除存档。下次进入播放模式生效。</summary>
    static class PlayModeMenu
    {
        const string English = "Makeup Sort/Language/English";
        const string Chinese = "Makeup Sort/Language/Simplified Chinese";

        [MenuItem(English)]
        static void UseEnglish() => EditorPrefs.SetString(GameApp.EditorLanguageKey, "en");

        [MenuItem(Chinese)]
        static void UseChinese() => EditorPrefs.SetString(GameApp.EditorLanguageKey, "zh-Hans");

        [MenuItem(English, true)]
        static bool CheckEnglish() => Check(English, "en");

        [MenuItem(Chinese, true)]
        static bool CheckChinese() => Check(Chinese, "zh-Hans");

        [MenuItem("Makeup Sort/Clear Save")]
        static void ClearSave()
        {
            foreach (var file in Directory.GetFiles(Application.persistentDataPath, "save.json*"))
            {
                File.Delete(file);
            }
        }

        static bool Check(string menu, string language)
        {
            Menu.SetChecked(menu, EditorPrefs.GetString(GameApp.EditorLanguageKey, "en") == language);
            return true;
        }
    }
}
