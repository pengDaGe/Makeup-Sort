using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>顶栏下方的一条短提示，盖在所有页面上，几秒后消失。不挡点击。</summary>
    public sealed class Toast : MonoBehaviour
    {
        const float Seconds = 3.5f;
        const float MaxTextWidth = 300f;
        const float PaddingX = 18f;
        const float PaddingY = 11f;

        CanvasGroup group;
        Text label;

        /// <summary>正在显示的文字，没有时为空字符串。</summary>
        public string Message => label.text;

        internal static Toast Create(Transform parent, UiContext ui)
        {
            var rect = UiKit.AddRect(parent, "Toast");
            var toast = rect.gameObject.AddComponent<Toast>();
            toast.group = rect.gameObject.AddComponent<CanvasGroup>();
            toast.group.blocksRaycasts = false;
            toast.group.alpha = 0f;
            UiKit.AddShadow(rect, ui.Skin, 18f, 4f);
            UiKit.AddPanel(rect, "Panel", ui.Skin, UiColors.Panel, 18f);
            toast.label = UiKit.AddText(rect, "Label", ui.Skin.bodyFont, 15, UiColors.TextPrimary);
            UiKit.Place(toast.label.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MaxTextWidth, 0f));
            return toast;
        }

        internal void Show(string message)
        {
            label.text = message;
            var width = Mathf.Min(MaxTextWidth, Mathf.Ceil(label.preferredWidth));
            label.rectTransform.sizeDelta = new Vector2(width, 0f);
            UiKit.Place((RectTransform)transform, new Vector2(0.5f, 1f), new Vector2(0f, -60f),
                new Vector2(width + 2f * PaddingX, Mathf.Ceil(label.preferredHeight) + 2f * PaddingY));
            StopAllCoroutines();
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            yield return Motion.Run(0f, MotionSpec.PageFadeSeconds, t => group.alpha = t);
            yield return new WaitForSeconds(Seconds);
            yield return Motion.Run(0f, MotionSpec.PopupCloseSeconds, t => group.alpha = 1f - t);
            label.text = "";
        }
    }
}
