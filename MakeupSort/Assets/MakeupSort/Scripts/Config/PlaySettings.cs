using System;

namespace MakeupSort.Runtime
{
    /// <summary>设置页里的开关，默认值见技术文档第 3.6 节。不影响规则结果。存档在里程碑 7 接上。</summary>
    [Serializable]
    public sealed class PlaySettings
    {
        public bool sfxEnabled = true;
        public bool hapticsEnabled = true;
        public bool fastMoveEnabled;

        /// <summary>给口红图案加深色描边。关闭后图案仍在，只是变淡。</summary>
        public bool colorBlindAssistEnabled = true;
    }
}
