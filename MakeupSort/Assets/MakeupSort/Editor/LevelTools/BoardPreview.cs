using System.Linq;
using MakeupSort.Core;
using MakeupSort.Runtime;
using UnityEditor;
using UnityEngine;

namespace MakeupSort.LevelTools
{
    public enum PreviewMode
    {
        Color,

        /// <summary>保留图案，颜色转成灰度。</summary>
        Grayscale,

        /// <summary>所有色号同一底色，只靠图案区分。</summary>
        PatternOnly
    }

    /// <summary>
    /// 编辑器内的盘面预览。图案是按 patternId 绘制的示意形状，不是正式美术。
    /// </summary>
    static class BoardPreview
    {
        const float ItemSize = 34f;
        const float Gap = 14f;

        static readonly Color BoxColor = new Color(1f, 1f, 1f, 0.12f);
        static readonly Color NeutralColor = new Color(0.55f, 0.55f, 0.55f);

        public static void Draw(int[][] boxes, ShadeTable shades, PreviewMode mode)
        {
            var width = boxes.Length * (ItemSize + Gap);
            var area = GUILayoutUtility.GetRect(width, LevelCurve.Capacity * ItemSize + 24f, GUILayout.ExpandWidth(false));
            for (var i = 0; i < boxes.Length; i++)
            {
                var left = area.x + i * (ItemSize + Gap);
                EditorGUI.DrawRect(new Rect(left, area.y, ItemSize, LevelCurve.Capacity * ItemSize), BoxColor);
                for (var j = 0; j < boxes[i].Length; j++)
                {
                    var top = area.y + (LevelCurve.Capacity - 1 - j) * ItemSize;
                    var shade = shades.Shades.FirstOrDefault(s => s.ShadeId == boxes[i][j]);
                    if (shade != null)
                    {
                        DrawItem(new Rect(left + 1f, top + 1f, ItemSize - 2f, ItemSize - 2f), shade, mode);
                    }
                }

                GUI.Label(new Rect(left, area.yMax - 20f, ItemSize, 18f), i.ToString(), EditorStyles.centeredGreyMiniLabel);
            }
        }

        static void DrawItem(Rect rect, ShadeDefinition shade, PreviewMode mode)
        {
            var color = NeutralColor;
            if (mode != PreviewMode.PatternOnly && ColorUtility.TryParseHtmlString(shade.Color, out var parsed))
            {
                color = mode == PreviewMode.Color ? parsed : new Color(parsed.grayscale, parsed.grayscale, parsed.grayscale);
            }

            EditorGUI.DrawRect(rect, color);
            var previous = Handles.color;
            Handles.color = Color.white;
            foreach (var polygon in PatternShapes.Get(shade.PatternId))
            {
                Handles.DrawAAConvexPolygon(polygon
                    .Select(p => new Vector3(rect.x + p.x * rect.width, rect.y + p.y * rect.height))
                    .ToArray());
            }

            Handles.color = previous;
        }
    }
}
