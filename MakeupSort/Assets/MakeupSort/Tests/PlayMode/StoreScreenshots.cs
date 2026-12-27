using System;
using System.Collections;
using System.IO;
using System.Linq;
using MakeupSort.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MakeupSort.Runtime.Tests
{
    /// <summary>
    /// 商店截图的游戏画面。平时跳过；设置环境变量 MAKEUPSORT_STORE_SHOTS 为一个目录时才截图，
    /// 再由 tools/store/compose_screenshots.py 配上文字。
    /// </summary>
    public sealed class StoreScreenshots
    {
        // 成图是圆角卡片，没有状态栏，上下只留一点边。
        const float TopInset = 14f;
        const float BottomInset = 10f;

        string folder;
        string language;
        int width;
        int height;
        GameApp app;

        [SetUp]
        public void SetClock()
        {
            folder = Environment.GetEnvironmentVariable("MAKEUPSORT_STORE_SHOTS");
            if (string.IsNullOrEmpty(folder))
            {
                Assert.Ignore("只在制作商店截图时运行。");
            }

            Directory.CreateDirectory(folder);
            Time.captureDeltaTime = 1f / 60f;
        }

        [TearDown]
        public void RestoreClock() => Time.captureDeltaTime = 0f;

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator Capture([Values("en", "zh-Hans", "de", "fr", "ja")] string code,
            [Values("1320x2868", "1206x2622", "1398x2034", "2007x2853")] string size)
        {
            language = code;
            width = int.Parse(size.Split('x')[0]);
            height = int.Parse(size.Split('x')[1]);
            yield return BootScene.OpenHome(width, height, code);
            app = BootScene.App;
            Object.FindAnyObjectByType<SafeAreaFitter>().enabled = false;
            var area = (RectTransform)Object.FindAnyObjectByType<SafeAreaFitter>().transform;
            area.offsetMax = new Vector2(0f, -TopInset);
            area.offsetMin = new Vector2(0f, BottomInset);

            // 图里不出现“免费”，先把每种道具的免费次数用掉。
            app.Save.AddDebugCoins(1000);
            foreach (var tool in new[] { "undo", "hint" })
            {
                while (app.Save.HasFreeTool(tool))
                {
                    Assert.That(app.Save.TryUseTool(tool, 0, null), Is.True);
                }
            }

            yield return OpenLevel(8);
            yield return PlayMoves(4);
            var board = app.Level.GetComponentInChildren<BoardView>();
            app.Level.HintButton.onClick.Invoke();
            while (board.DemoMove == null || board.DemoItems.Count == 0)
            {
                yield return null;
            }

            var move = board.DemoMove.Value;
            var landing = app.Level.Boxes[move.To].GetSlotPosition(app.Level.Boxes[move.To].Items.Count);
            var distance = Vector2.Distance(board.DemoItems[0].Position, landing);
            float Left() => board.DemoItems.Count == 0 ? distance : Vector2.Distance(board.DemoItems[0].Position, landing);

            // 第一轮还飘着扣掉的金币，等第二轮飞到半路再截。
            yield return new WaitUntil(() => Left() < 1f);
            yield return new WaitUntil(() => Left() > distance * 0.9f);
            yield return new WaitUntil(() => Left() <= distance * 0.5f);
            yield return Shoot("hint");

            yield return OpenLevel(16);
            yield return PlayMoves(5);
            yield return Shoot("eyeshadow");

            yield return OpenLevel(18);
            var moves = app.Level.Level.GetWitnessMoves();
            var stack = Enumerable.Range(6, moves.Count - 6).First(i => moves[i].Count >= 2);
            yield return PlayMoves(stack);
            Click(moves[stack].From);
            yield return new WaitForSeconds(0.3f);
            Click(moves[stack].To);
            yield return new WaitForSeconds(MotionSpec.MoveSeconds * 0.5f);
            yield return Shoot("move");

            yield return OpenLevel(23);
            yield return PlayMoves(5);
            yield return Shoot("foundation");

            yield return OpenLevel(24);
            yield return PlayMoves(2);
            yield return Shoot("hidden");

            BootScene.ClearThrough(LevelCurve.LevelCount);
            app.Save.AddDebugCoins(1000);
            foreach (var id in new[] { "table_marble", "tray_velvet", "box_rose_gold" })
            {
                var style = Cosmetic.All.Single(c => c.Id == id);
                Assert.That(app.Save.TryBuyCosmetic(style), Is.True, id);
                Assert.That(app.Save.TryEquip(style), Is.True, id);
            }

            app.OpenVanity();
            yield return BootScene.WaitForPage();
            app.Vanity.GetStyle("box_champagne").onClick.Invoke();
            yield return new WaitForSeconds(1f);
            yield return Shoot("vanity");
        }

        /// <summary>开一关，等难度说明和教学提示都收起。</summary>
        IEnumerator OpenLevel(int id)
        {
            BootScene.ClearThrough(id - 1);
            app.OpenLevel(id);
            yield return BootScene.WaitForPage();
            yield return new WaitForSeconds(3.5f);
        }

        IEnumerator PlayMoves(int count)
        {
            foreach (var move in app.Level.Level.GetWitnessMoves().Take(count))
            {
                Click(move.From);
                Click(move.To);
                while (app.Level.IsInputLocked)
                {
                    yield return null;
                }
            }

            yield return new WaitForSeconds(3.5f);
        }

        void Click(int box) => app.Level.Boxes[box].OnPointerClick(new PointerEventData(EventSystem.current));

        IEnumerator Shoot(string name)
        {
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            Assert.That(new[] { shot.width, shot.height }, Is.EqualTo(new[] { width, height }));
            File.WriteAllBytes(Path.Combine(folder, $"{language}-{width}-{name}.png"), shot.EncodeToPNG());
            Object.Destroy(shot);
        }
    }
}
