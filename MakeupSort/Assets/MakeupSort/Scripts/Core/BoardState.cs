using System;
using System.Collections.Generic;

namespace MakeupSort.Core
{
    /// <summary>
    /// 不可变的盘面快照。每盒从底到顶存放 shadeId，最后一项是顶层，空盒为空列表。
    /// 移动会产生新的快照，旧快照保持不变。
    /// </summary>
    public sealed class BoardState
    {
        readonly int[][] boxes;

        public BoardState(int capacity, IReadOnlyList<IReadOnlyList<int>> boxes)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "容量必须大于 0。");
            }

            if (boxes == null)
            {
                throw new ArgumentNullException(nameof(boxes));
            }

            var copy = new int[boxes.Count][];
            for (var i = 0; i < boxes.Count; i++)
            {
                var source = boxes[i] ?? throw new ArgumentException($"第 {i} 盒为 null。", nameof(boxes));
                if (source.Count > capacity)
                {
                    throw new ArgumentException($"第 {i} 盒有 {source.Count} 件，超过容量 {capacity}。", nameof(boxes));
                }

                copy[i] = new int[source.Count];
                for (var j = 0; j < source.Count; j++)
                {
                    if (source[j] <= 0)
                    {
                        throw new ArgumentException($"第 {i} 盒第 {j} 件的 shadeId 必须大于 0。", nameof(boxes));
                    }

                    copy[i][j] = source[j];
                }
            }

            Capacity = capacity;
            this.boxes = copy;
        }

        BoardState(int capacity, int[][] ownedBoxes)
        {
            Capacity = capacity;
            boxes = ownedBoxes;
        }

        public int Capacity { get; }

        public int BoxCount => boxes.Length;

        /// <summary>返回第 index 盒从底到顶的内容，只读。</summary>
        public IReadOnlyList<int> GetBox(int index) => Array.AsReadOnly(boxes[index]);

        /// <summary>
        /// 某件物品是否已揭晓。第一版没有隐藏层，盘面上的每件都已揭晓。
        /// </summary>
        public bool IsRevealed(int boxIndex, int itemIndex)
        {
            if (itemIndex < 0 || itemIndex >= boxes[boxIndex].Length)
            {
                throw new ArgumentOutOfRangeException(nameof(itemIndex));
            }

            return true;
        }

        internal bool Contains(int boxIndex) => boxIndex >= 0 && boxIndex < boxes.Length;

        internal int[] RawBox(int index) => boxes[index];

        /// <summary>把 from 顶部的 count 件移到 to 顶部。合法性由 SortRules 负责。</summary>
        internal BoardState WithMoved(int from, int to, int count)
        {
            var source = boxes[from];
            var target = boxes[to];

            var newSource = new int[source.Length - count];
            Array.Copy(source, newSource, newSource.Length);

            var newTarget = new int[target.Length + count];
            Array.Copy(target, newTarget, target.Length);
            Array.Copy(source, newSource.Length, newTarget, target.Length, count);

            var next = (int[][])boxes.Clone();
            next[from] = newSource;
            next[to] = newTarget;
            return new BoardState(Capacity, next);
        }
    }
}
