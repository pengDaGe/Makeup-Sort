using System.Collections.Generic;
using MakeupSort.Core;

namespace MakeupSort.Runtime
{
    /// <summary>会从外部收到新数据的备份来源。</summary>
    interface ICloudChannel : IBackupStore
    {
        /// <summary>自上次调用以来，是否收到过其他设备的改动。</summary>
        bool TakeChanged();
    }

    /// <summary>没有备份可用，例如在编辑器里。</summary>
    sealed class NoCloud : ICloudChannel
    {
        public IReadOnlyDictionary<string, string> ReadAll() => new Dictionary<string, string>();

        public void Write(string key, string value)
        {
        }

        public bool TakeChanged() => false;
    }

#if UNITY_IOS && !UNITY_EDITOR
    /// <summary>iCloud 键值存储。没登录或断网时系统只保留本机缓存，这里不需要区分。</summary>
    sealed class ICloudStore : ICloudChannel
    {
        public ICloudStore() => NativeBridge.StartCloud();

        public IReadOnlyDictionary<string, string> ReadAll() =>
            GameJson.Parse<Dictionary<string, string>>(NativeBridge.ReadCloud(PlayerSave.BackupKeyPrefix));

        public void Write(string key, string value) => NativeBridge.WriteCloud(key, value);

        public bool TakeChanged() => NativeBridge.TakeCloudChanged();
    }
#endif
}
