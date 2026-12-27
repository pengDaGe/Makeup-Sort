using System;
using System.Collections.Generic;
using MakeupSort.Core;
using UnityEngine;

namespace MakeupSort.Runtime
{
    /// <summary>
    /// 随包数据目录。只引用已入库的 30 关和各配置表，未引用的候选盘不会进包。
    /// </summary>
    public sealed class LevelCatalog : ScriptableObject
    {
        [SerializeField] TextAsset shadeTable;
        [SerializeField] TextAsset economy;
        [SerializeField] TextAsset strings;
        [SerializeField] TextAsset[] levels = Array.Empty<TextAsset>();

        public int LevelCount => levels.Length;

        public LevelData LoadLevel(int levelId) => GameJson.Parse<LevelData>(levels[levelId - 1].text);

        public IReadOnlyList<ShadeDefinition> LoadShades() => GameJson.Parse<ShadeTable>(shadeTable.text).Shades;

        public EconomyConfig LoadEconomy() => GameJson.Parse<EconomyConfig>(economy.text);

        public StringTable LoadStrings(string preferredLanguage) =>
            new StringTable(strings.text, preferredLanguage, id => Debug.LogError($"文案 {id} 缺少 {preferredLanguage} 译文。"));

#if UNITY_EDITOR
        public void SetSources(TextAsset shades, TextAsset economyFile, TextAsset stringsFile, TextAsset[] levelFiles)
        {
            shadeTable = shades;
            economy = economyFile;
            strings = stringsFile;
            levels = levelFiles;
        }
#endif
    }
}
