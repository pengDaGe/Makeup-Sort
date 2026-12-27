using System;
using System.Collections.Generic;
using MakeupSort.Core;
using UnityEngine;

namespace MakeupSort.Runtime
{
    /// <summary>界面用到的全部贴图、字体和音频。换正式美术时只需替换同名资源文件。</summary>
    public sealed class GameSkin : ScriptableObject
    {
        [Serializable]
        public struct ItemArt
        {
            public string patternId;
            public Sprite sprite;

            /// <summary>色盲辅助关闭时用，图案没有深色描边。</summary>
            public Sprite softSprite;
        }

        /// <summary>一种可整理物品的切图和声音，编号见 LevelThemes。</summary>
        [Serializable]
        public sealed class ItemTheme
        {
            public string id;
            public ItemArt[] items = Array.Empty<ItemArt>();
            public Sprite mask;
            public AudioClip pickup;
            public AudioClip land;
            public AudioClip boxComplete;
        }

        /// <summary>一款外观的切图，编号见 Cosmetic。</summary>
        [Serializable]
        public sealed class CosmeticArt
        {
            public string id;

            /// <summary>盒身、台面或托盘。没有托盘时为空。</summary>
            public Sprite sprite;

            /// <summary>画在物品前面的盒框，只有收纳盒有。</summary>
            public Sprite frontSprite;

            /// <summary>列表缩略图。不在列表里出现的默认台面和空托盘没有。</summary>
            public Sprite thumb;
        }

        /// <summary>里程碑物品的展示图和声音。</summary>
        /// <summary>一种语言的界面字体，由 tools/fonts/build_fonts.py 生成。</summary>
        [Serializable]
        public sealed class LanguageFonts
        {
            public string language;
            public Font body;
            public Font title;
        }

        [Serializable]
        public sealed class MilestoneArt
        {
            public int levelId;
            public Sprite sprite;

            /// <summary>未解锁时的剪影，白色，颜色另给。</summary>
            public Sprite shape;

            public AudioClip sound;
        }

        public ItemTheme[] themes = Array.Empty<ItemTheme>();

        /// <summary>通关第 3 关后，正红口红换成这套典藏外壳。</summary>
        public ItemArt collectorLipstick;

        public CosmeticArt[] cosmetics = Array.Empty<CosmeticArt>();
        public MilestoneArt[] milestones = Array.Empty<MilestoneArt>();

        /// <summary>问号遮盖。8 个色号共用，不随色盲辅助切换。</summary>
        public Sprite lipstickHidden;

        public Sprite itemShadow;
        public Sprite boxRing;
        public Sprite boxGlow;
        public Sprite sweep;
        public Sprite sparkle;
        public Sprite halo;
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
        public Sprite iconVanity;
        public Sprite iconShop;
        public Sprite iconPlus;

        /// <summary>自带颜色，不要再染色。</summary>
        public Sprite iconCoin;

        /// <summary>三档金币包的图，由少到多。</summary>
        public Sprite[] coinPacks = Array.Empty<Sprite>();

        /// <summary>How to Play 三页插图，按页码排列。</summary>
        public Sprite[] guides = Array.Empty<Sprite>();

        /// <summary>游戏名，以及拉丁字母语言的页面标题。</summary>
        public Font displayFont;

        /// <summary>正文、按钮和提示。</summary>
        public Font bodyFont;

        /// <summary>关卡号和弹层标题。</summary>
        public Font titleFont;

        /// <summary>中文和日文各用一套，汉字字形不同，不能混用。</summary>
        public LanguageFonts[] languageFonts = Array.Empty<LanguageFonts>();

        public AudioClip reject;
        public AudioClip levelComplete;
        public AudioClip click;
        public AudioClip reveal;
        public AudioClip undo;
        public AudioClip addBox;
        public AudioClip coins;

        public ItemTheme GetTheme(string id) => Find(themes, theme => theme.id == id, id);

        public CosmeticArt GetCosmetic(string id) => Find(cosmetics, cosmetic => cosmetic.id == id, id);

        public MilestoneArt GetMilestone(int levelId) => Find(milestones, item => item.levelId == levelId, levelId);

        /// <param name="collector">正红口红是否已换成典藏外壳。</param>
        public Sprite GetItem(ItemTheme theme, string patternId, bool strongPattern, bool collector)
        {
            var art = collector && theme.id == LevelThemes.Lipstick && patternId == collectorLipstick.patternId
                ? collectorLipstick
                : Find(theme.items, item => item.patternId == patternId, $"{theme.id} {patternId}");
            return strongPattern ? art.sprite : art.softSprite;
        }

        static T Find<T>(T[] all, Predicate<T> match, object id)
        {
            var index = Array.FindIndex(all, match);
            return index >= 0 ? all[index] : throw new KeyNotFoundException($"GameSkin 里没有 {id} 的资源。");
        }
    }
}
