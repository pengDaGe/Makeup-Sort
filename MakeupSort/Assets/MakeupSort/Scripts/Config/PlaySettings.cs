using System;

namespace MakeupSort.Runtime
{
    /// <summary>
    /// 影响关卡页表现的设置项，默认值见技术文档第 3.6 节。不影响规则结果。
    /// 目前在 LevelPage 的 Inspector 里调试，设置页和存档分别在里程碑 6、7 接上。
    /// </summary>
    [Serializable]
    public sealed class PlaySettings
    {
        public bool sfxEnabled = true;
        public bool hapticsEnabled = true;
        public bool fastMoveEnabled;
    }
}
