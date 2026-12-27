using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>How to Play 三页说明，只从设置进入。按钮和左右滑动都能翻页，文案由产品文档第 10.6 节锁定。</summary>
    public sealed class GuidePage : Page, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        const float StepWidth = 358f;
        const float SwipeDistance = 40f;
        const float EdgeResistance = 0.3f;

        const int StepTotal = 3;

        readonly Image[] dots = new Image[StepTotal];
        UiContext ui;
        GameApp app;
        RectTransform strip;
        Text nextLabel;
        Coroutine turning;
        float dragStart;

        public int StepCount => StepTotal;

        /// <summary>当前页，从 0 开始。</summary>
        public int Step { get; private set; }

        public string StepTitle => GetStepText(Step, "title");

        public string NextText => nextLabel.text;

        public PressButton CloseButton { get; private set; }

        public PressButton BackButton { get; private set; }

        public PressButton NextButton { get; private set; }

        internal static GuidePage Create(Transform parent, UiContext ui, GameApp app)
        {
            var page = Create<GuidePage>(parent);
            page.ui = ui;
            page.app = app;
            page.Build();
            return page;
        }

        void Build()
        {
            // 透明底板接住空白处的滑动。
            gameObject.AddComponent<Image>().color = Color.clear;
            CloseButton = UiKit.AddTopBar(transform, ui, ui.Skin.displayFont, 22, app.Back, out var title);
            title.text = ui.Strings.Get("guide.title");

            var center = new Vector2(0.5f, 0.5f);
            var top = new Vector2(0.5f, 1f);
            var bottom = new Vector2(0.5f, 0f);
            var card = UiKit.AddRect(transform, "Card");
            UiKit.Place(card, center, new Vector2(0f, -20f), new Vector2(StepWidth, 480f));
            UiKit.AddShadow(card, ui.Skin, 20f, 4f);
            UiKit.AddPanel(card, "Panel", ui.Skin, UiColors.Panel, 20f);

            var window = UiKit.AddRect(card, "Window");
            UiKit.Place(window, top, Vector2.zero, new Vector2(StepWidth, 370f));
            window.gameObject.AddComponent<RectMask2D>();
            strip = UiKit.AddRect(window, "Strip");
            UiKit.Stretch(strip);
            for (var i = 0; i < StepTotal; i++)
            {
                var step = UiKit.AddRect(strip, $"Step {i + 1}");
                UiKit.Place(step, top, new Vector2(i * StepWidth, 0f), new Vector2(StepWidth, 370f));
                var plate = UiKit.AddPanel(step, "Plate", ui.Skin, UiColors.Greige, 16f);
                UiKit.Place(plate.rectTransform, top, new Vector2(0f, -16f), new Vector2(326f, 236f));
                UiKit.Stretch(UiKit.AddImage(plate.transform, "Picture", Color.white, ui.Skin.guides[i]).rectTransform);
                var heading = UiKit.AddText(step, "Heading", ui.Skin.titleFont, 20, UiColors.TextPrimary);
                heading.text = GetStepText(i, "title");
                UiKit.Place(heading.rectTransform, top, new Vector2(0f, -268f), new Vector2(326f, 28f));
                var body = UiKit.AddText(step, "Body", ui.Skin.bodyFont, 16, UiColors.TextPrimary);
                body.text = GetStepText(i, "body");
                body.alignment = TextAnchor.UpperCenter;
                UiKit.Place(body.rectTransform, top, new Vector2(0f, -304f), new Vector2(318f, 62f));

                dots[i] = UiKit.AddPanel(card, $"Dot {i + 1}", ui.Skin, UiColors.PanelStroke, 4f);
                UiKit.Place(dots[i].rectTransform, bottom, new Vector2((i - 1) * 18f, 90f), new Vector2(8f, 8f));
            }

            BackButton = UiKit.AddButton(card, "Previous", ui, ButtonStyle.Secondary, ui.Strings.Get("common.back"), () => TurnTo(Step - 1), out _);
            UiKit.Place((RectTransform)BackButton.transform, bottom, new Vector2(-84f, 20f), new Vector2(150f, 50f));
            NextButton = UiKit.AddButton(card, "Next", ui, ButtonStyle.Primary, ui.Strings.Get("common.next"), Advance, out nextLabel);
            UiKit.Place((RectTransform)NextButton.transform, bottom, new Vector2(84f, 20f), new Vector2(150f, 50f));
        }

        protected override void OnOpen()
        {
            turning = null;
            strip.anchoredPosition = Vector2.zero;
            ShowStep(0);
        }

        string GetStepText(int step, string part) => ui.Strings.Get($"guide.step{step + 1}.{part}");

        void Advance()
        {
            if (Step == StepTotal - 1)
            {
                app.Back();
            }
            else
            {
                TurnTo(Step + 1);
            }
        }

        void TurnTo(int step)
        {
            ShowStep(Mathf.Clamp(step, 0, StepTotal - 1));
            StopTurning();
            var from = strip.anchoredPosition.x;
            var to = -Step * StepWidth;
            turning = StartCoroutine(Motion.Run(0f, MotionSpec.GuideTurnSeconds, t =>
                strip.anchoredPosition = new Vector2(Mathf.Lerp(from, to, Motion.EaseOut(t)), 0f)));
        }

        void StopTurning()
        {
            if (turning != null)
            {
                StopCoroutine(turning);
                turning = null;
            }
        }

        void ShowStep(int step)
        {
            Step = step;
            BackButton.interactable = step > 0;
            nextLabel.text = ui.Strings.Get(step == StepTotal - 1 ? "guide.done" : "common.next");
            for (var i = 0; i < dots.Length; i++)
            {
                dots[i].color = i == step ? UiColors.Accent : UiColors.PanelStroke;
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            StopTurning();
            dragStart = strip.anchoredPosition.x;
        }

        public void OnDrag(PointerEventData eventData)
        {
            var x = dragStart + GetDragDistance(eventData);
            var min = -(StepTotal - 1) * StepWidth;
            var inside = Mathf.Clamp(x, min, 0f);
            strip.anchoredPosition = new Vector2(inside + (x - inside) * EdgeResistance, 0f);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            var distance = GetDragDistance(eventData);
            TurnTo(distance < -SwipeDistance ? Step + 1 : distance > SwipeDistance ? Step - 1 : Step);
        }

        float GetDragDistance(PointerEventData eventData)
        {
            return (eventData.position.x - eventData.pressPosition.x) / strip.lossyScale.x;
        }
    }
}
