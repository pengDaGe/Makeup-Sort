using System;
using System.Collections.Generic;
using UnityEngine;

namespace MakeupSort.Runtime
{
    /// <summary>界面用到的全部贴图、字体和音频。换正式美术时只需替换同名资源文件。</summary>
    public sealed class GameSkin : ScriptableObject
    {
        [Serializable]
        public struct Lipstick
        {
            public string patternId;
            public Sprite sprite;

            /// <summary>色盲辅助关闭时用，图案没有深色描边。</summary>
            public Sprite softSprite;
        }

        public Lipstick[] lipsticks = Array.Empty<Lipstick>();
        public Sprite lipstickMask;

        /// <summary>问号遮盖。8 个色号共用，不随色盲辅助切换。</summary>
        public Sprite lipstickHidden;

        public Sprite itemShadow;
        public Sprite boxBack;
        public Sprite boxFront;
        public Sprite boxRing;
        public Sprite boxGlow;
        public Sprite sweep;
        public Sprite sparkle;
        public Sprite rounded;
        public Sprite roundedRing;
        public Sprite softShadow;
        public Sprite iconBack;
        public Sprite iconSettings;
        public Sprite iconRestart;
        public Sprite iconUndo;
        public Sprite iconHint;
        public Sprite iconLock;
        public Sprite iconCheck;
        public Sprite iconGift;

        /// <summary>自带颜色，不要再染色。</summary>
        public Sprite iconCoin;

        /// <summary>How to Play 三页插图，按页码排列。</summary>
        public Sprite[] guides = Array.Empty<Sprite>();

        /// <summary>游戏名和页面标题。</summary>
        public Font displayFont;

        /// <summary>正文、按钮和提示。</summary>
        public Font bodyFont;

        /// <summary>关卡号和弹层标题。</summary>
        public Font titleFont;

        public AudioClip pickup;
        public AudioClip land;
        public AudioClip boxComplete;
        public AudioClip reject;
        public AudioClip levelComplete;
        public AudioClip click;
        public AudioClip reveal;
        public AudioClip undo;
        public AudioClip addBox;

        public Sprite GetLipstick(string patternId, bool strongPattern)
        {
            foreach (var lipstick in lipsticks)
            {
                if (lipstick.patternId == patternId)
                {
                    return strongPattern ? lipstick.sprite : lipstick.softSprite;
                }
            }

            throw new KeyNotFoundException($"没有图案 {patternId} 的口红切图。");
        }
    }
}
