using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>
    /// 整关完成的香槟金闪粉。用 uGUI 图片实现，因为覆盖式画布上不显示粒子系统。
    /// </summary>
    sealed class SparkleBurst : MonoBehaviour
    {
        const int Count = 48;
        const float Gravity = -260f;

        struct Particle
        {
            public Vector2 Origin;
            public Vector2 Velocity;
            public float Spin;
            public float Size;
            public float Delay;
        }

        readonly List<Image> images = new List<Image>();
        readonly Particle[] particles = new Particle[Count];

        internal static SparkleBurst Create(Transform parent, GameSkin skin)
        {
            var root = UiKit.AddRect(parent, "Sparkles");
            UiKit.Stretch(root);
            var view = root.gameObject.AddComponent<SparkleBurst>();
            for (var i = 0; i < Count; i++)
            {
                var image = UiKit.AddImage(root, $"Sparkle {i}", Color.clear, skin.sparkle);
                UiKit.Place(image.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 16f));
                view.images.Add(image);
            }

            root.gameObject.SetActive(false);
            return view;
        }

        internal void Play()
        {
            for (var i = 0; i < Count; i++)
            {
                particles[i] = new Particle
                {
                    Origin = new Vector2(Random.Range(-150f, 150f), Random.Range(-40f, 120f)),
                    Velocity = new Vector2(Random.Range(-110f, 110f), Random.Range(60f, 260f)),
                    Spin = Random.Range(-180f, 180f),
                    Size = Random.Range(0.7f, 1.7f),
                    Delay = Random.Range(0f, 0.25f)
                };
            }

            gameObject.SetActive(true);
            StopAllCoroutines();
            StartCoroutine(Motion.Run(0f, MotionSpec.WinSeconds, Step));
        }

        internal void Stop() => gameObject.SetActive(false);

        void Step(float progress)
        {
            for (var i = 0; i < Count; i++)
            {
                var particle = particles[i];
                var seconds = progress * MotionSpec.WinSeconds - particle.Delay;
                var life = Mathf.Clamp01(seconds / (MotionSpec.WinSeconds - particle.Delay));
                var color = i % 3 == 0 ? UiColors.Sparkle : UiColors.Champagne;
                color.a = seconds < 0f ? 0f : Mathf.Sin(life * Mathf.PI);
                images[i].color = color;
                var transform = images[i].rectTransform;
                transform.anchoredPosition = particle.Origin + particle.Velocity * seconds + Vector2.up * (Gravity * seconds * seconds / 2f);
                transform.localRotation = Quaternion.Euler(0f, 0f, particle.Spin * seconds);
                transform.localScale = Vector3.one * particle.Size;
            }
        }
    }
}
