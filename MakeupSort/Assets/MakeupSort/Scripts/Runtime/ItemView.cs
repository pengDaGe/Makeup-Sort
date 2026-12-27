using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>
    /// 一件物品：口红、眼影盘或粉底液。同一时刻只播一段动作，新动作会接着当前位置开始，旧动作直接停掉。
    /// </summary>
    public sealed class ItemView : MonoBehaviour
    {
        public static readonly Vector2 Size = new Vector2(62f, 38f);

        RectTransform rect;
        Transform insideLayer;
        Transform frontLayer;
        Image image;
        Image flash;
        Image shadow;
        CanvasGroup group;
        float baseScale = 1f;

        // 正在揭晓成的切图。揭晓被新动作打断时直接换上，不会停在问号。
        Sprite revealing;

        /// <summary>当前显示的图案，与切图一一对应。</summary>
        public string PatternId { get; private set; }

        public Vector2 Position => rect.anchoredPosition;

        /// <summary>上浮或飞行中，画在盒面之前。</summary>
        public bool IsInFront => transform.parent == frontLayer;

        internal static ItemView Create(Transform insideLayer, Transform frontLayer, GameSkin skin, int index)
        {
            var root = UiKit.AddRect(insideLayer, $"Item {index}");
            var view = root.gameObject.AddComponent<ItemView>();
            var center = new Vector2(0.5f, 0.5f);
            view.rect = root;
            view.insideLayer = insideLayer;
            view.frontLayer = frontLayer;
            UiKit.Place(root, center, Vector2.zero, Size);

            view.group = root.gameObject.AddComponent<CanvasGroup>();
            view.group.blocksRaycasts = false;
            view.shadow = UiKit.AddImage(root, "Shadow", Color.white, skin.itemShadow);
            UiKit.Place(view.shadow.rectTransform, center, new Vector2(3f, -LiftedShadowDrop), new Vector2(66f, 22f));
            view.image = UiKit.AddImage(root, "Art", Color.white);
            UiKit.Stretch(view.image.rectTransform);
            view.flash = UiKit.AddImage(root, "Flash", Color.clear);
            UiKit.Stretch(view.flash.rectTransform);
            return view;
        }

        const float LiftedShadowDrop = 24f;

        internal void Show(string patternId, Sprite sprite, Vector2 position, float scale)
        {
            gameObject.SetActive(true);
            StopAllCoroutines();
            transform.SetParent(insideLayer, false);
            PatternId = patternId;
            image.sprite = sprite;
            image.color = Color.white;
            revealing = null;
            baseScale = scale;
            SetAlpha(1f);
            flash.color = Color.clear;
            Pose(position, 1f, 0f);
        }

        /// <summary>闪光用的外形，跟随物品种类。</summary>
        internal void SetMask(Sprite mask) => flash.sprite = mask;

        internal void Hide() => gameObject.SetActive(false);

        /// <summary>第 12 关提示：问号口红轻轻闪一下。</summary>
        internal void FlashHint()
        {
            Play(FlashOnce());
        }

        IEnumerator FlashOnce()
        {
            yield return Motion.Run(0f, 0.35f, t =>
            {
                var color = Color.white;
                color.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Cos(t * Mathf.PI));
                image.color = color;
            });
            image.color = Color.white;
        }

        /// <summary>遮盖淡出，露出真实口红。约 0.2 秒，不锁输入。</summary>
        internal void Reveal(string patternId, Sprite sprite)
        {
            PatternId = patternId;
            Play(RevealTo(sprite));
            revealing = sprite;
        }

        IEnumerator RevealTo(Sprite sprite)
        {
            var from = image.color;
            yield return Motion.Run(0f, 0.2f, t =>
            {
                var color = from;
                color.a = 1f - t;
                image.color = color;
            });
            image.sprite = sprite;
            image.color = Color.white;
            revealing = null;
        }

        /// <summary>上浮并移到盒面之前，免得盒沿压住图案。hasShadow 只给一叠里最下面的一支。</summary>
        internal void Lift(Vector2 home, bool hasShadow, float delay)
        {
            BringToFront();
            Play(GlideTo(home + Vector2.up * MotionSpec.LiftDistance, MotionSpec.LiftScale, hasShadow ? 1f : 0f, delay));
        }

        /// <summary>落回盒内原格。</summary>
        internal void Settle(Vector2 home)
        {
            Play(SettleTo(home));
        }

        /// <summary>整支的不透明度，与揭晓、闪烁各自的颜色变化互不影响。</summary>
        internal void SetAlpha(float alpha) => group.alpha = alpha;

        /// <summary>当前切图和缩放，给提示演示的替身用。</summary>
        internal Sprite Sprite => image.sprite;

        internal float BaseScale => baseScale;

        /// <summary>直接摆姿势，由提示演示逐帧驱动。</summary>
        internal void PoseLifted(Vector2 position, float lift) =>
            Pose(position, Mathf.Lerp(1f, MotionSpec.LiftScale, lift), lift);

        internal void MoveTo(Vector2 position) => rect.anchoredPosition = position;

        /// <summary>沿弧线飞到目标格，落入那一刻回调一次，然后回弹。</summary>
        internal void Fly(Vector2 target, float delay, float seconds, Action onLand)
        {
            BringToFront();
            Play(FlyTo(target, delay, seconds, onLand));
        }

        /// <summary>非法反馈：左右轻抖并闪浅红，然后落回 home。</summary>
        internal void Shake(Vector2 home, Action onShaken)
        {
            Play(ShakeThenReturn(home, onShaken));
        }

        void Play(IEnumerator motion)
        {
            StopAllCoroutines();
            flash.color = Color.clear;
            image.color = Color.white;
            if (revealing != null)
            {
                image.sprite = revealing;
                revealing = null;
            }

            StartCoroutine(motion);
        }

        void BringToFront()
        {
            transform.SetParent(frontLayer, false);
            transform.SetAsLastSibling();
        }

        IEnumerator SettleTo(Vector2 home)
        {
            yield return GlideTo(home, 1f, 0f, 0f);
            transform.SetParent(insideLayer, false);
        }

        IEnumerator GlideTo(Vector2 target, float scale, float shadowAlpha, float delay)
        {
            var from = Position;
            var fromScale = CurrentScale;
            var fromShadow = shadow.color.a;
            return Motion.Run(delay, MotionSpec.LiftSeconds, t =>
            {
                var k = Motion.EaseOut(t);
                Pose(Vector2.LerpUnclamped(from, target, k), Mathf.Lerp(fromScale, scale, k), Mathf.Lerp(fromShadow, shadowAlpha, k));
            });
        }

        IEnumerator FlyTo(Vector2 target, float delay, float seconds, Action onLand)
        {
            var from = Position;
            var fromScale = CurrentScale;
            var fromShadow = shadow.color.a;
            yield return Motion.Run(delay, seconds, t =>
                Pose(Motion.Arc(from, target, Motion.EaseInOut(t)), Mathf.Lerp(fromScale, 1f, t), fromShadow * (1f - t)));
            transform.SetParent(insideLayer, false);
            onLand();
            yield return Motion.Run(0f, MotionSpec.BounceSeconds, t =>
                Pose(target + Vector2.down * (MotionSpec.BounceDistance * Mathf.Sin(t * Mathf.PI)), 1f, 0f));
        }

        IEnumerator ShakeThenReturn(Vector2 home, Action onShaken)
        {
            var from = Position;
            var scale = CurrentScale;
            var shade = shadow.color.a;
            yield return Motion.Run(0f, MotionSpec.RejectSeconds, t =>
            {
                var swing = Mathf.Sin(t * MotionSpec.RejectSwings * 2f * Mathf.PI) * MotionSpec.RejectDistance * (1f - t);
                Pose(from + Vector2.right * swing, scale, shade);
                var color = UiColors.Warn;
                color.a = 0.75f * Mathf.Sin(t * Mathf.PI);
                flash.color = color;
            });
            flash.color = Color.clear;
            onShaken?.Invoke();
            yield return SettleTo(home);
        }

        float CurrentScale => rect.localScale.x / baseScale;

        void Pose(Vector2 position, float scale, float shadowAlpha)
        {
            rect.anchoredPosition = position;
            rect.localScale = Vector3.one * (scale * baseScale);
            shadow.color = new Color(1f, 1f, 1f, shadowAlpha);
        }
    }
}
