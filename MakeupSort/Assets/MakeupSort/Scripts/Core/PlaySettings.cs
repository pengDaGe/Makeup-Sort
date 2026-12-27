namespace MakeupSort.Core
{
    /// <summary>设置页里的开关，默认值见技术文档第 3.6 节。不影响规则结果，只存在本机，不备份。</summary>
    public sealed class PlaySettings
    {
        public bool sfxEnabled = true;
        public bool hapticsEnabled = true;
        public bool fastMoveEnabled;

        /// <summary>给口红图案加深色描边。关闭后图案仍在，只是变淡。</summary>
        public bool colorBlindAssistEnabled = true;
    }
}
