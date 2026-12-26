using System;
using System.Collections.Generic;
using System.Linq;
using MakeupSort.Core;
using UnityEngine;

namespace MakeupSort.Runtime
{
    /// <summary>
    /// 盘面表现：盒子排布、口红对象池和移动动画。
    /// 盒内归属在动作开始时就更新，动画只负责把口红送到格位。
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        const int MaxBoxCount = 10;
        const int MaxSingleRowBoxes = 4;
        const float BoardWidth = 358f;
        const float MaxBoxWidth = 72f;
        const float ItemSideGap = 4f;
        const float ColumnGap = 8f;
        const float RowGap = 44f;

        readonly List<BoxView> boxes = new List<BoxView>();
        readonly List<ItemView> pool = new List<ItemView>();
        GameSkin skin;
        IReadOnlyDictionary<int, string> patterns;
        SparkleBurst sparkles;
        int boxCount;

        /// <summary>本关使用的盒子，下标与盘面盒号一致。</summary>
        public IReadOnlyList<BoxView> Boxes => boxes.Take(boxCount).ToArray();

        /// <param name="shadePatterns">shadeId 到 patternId，来自色号表。</param>
        internal static BoardView Create(Transform parent, GameSkin skin, IReadOnlyDictionary<int, string> shadePatterns, Action<int> onTapBox)
        {
            var root = AddLayer(parent, "Board");
            var view = root.gameObject.AddComponent<BoardView>();
            view.skin = skin;
            view.patterns = shadePatterns;

            var backLayer = AddLayer(root, "Box Backs");
            var itemLayer = AddLayer(root, "Items");
            var frontLayer = AddLayer(root, "Box Fronts");
            var liftedLayer = AddLayer(root, "Lifted Items");
            view.sparkles = SparkleBurst.Create(root, skin);

            for (var i = 0; i < MaxBoxCount; i++)
            {
                var index = i;
                view.boxes.Add(BoxView.Create(backLayer, frontLayer, skin, index, () => onTapBox(index)));
            }

            for (var i = 0; i < MaxBoxCount * LevelCurve.Capacity; i++)
            {
                view.pool.Add(ItemView.Create(itemLayer, liftedLayer, skin, i));
            }

            return view;
        }

        /// <summary>停掉所有动画，直接摆成给定盘面。</summary>
        internal void Show(BoardState board, bool strongPattern)
        {
            sparkles.Stop();
            boxCount = board.BoxCount;
            var itemScale = LayOutBoxes(boxCount);
            var used = 0;
            for (var i = 0; i < boxCount; i++)
            {
                var content = board.GetBox(i);
                for (var slot = 0; slot < content.Count; slot++)
                {
                    var item = pool[used++];
                    var pattern = patterns[content[slot]];
                    item.Show(pattern, skin.GetLipstick(pattern, strongPattern), boxes[i].GetSlotPosition(slot), itemScale);
                    boxes[i].Push(item);
                }
            }

            foreach (var item in pool.Skip(used))
            {
                item.Hide();
            }
        }

        /// <summary>
        /// 播放一次已经结算的移动。onLand 每落入一件调用一次，参数为是否最后一件。
        /// 源盒里没有移走的同色口红落回原格。
        /// </summary>
        internal void Move(int from, int to, int count, bool fast, Action<bool> onLand)
        {
            var target = boxes[to];
            var seconds = fast ? MotionSpec.FastMoveSeconds : MotionSpec.MoveSeconds;
            var stagger = fast ? MotionSpec.FastMoveStagger : MotionSpec.MoveStagger;
            var moving = boxes[from].Pop(count);
            boxes[from].Settle();
            for (var i = 0; i < moving.Length; i++)
            {
                var item = moving[i];
                var last = i == moving.Length - 1;
                var slot = target.Items.Count;
                target.Push(item);
                item.Fly(target.GetSlotPosition(slot), i * stagger, seconds, () => onLand(last));
            }
        }

        /// <summary>整关完成：每盒扫过高光，并洒一次香槟金闪粉。</summary>
        internal void Celebrate()
        {
            for (var i = 0; i < boxCount; i++)
            {
                boxes[i].Sweep(i * MotionSpec.WinSweepStagger);
            }

            sparkles.Play();
        }

        /// <summary>4 盒以内排一行，更多时排两行，上行多放一盒。返回口红缩放。</summary>
        float LayOutBoxes(int count)
        {
            var columns = count <= MaxSingleRowBoxes ? count : (count + 1) / 2;
            var rows = count <= columns ? 1 : 2;
            var width = Mathf.Min(MaxBoxWidth, (BoardWidth - (columns - 1) * ColumnGap) / columns);
            for (var i = 0; i < boxes.Count; i++)
            {
                if (i >= count)
                {
                    boxes[i].Hide();
                    continue;
                }

                var row = i / columns;
                var inRow = row == 0 ? columns : count - columns;
                var x = (i % columns - (inRow - 1) / 2f) * (width + ColumnGap);
                var y = ((rows - 1) / 2f - row) * (BoxView.Height + RowGap);
                boxes[i].LayOut(new Vector2(x, y), width);
            }

            return Mathf.Min(1f, (width - 2f * ItemSideGap) / ItemView.Size.x);
        }

        static RectTransform AddLayer(Transform parent, string name)
        {
            var layer = UiKit.AddRect(parent, name);
            UiKit.Stretch(layer);
            return layer;
        }
    }
}
