using System;

namespace MakeupSort.Core
{
    /// <summary>每关用哪种物品，见产品文档第 11.3 节。规则、盘面和求解器都不看主题。</summary>
    public static class LevelThemes
    {
        public const string Lipstick = "lipstick";
        public const string Eyeshadow = "eyeshadow";
        public const string Foundation = "foundation";

        static readonly int[] EyeshadowLevels = { 11, 13, 16, 19, 25, 28 };
        static readonly int[] FoundationLevels = { 21, 23, 26, 30 };

        public static string Get(int levelId)
        {
            return Array.IndexOf(EyeshadowLevels, levelId) >= 0 ? Eyeshadow
                : Array.IndexOf(FoundationLevels, levelId) >= 0 ? Foundation
                : Lipstick;
        }

        /// <summary>主题对应的材质声编号，写在关卡的 shadeTable 里。</summary>
        public static string GetMaterialSfx(string theme) => theme switch
        {
            Lipstick => "lipstick_acrylic",
            Eyeshadow => "eyeshadow_magnetic",
            Foundation => "foundation_glass",
            _ => throw new ArgumentOutOfRangeException(nameof(theme), theme, "没有这种主题。")
        };
    }
}
