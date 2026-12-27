#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;

namespace MakeupSort.Runtime
{
    /// <summary>Plugins/iOS/MakeupSortCloud.mm 的入口。返回的字符串由 IL2CPP 释放。</summary>
    static class NativeBridge
    {
        [DllImport("__Internal")]
        static extern void MakeupSortCloudStart();

        [DllImport("__Internal")]
        static extern string MakeupSortCloudRead(string prefix);

        [DllImport("__Internal")]
        static extern void MakeupSortCloudWrite(string key, string value);

        [DllImport("__Internal")]
        static extern int MakeupSortCloudTakeChanged();

        [DllImport("__Internal")]
        static extern string MakeupSortPreferredLanguage();

        public static void StartCloud() => MakeupSortCloudStart();

        /// <summary>指定前缀的全部键值，JSON 对象。</summary>
        public static string ReadCloud(string prefix) => MakeupSortCloudRead(prefix);

        public static void WriteCloud(string key, string value) => MakeupSortCloudWrite(key, value);

        public static bool TakeCloudChanged() => MakeupSortCloudTakeChanged() != 0;

        public static string GetPreferredLanguage() => MakeupSortPreferredLanguage();
    }
}
#endif
