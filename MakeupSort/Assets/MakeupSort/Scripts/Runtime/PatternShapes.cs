using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MakeupSort.Runtime
{
    /// <summary>
    /// 8 个色号图案的占位形状，关卡页灰盒和编辑器预览共用。正式切图入库后由美术资源替换。
    /// </summary>
    public static class PatternShapes
    {
        /// <summary>返回若干凸多边形，坐标为 0 到 1，y 向下。</summary>
        public static IReadOnlyList<Vector2[]> Get(string patternId)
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
                    throw new ArgumentException($"不认识图案 {patternId}。", nameof(patternId));
            }
        }

        static Vector2[] Points(params float[] xy) =>
            Enumerable.Range(0, xy.Length / 2).Select(i => new Vector2(xy[2 * i], xy[2 * i + 1])).ToArray();

        static Vector2[] Circle(float x, float y, float radius) =>
            Enumerable.Range(0, 20).Select(i => OnCircle(x, y, radius, i / 20f)).ToArray();

        /// <summary>五角星拆成 5 个从中心出发的凸四边形。</summary>
        static Vector2[][] Star(float x, float y, float radius) =>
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
