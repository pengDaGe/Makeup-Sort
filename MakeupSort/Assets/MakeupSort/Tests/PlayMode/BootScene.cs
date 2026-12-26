using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MakeupSort.Runtime.Tests
{
    /// <summary>各测试共用的开场：载入 Boot 场景，等启动页走完。</summary>
    static class BootScene
    {
        public static GameApp App { get; private set; }

        /// <summary>批处理模式默认是横屏，按钮会落到屏幕外，这里固定成竖屏像素尺寸。默认是 iPhone 17。</summary>
        public static IEnumerator OpenHome(int width = 1206, int height = 2622)
        {
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)width, (uint)height, "iPhone");
#endif
            SceneManager.LoadScene("Boot");
            yield return null;
            yield return null;
            App = Object.FindAnyObjectByType<GameApp>();
            while (App.Current != App.Home)
            {
                yield return null;
            }

            yield return WaitForPage();
        }

        public static IEnumerator OpenLevel(int levelId)
        {
            yield return OpenHome();
            App.OpenLevel(levelId);
            yield return WaitForPage();
        }

        /// <summary>等页面淡入结束，开始接收点击。</summary>
        public static IEnumerator WaitForPage()
        {
            var group = App.Current.GetComponent<CanvasGroup>();
            while (!group.blocksRaycasts)
            {
                yield return null;
            }
        }
    }
}
