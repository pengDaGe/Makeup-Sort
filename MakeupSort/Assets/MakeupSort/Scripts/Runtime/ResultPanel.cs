using System;
using UnityEngine;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>通关和失败共用的灰盒弹层。出现时盖住整个盘面，挡住点击。</summary>
    public sealed class ResultPanel : MonoBehaviour
    {
        // 弹层挂在安全区内，向外多铺一段才能盖满刘海和底部。
        const float Overscan = 200f;

        Text title;
        Text subtitle;
        Text buttonLabel;
        Action onButton;

        public bool IsVisible => gameObject.activeSelf;

        public string Title => title.text;

        public Button Button { get; private set; }

        internal static ResultPanel Create(Transform parent)
        {
            var veil = UiKit.AddImage(parent, "Result", UiColors.Veil, true);
            UiKit.Stretch(veil.rectTransform, -Overscan);
            var view = veil.gameObject.AddComponent<ResultPanel>();

            var center = new Vector2(0.5f, 0.5f);
            var card = UiKit.AddImage(veil.transform, "Card", UiColors.Panel).rectTransform;
            UiKit.Place(card, center, Vector2.zero, new Vector2(300f, 200f));
            view.title = UiKit.AddText(card, "Title", 22, UiColors.TextPrimary);
            UiKit.Place(view.title.rectTransform, center, new Vector2(0f, 60f), new Vector2(280f, 32f));
            view.subtitle = UiKit.AddText(card, "Subtitle", 16, UiColors.TextPrimary);
            UiKit.Place(view.subtitle.rectTransform, center, new Vector2(0f, 20f), new Vector2(280f, 24f));
            view.Button = UiKit.AddButton(card, "Button", UiColors.Accent, UiColors.TextOnAccent, () => view.onButton(), out view.buttonLabel);
            UiKit.Place((RectTransform)view.Button.transform, center, new Vector2(0f, -50f), new Vector2(220f, 50f));

            view.Hide();
            return view;
        }

        internal void Show(string titleText, string subtitleText, string buttonText, Action action)
        {
            title.text = titleText;
            subtitle.text = subtitleText;
            buttonLabel.text = buttonText;
            onButton = action;
            gameObject.SetActive(true);
        }

        internal void Hide() => gameObject.SetActive(false);
    }
}
