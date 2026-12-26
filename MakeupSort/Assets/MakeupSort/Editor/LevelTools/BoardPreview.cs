using System;
using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;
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
            foreach (var polygon in GetPattern(shade.PatternId))
            {
                Handles.DrawAAConvexPolygon(polygon
                    .Select(p => new Vector3(rect.x + p.x * rect.width, rect.y + p.y * rect.height))
                    .ToArray());
            }

            Handles.color = previous;
        }

        /// <summary>返回若干凸多边形，坐标为 0 到 1，y 向下。</summary>
        static IEnumerable<Vector2[]> GetPattern(string patternId)
        {
            switch (patternId)
            {
                case "pattern_heart":
                    return new[]
                    {
                        Circle(0.38f, 0.4f, 0.14f),
                        Circle(0.62f, 0.4f, 0.14f),
                        Points(0.26f, 0.47f, 0.5f, 0.36f, 0.74f, 0.47f, 0.5f, 0.76f)
                    };
                case "pattern_bar":
                    return new[] { Points(0.22f, 0.43f, 0.78f, 0.43f, 0.78f, 0.57f, 0.22f, 0.57f) };
                case "pattern_dot":
                    return new[] { Circle(0.5f, 0.5f, 0.2f) };
                case "pattern_triangle":
                    return new[] { Points(0.5f, 0.24f, 0.77f, 0.73f, 0.23f, 0.73f) };
                case "pattern_diamond":
                    return new[] { Points(0.5f, 0.2f, 0.72f, 0.5f, 0.5f, 0.8f, 0.28f, 0.5f) };
                case "pattern_square":
                    return new[] { Points(0.29f, 0.29f, 0.71f, 0.29f, 0.71f, 0.71f, 0.29f, 0.71f) };
                case "pattern_double_line":
                    return new[]
                    {
                        Points(0.33f, 0.22f, 0.44f, 0.22f, 0.44f, 0.78f, 0.33f, 0.78f),
                        Points(0.56f, 0.22f, 0.67f, 0.22f, 0.67f, 0.78f, 0.56f, 0.78f)
                    };
                case "pattern_star":
                    return Star(0.5f, 0.52f, 0.31f);
                default:
                    throw new ArgumentException($"预览不认识图案 {patternId}。", nameof(patternId));
            }
        }

        static Vector2[] Points(params float[] xy) =>
            Enumerable.Range(0, xy.Length / 2).Select(i => new Vector2(xy[2 * i], xy[2 * i + 1])).ToArray();

        static Vector2[] Circle(float x, float y, float radius) =>
            Enumerable.Range(0, 20).Select(i => OnCircle(x, y, radius, i / 20f)).ToArray();

        /// <summary>五角星拆成 5 个从中心出发的凸四边形。</summary>
        static IEnumerable<Vector2[]> Star(float x, float y, float radius) =>
            Enumerable.Range(0, 5).Select(i => new[]
            {
                new Vector2(x, y),
                OnCircle(x, y, radius * 0.45f, (i - 0.5f) / 5f),
                OnCircle(x, y, radius, i / 5f),
                OnCircle(x, y, radius * 0.45f, (i + 0.5f) / 5f)
            }).ToArray();

        /// <summary>turn 为 0 时在正上方，顺时针增加。</summary>
        static Vector2 OnCircle(float x, float y, float radius, float turn)
        {
            var angle = turn * 2f * Mathf.PI;
            return new Vector2(x + Mathf.Sin(angle) * radius, y - Mathf.Cos(angle) * radius);
        }
    }
}
