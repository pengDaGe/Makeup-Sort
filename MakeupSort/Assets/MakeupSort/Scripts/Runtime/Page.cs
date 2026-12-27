using UnityEngine;

namespace MakeupSort.Runtime
{
    /// <summary>一张整页界面。同一时刻只有一页处于激活状态，由 GameApp 切换。</summary>
    public abstract class Page : MonoBehaviour
    {
        CanvasGroup group;

        internal static T Create<T>(Transform parent) where T : Page
        {
            var rect = UiKit.AddRect(parent, typeof(T).Name);
            UiKit.Stretch(rect);
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            var page = rect.gameObject.AddComponent<T>();
            page.group = group;
            rect.gameObject.SetActive(false);
            return page;
        }

        /// <summary>淡入。淡入期间不收点击，免得连点两次返回时误触下一页同位置的按钮。</summary>
        internal void Open()
        {
            gameObject.SetActive(true);
            group.blocksRaycasts = false;
            OnOpen();
            StartCoroutine(Motion.Run(0f, MotionSpec.PageFadeSeconds, t =>
            {
                group.alpha = t;
                group.blocksRaycasts = t >= 1f;
            }));
        }

        internal void Close()
        {
            OnClose();
            gameObject.SetActive(false);
        }

        /// <summary>每次显示时调用，包括从上层页面返回。</summary>
        protected virtual void OnOpen()
        {
        }

        /// <summary>页面正在显示时，备份带来了新的进度或金币。</summary>
        internal virtual void OnSaveChanged()
        {
        }

        protected virtual void OnClose()
        {
        }
    }
}
