using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>
    /// 一支口红。同一时刻只播一段动作，新动作会接着当前位置开始，旧动作直接停掉。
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
        float baseScale = 1f;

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

            view.shadow = UiKit.AddImage(root, "Shadow", Color.white, skin.itemShadow);
            UiKit.Place(view.shadow.rectTransform, center, new Vector2(3f, -LiftedShadowDrop), new Vector2(66f, 22f));
            view.image = UiKit.AddImage(root, "Lipstick", Color.white);
            UiKit.Stretch(view.image.rectTransform);
            view.flash = UiKit.AddImage(root, "Flash", Color.clear, skin.lipstickMask);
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
            baseScale = scale;
            flash.color = Color.clear;
            Pose(position, 1f, 0f);
        }

        internal void Hide() => gameObject.SetActive(false);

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
