namespace MakeupSort.Runtime
{
    /// <summary>对外网页的地址。网页源文件在 docs/ 下，由 GitHub Pages 发布。</summary>
    static class AppLinks
    {
        const string Site = "https://pengdage.github.io/Makeup-Sort/";

        public static string GetPrivacyPolicy(string language) => $"{Site}privacy/?lang={language}";
    }
}
