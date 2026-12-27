using UnityEngine;

namespace MakeupSort.Runtime
{
    /// <summary>
    /// 把子节点收进 iPhone 安全区，避开刘海、灵动岛和底部 Home Indicator。
    /// iPhone Duo 外屏竖放时，右侧整条属于状态区，页面因此靠左，和系统应用一致。
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        RectTransform rectTransform;
        Rect lastSafeArea;
        Vector2Int lastScreen;

        void OnEnable()
        {
            rectTransform = (RectTransform)transform;
            Apply();
        }

        void Update()
        {
            Apply();
        }

        void Apply()
        {
            if (rectTransform == null)
            {
                rectTransform = (RectTransform)transform;
            }

            var safe = AppEnvironment.SafeArea();
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (safe == lastSafeArea && screen == lastScreen)
            {
                return;
            }

            lastSafeArea = safe;
            lastScreen = screen;

            if (screen.x <= 0 || screen.y <= 0)
            {
                return;
            }

            var min = safe.position;
            var max = safe.position + safe.size;
            min.x /= screen.x;
            min.y /= screen.y;
            max.x /= screen.x;
            max.y /= screen.y;

            rectTransform.anchorMin = min;
            rectTransform.anchorMax = max;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
        }
    }
}
