using UnityEngine;

namespace MakeupSort.Runtime
{
    /// <summary>系统自带的加载指示。购买从点下按钮到出结果之间显示，挡住重复点击。</summary>
    static class SystemLoading
    {
        static bool shown;

        public static void Set(bool visible)
        {
            if (shown == visible)
            {
                return;
            }

            shown = visible;
            if (AppEnvironment.SetLoading != null)
            {
                AppEnvironment.SetLoading(visible);
                return;
            }

#if UNITY_IOS && !UNITY_EDITOR
            if (visible)
            {
                Handheld.SetActivityIndicatorStyle(UnityEngine.iOS.ActivityIndicatorStyle.Large);
                Handheld.StartActivityIndicator();
            }
            else
            {
                Handheld.StopActivityIndicator();
            }
#endif
        }
    }
}
