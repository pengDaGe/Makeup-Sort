using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MakeupSort.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MakeupSort.Runtime.Tests
{
    /// <summary>
    /// M23：五种语言在最小屏（375 × 667 pt）和 iPhone Duo 的外屏、内屏上逐页检查，文字不断词、不超出按钮和面板、不与别的文字、图标或按钮相碰。
    /// 设置环境变量 MAKEUPSORT_SHOTS 为一个目录时，顺便存下每一页的截图，供校对用。
    /// </summary>
    public sealed class LanguageLayoutTests
    {
        static readonly string[] IconNames = { "Track", "Arrow", "Coin", "Plus", "Icon", "Price Icon" };

        const float MinGap = 3f;

        readonly List<string> problems = new List<string>();
        GameApp app;
        string language;
        int width;
        int height;

        [SetUp]
        public void SpeedUpClock()
        {
            problems.Clear();
            Time.captureDeltaTime = 1f / 20f;
        }

        [TearDown]
        public void RestoreClock() => Time.captureDeltaTime = 0f;

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator EveryPage_FitsOnSmallAndDuoScreens([Values("en", "zh-Hans", "de", "fr", "ja")] string code,
            [Values(750, 1398, 2007)] int screenWidth)
        {
            width = screenWidth;
            height = screenWidth == 750 ? 1334 : screenWidth == 1398 ? 2034 : 2853;
            language = code;
            yield return BootScene.OpenHome(width, height, code);
            app = BootScene.App;
            yield return CheckLevelsAndUnlocks();
            yield return CheckPopups();
            app.GoHome();
            yield return Check("home", app.Home);
            yield return CheckVanity();
            app.OpenSettings();
            yield return Check("settings", app.SettingsPage);
            yield return CheckGuide();
            yield return CheckShop();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        /// <summary>第 1 到 21 关依次打开，教学提示、难度和四次解锁弹层都会出现。</summary>
        IEnumerator CheckLevelsAndUnlocks()
        {
            for (var id = 1; id <= 21; id++)
            {
                BootScene.ClearThrough(id - 1, false);
                app.OpenLevel(id);
                yield return BootScene.WaitForPage();
                if (app.Level.Unlock.IsVisible)
                {
                    yield return Check($"unlock-{id}", app.Level.Unlock);
                    app.Level.Unlock.ContinueButton.onClick.Invoke();
                    yield return new WaitForSeconds(0.4f);
                }

                if (app.Level.Hint.Length > 0 || app.Level.Intro.Length > 0)
                {
                    yield return Check($"level-{id}", app.Level);
                }
            }
        }

        IEnumerator CheckPopups()
        {
            var level = app.Level;
            var strings = app.Strings;
            level.ShowNotice(strings.Get("hint.later"));
            yield return Check("level-no-hint", level);
            level.ShowNotice(strings.Get("common.saveFailed"));
            yield return Check("level-save-failed", level);
            level.Result.Show(strings.Get("result.won"), strings.Get("level.title", 20), new WinReward(50, 200),
                strings.Get("result.next"), null, strings.Get("common.home"), () => { });
            yield return Check("won", level.Result);
            foreach (var free in new[] { true, false })
            {
                if (!free)
                {
                    foreach (var tool in new[] { "undo", "extraBox" })
                    {
                        while (app.Save.HasFreeTool(tool))
                        {
                            app.Save.AddDebugCoins(1000);
                            Assert.That(app.Save.TryUseTool(tool, 0, null), Is.True);
                        }
                    }
                }

                var suffix = free ? "-free" : "-paid";
                level.Result.HideNow();
                level.ShowLost(true, true);
                yield return Check("lost" + suffix, level.Result);
                level.Result.HideNow();
                level.ShowStuck(true);
                yield return Check("stuck" + suffix, level.Result);
            }

            level.ShowNotice(strings.Get("common.saveFailed"));
            yield return Check("result-save-failed", level.Result);
            level.ShowConfirm();
            yield return Check("confirm", level.transform.Find("Confirm"));
        }

        IEnumerator CheckVanity()
        {
            app.OpenVanity();
            foreach (var style in Cosmetic.All.Where(c => c.Slot == Cosmetic.BoxSlot || !c.IsDefault))
            {
                app.Vanity.GetStyle(style.Id).onClick.Invoke();
                yield return Check("vanity-" + style.Id, app.Vanity);
            }

            app.Vanity.ShowNotice(app.Strings.Get("common.saveFailed"));
            yield return Check("vanity-save-failed", app.Vanity);

            // 刚装好时，第 5 关送的收纳盒还没拿到。
            yield return BootScene.OpenHome(width, height, language);
            app = BootScene.App;
            app.OpenVanity();
            app.Vanity.GetStyle("box_clear").onClick.Invoke();
            yield return Check("vanity-locked", app.Vanity);
        }

        IEnumerator CheckGuide()
        {
            app.OpenGuide();
            for (var step = 1; step <= 3; step++)
            {
                yield return Check("guide-" + step, app.Guide);
                if (step < 3)
                {
                    app.Guide.NextButton.onClick.Invoke();
                }
            }
        }

        IEnumerator CheckShop()
        {
            BootScene.Store.HasPrices = false;
            yield return BootScene.Relaunch(width, height);
            app = BootScene.App;
            app.OpenShop("test");
            yield return Check("shop-unavailable", app.ShopPage);
            foreach (PurchaseNotice notice in System.Enum.GetValues(typeof(PurchaseNotice)))
            {
                app.ShowPurchaseNotice(notice, 3500);
                yield return Check("toast-" + notice, app.Toast);
            }
        }

        IEnumerator Check(string name, Component root)
        {
            if (root is Page)
            {
                yield return BootScene.WaitForPage();
            }

            yield return new WaitForSeconds(0.5f);
            Canvas.ForceUpdateCanvases();
            var folder = System.Environment.GetEnvironmentVariable("MAKEUPSORT_SHOTS");
            if (!string.IsNullOrEmpty(folder))
            {
                yield return new WaitForEndOfFrame();
                Directory.CreateDirectory(folder);
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, $"{language}-{width}-{name}.png"), shot.EncodeToPNG());
                Object.Destroy(shot);
            }

            var texts = root.GetComponentsInChildren<Text>().Where(t => t.enabled && t.text.Length > 0 && IsShown(t, root.transform)).ToArray();
            Assert.That(texts, Is.Not.Empty, name);
            var bounds = texts.ToDictionary(text => text, GetGlyphBounds);
            var icons = root.GetComponentsInChildren<Image>()
                .Where(i => i.enabled && IconNames.Contains(i.name) && IsShown(i, root.transform)).ToArray();
            var buttons = root.GetComponentsInChildren<PressButton>().Where(b => IsShown(b, root.transform)).ToArray();
            foreach (var text in texts)
            {
                var area = bounds[text];
                var spacing = Shrink(area, -MinGap * text.canvas.scaleFactor);
                CheckLines(name, text);
                foreach (var other in texts.Where(other => string.CompareOrdinal(GetPath(text), GetPath(other)) < 0 && spacing.Overlaps(bounds[other])))
                {
                    Report(name, text, $"离文字“{other.text}”不到 {MinGap} pt");
                }

                foreach (var icon in icons.Where(icon => !text.transform.IsChildOf(icon.transform) && area.Overlaps(Shrink(GetScreenRect(icon.rectTransform), 1f))))
                {
                    Report(name, text, $"碰到图标 {GetPath(icon)}");
                }

                foreach (var button in buttons.Where(button => !text.transform.IsChildOf(button.transform) && area.Overlaps(GetScreenRect((RectTransform)button.transform))))
                {
                    Report(name, text, $"碰到按钮 {GetPath(button)}");
                }

                var container = FindContainer(text.transform);
                if (container != null && !Contains(GetScreenRect(container), area))
                {
                    Report(name, text, $"超出 {container.name}");
                }

                if (!Contains(new Rect(0f, 0f, Screen.width, Screen.height), area) && text.GetComponentInParent<RectMask2D>() == null)
                {
                    Report(name, text, "超出屏幕");
                }
            }
        }

        /// <summary>西文只能在空格处换行。中文和日文的换行写在译文里，不能由组件自己折，否则标点会落到行首。</summary>
        void CheckLines(string name, Text text)
        {
            var generator = text.cachedTextGenerator;
            if (generator.characterCountVisible < text.text.Length)
            {
                Report(name, text, "没有显示完整");
            }

            var button = text.GetComponentInParent<PressButton>();
            if (generator.lineCount > 1 && button != null && text.transform.parent == button.Body)
            {
                Report(name, text, "按钮文字折成了几行");
            }

            var spaced = language != "zh-Hans" && language != "ja";
            foreach (var line in generator.lines.Skip(1))
            {
                var before = text.text[line.startCharIdx - 1];
                if (before != '\n' && !(spaced && before == ' '))
                {
                    Report(name, text, $"在“{text.text.Substring(0, line.startCharIdx)}”后面折行");
                }
            }
        }

        void Report(string name, Text text, string problem) =>
            problems.Add($"[{language} {width}] {name}：“{text.text.Replace("\n", "⏎")}” {problem}");

        static bool IsShown(Component item, Transform root)
        {
            for (var node = item.transform; node != null; node = node.parent)
            {
                if (node.TryGetComponent<CanvasGroup>(out var group) && group.alpha < 0.05f)
                {
                    return false;
                }

                if (node == root)
                {
                    break;
                }
            }

            // 列表和翻页里没露出来的部分不查。
            var mask = item.GetComponentInParent<RectMask2D>();
            return mask == null || Contains(GetScreenRect((RectTransform)mask.transform), GetScreenRect((RectTransform)item.transform));
        }

        /// <summary>最近的按钮或带底板的容器。</summary>
        static RectTransform FindContainer(Transform item)
        {
            for (var node = item.parent; node != null; node = node.parent)
            {
                if (node.GetComponent<PressButton>() != null || node.Find("Panel") != null || node.name == "Track" || node.name == "Locked")
                {
                    return (RectTransform)node;
                }
            }

            return null;
        }

        static Rect GetGlyphBounds(Text text)
        {
            var verts = text.cachedTextGenerator.verts;
            var scale = 1f / text.pixelsPerUnit;
            var points = verts.Select(v => (Vector2)text.transform.TransformPoint(v.position * scale)).ToArray();
            return ToRect(points);
        }

        static Rect GetScreenRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return ToRect(corners.Select(c => (Vector2)c).ToArray());
        }

        static Rect ToRect(Vector2[] points)
        {
            return Rect.MinMaxRect(points.Min(p => p.x), points.Min(p => p.y), points.Max(p => p.x), points.Max(p => p.y));
        }

        static Rect Shrink(Rect rect, float margin) =>
            Rect.MinMaxRect(rect.xMin + margin, rect.yMin + margin, rect.xMax - margin, rect.yMax - margin);

        static bool Contains(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - 1f && inner.xMax <= outer.xMax + 1f && inner.yMin >= outer.yMin - 1f && inner.yMax <= outer.yMax + 1f;

        static string GetPath(Component item)
        {
            var path = item.transform.GetSiblingIndex() + ":" + item.name;
            for (var node = item.transform.parent; node != null; node = node.parent)
            {
                path = node.GetSiblingIndex() + ":" + node.name + "/" + path;
            }

            return path;
        }
    }
}
