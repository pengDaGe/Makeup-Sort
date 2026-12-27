using UnityEngine;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>
    /// 带三态外观的按钮。缩放只作用于 Body，点击范围不变。
    /// Normal 有厚度和投影，Pressed 收起投影并缩到 0.95，Disabled 变冷灰并降到 40%。
    /// </summary>
    public sealed class PressButton : Button
    {
        const float PressedScale = 0.95f; // 锁定
        const float DisabledAlpha = 0.4f; // 锁定
        const float LabelPadding = 8f;
        const float EdgeDrop = 2.5f;

        CanvasGroup group;
        Image face;
        Image edge;
        Image shadow;
        Color faceColor;
        Text label;
        Color labelColor;

        public RectTransform Body { get; private set; }

        /// <summary>为 false 时，不可点状态的外观由使用者自己画。</summary>
        internal bool DimsWhenDisabled { get; set; } = true;

        internal static PressButton Create(Transform parent, string name)
        {
            var hitArea = UiKit.AddImage(parent, name, Color.clear, null, true);
            var button = hitArea.gameObject.AddComponent<PressButton>();
            button.transition = Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.Body = UiKit.AddRect(hitArea.transform, "Body");
            UiKit.Stretch(button.Body);
            button.group = button.Body.gameObject.AddComponent<CanvasGroup>();
            button.group.blocksRaycasts = false;
            return button;
        }

        /// <summary>画按钮面。hasDepth 为 true 时加厚度和投影。</summary>
        internal Image AddFace(GameSkin skin, Color color, float radius, bool hasDepth)
        {
            faceColor = color;
            if (hasDepth)
            {
                shadow = UiKit.AddShadow(Body, skin, radius, 4f);
                edge = UiKit.AddPanel(Body, "Edge", skin, UiKit.Darken(color, 0.82f), radius);
            }

            face = UiKit.AddPanel(Body, "Face", skin, color, radius);
            Refresh(false);
            return face;
        }

        /// <summary>按钮文字。不可点时改用深色，白字在冷灰底上看不清。</summary>
        internal Text AddLabel(Font font, string text, Color color)
        {
            labelColor = color;
            label = UiKit.AddText(Body, "Label", font, 17, color);
            label.text = text;
            UiKit.Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(LabelPadding, 0f);
            label.rectTransform.offsetMax = new Vector2(-LabelPadding, 0f);
            UiKit.AllowShrink(label);
            return label;
        }

        internal void SetFaceColor(Color color)
        {
            faceColor = color;
            face.color = color;
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (Body != null)
            {
                Refresh(state == SelectionState.Pressed);
            }
        }

        void Refresh(bool pressed)
        {
            var disabled = !interactable && DimsWhenDisabled;
            Body.localScale = Vector3.one * (pressed ? PressedScale : 1f);
            group.alpha = disabled ? DisabledAlpha : 1f;
            if (face != null)
            {
                face.color = disabled ? UiColors.DisabledFace : faceColor;
            }

            if (label != null)
            {
                label.color = disabled ? UiColors.TextPrimary : labelColor;
            }

            if (edge != null)
            {
                var raised = !pressed && !disabled;
                shadow.enabled = raised;
                edge.enabled = raised;
                edge.rectTransform.anchoredPosition = Vector2.down * EdgeDrop;
            }
        }
    }
}
