using System;
using System.Collections.Generic;
using UnityEngine;

namespace MakeupSort.Runtime
{
    /// <summary>关卡页用到的全部贴图、字体和音频。换正式美术时只需替换同名资源文件。</summary>
    public sealed class GameSkin : ScriptableObject
    {
        [Serializable]
        public struct Lipstick
        {
            public string patternId;
            public Sprite sprite;
        }

        public Lipstick[] lipsticks = Array.Empty<Lipstick>();
        public Sprite lipstickMask;
        public Sprite itemShadow;
        public Sprite boxBack;
        public Sprite boxFront;
        public Sprite boxRing;
        public Sprite boxGlow;
        public Sprite sweep;
        public Sprite sparkle;
        public Sprite rounded;

        /// <summary>正文、按钮和提示。</summary>
        public Font bodyFont;

        /// <summary>关卡号和弹层标题。</summary>
        public Font titleFont;

        public AudioClip pickup;
        public AudioClip land;
        public AudioClip boxComplete;
        public AudioClip reject;
        public AudioClip levelComplete;

        public Sprite GetLipstick(string patternId)
        {
            foreach (var lipstick in lipsticks)
            {
                if (lipstick.patternId == patternId)
                {
                    return lipstick.sprite;
                }
            }

            throw new KeyNotFoundException($"没有图案 {patternId} 的口红切图。");
        }
    }
}
