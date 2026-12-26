using System.Collections;
using MakeupSort.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace MakeupSort.Runtime.Tests
{
    /// <summary>从触摸屏设备注入手指事件，覆盖 Boot 场景里的输入模块配置。</summary>
    public sealed class TouchInputTests
    {
        Touchscreen screen;
        InputSettings.BackgroundBehavior backgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode editorBehavior;

        [SetUp]
        public void AddTouchscreen()
        {
            // 批处理模式下编辑器没有焦点，默认会丢弃输入。
            backgroundBehavior = InputSystem.settings.backgroundBehavior;
            editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            screen = InputSystem.AddDevice<Touchscreen>();
        }

        [TearDown]
        public void RemoveTouchscreen()
        {
            InputSystem.RemoveDevice(screen);
            InputSystem.settings.backgroundBehavior = backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorBehavior;
        }

        [UnityTest]
        public IEnumerator Touches_FinishLevelOne()
        {
            SceneManager.LoadScene("Boot");
            yield return null;
            yield return null;
            var page = Object.FindAnyObjectByType<LevelPage>();

            var touchId = 1;
            foreach (var move in page.Level.GetWitnessMoves())
            {
                foreach (var box in new[] { move.From, move.To })
                {
                    var rect = (RectTransform)page.Boxes[box].transform;
                    Vector2 position = rect.TransformPoint(rect.rect.center);
                    Send(touchId, TouchPhase.Began, position);
                    yield return null;
                    Send(touchId, TouchPhase.Ended, position);
                    yield return null;
                    touchId++;
                }

                while (page.IsInputLocked)
                {
                    yield return null;
                }
            }

            Assert.That(page.Session.Outcome, Is.EqualTo(BoardOutcome.Won));
        }

        void Send(int touchId, TouchPhase phase, Vector2 position)
        {
            InputSystem.QueueStateEvent(screen, new TouchState { touchId = touchId, phase = phase, position = position });
        }
    }
}
