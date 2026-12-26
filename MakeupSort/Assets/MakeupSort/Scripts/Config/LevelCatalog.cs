using System;
using System.Collections.Generic;
using MakeupSort.Core;
using UnityEngine;

namespace MakeupSort.Runtime
{
    /// <summary>
    /// 随包关卡目录。只引用已入库的 30 关和色号表，未引用的候选盘不会进包。
    /// </summary>
    public sealed class LevelCatalog : ScriptableObject
    {
        [SerializeField] TextAsset shadeTable;
        [SerializeField] TextAsset[] levels = Array.Empty<TextAsset>();

        public int LevelCount => levels.Length;

        public LevelData LoadLevel(int levelId) => GameJson.Parse<LevelData>(levels[levelId - 1].text);

        public IReadOnlyList<ShadeDefinition> LoadShades() => GameJson.Parse<ShadeTable>(shadeTable.text).Shades;

#if UNITY_EDITOR
        public void SetSources(TextAsset shades, TextAsset[] levelFiles)
        {
            shadeTable = shades;
            levels = levelFiles;
        }
#endif
    }
}
