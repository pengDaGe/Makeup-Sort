#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace MakeupSort.Runtime
{
    /// <summary>iOS 触觉反馈。编辑器里不做任何事。</summary>
    static class Haptics
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern void MakeupSortHapticImpact(int style);

        public static void Light() => MakeupSortHapticImpact(0);

        public static void Medium() => MakeupSortHapticImpact(1);
#else
        public static void Light()
        {
        }

        public static void Medium()
        {
        }
#endif
    }
}
