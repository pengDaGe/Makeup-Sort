using UnityEngine;

namespace MakeupSort.Runtime
{
    /// <summary>启动页，只显示游戏名。读存档和购买状态在里程碑 7 接上。</summary>
    public sealed class LaunchPage : Page
    {
        internal static LaunchPage Create(Transform parent, UiContext ui)
        {
            var page = Create<LaunchPage>(parent);
            var title = UiKit.AddText(page.transform, "Title", ui.Skin.displayFont, 32, UiColors.TextPrimary);
            title.text = HomePage.GameTitle;
            UiKit.Place(title.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(358f, 90f));
            return page;
        }
    }
}
