using UnityEngine;
using UnityEngine.UI;

namespace MakeupSort.Runtime
{
    /// <summary>用网格画出一个色号图案，居中保持正方形。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PatternGraphic : MaskableGraphic
    {
        string patternId;

        public string PatternId
        {
            get => patternId;
            set
            {
                if (patternId != value)
                {
                    patternId = value;
                    SetVerticesDirty();
                }
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (string.IsNullOrEmpty(patternId))
            {
                return;
            }

            var rect = GetPixelAdjustedRect();
            var size = Mathf.Min(rect.width, rect.height);
            foreach (var polygon in PatternShapes.Get(patternId))
            {
                var first = mesh.currentVertCount;
                foreach (var point in polygon)
                {
                    // 图案坐标 y 向下，uGUI 坐标 y 向上。
                    var position = rect.center + new Vector2(point.x - 0.5f, 0.5f - point.y) * size;
                    mesh.AddVert(position, color, Vector2.zero);
                }

                for (var i = 2; i < polygon.Length; i++)
                {
                    mesh.AddTriangle(first, first + i - 1, first + i);
                }
            }
        }
    }
}
