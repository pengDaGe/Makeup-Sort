using System;
using System.Collections.Generic;

namespace MakeupSort.Core
{
    /// <summary>
    /// 不可变的盘面快照。每盒从底到顶存放 shadeId，最后一项是顶层，空盒为空列表。
    /// 移动会产生新的快照，旧快照保持不变。揭晓状态跟着物品走，撤回时一起恢复。
    /// </summary>
    public sealed class BoardState
    {
        readonly int[][] boxes;
        readonly bool[][] revealed;

        public BoardState(int capacity, IReadOnlyList<IReadOnlyList<int>> boxes)
            : this(capacity, boxes, null)
        {
        }

        /// <param name="hiddenMask">
        /// 开局未揭晓的位置，编码为 盒号 × 容量 + 从底往上的下标。盒顶必须已揭晓。
        /// </param>
        public BoardState(int capacity, IReadOnlyList<IReadOnlyList<int>> boxes, IReadOnlyList<int> hiddenMask)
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
            var flags = new bool[boxes.Count][];
            for (var i = 0; i < boxes.Count; i++)
            {
                var source = boxes[i] ?? throw new ArgumentException($"第 {i} 盒为 null。", nameof(boxes));
                if (source.Count > capacity)
                {
                    throw new ArgumentException($"第 {i} 盒有 {source.Count} 件，超过容量 {capacity}。", nameof(boxes));
                }

                copy[i] = new int[source.Count];
                flags[i] = new bool[source.Count];
                for (var j = 0; j < source.Count; j++)
                {
                    if (source[j] <= 0)
                    {
                        throw new ArgumentException($"第 {i} 盒第 {j} 件的 shadeId 必须大于 0。", nameof(boxes));
                    }

                    copy[i][j] = source[j];
                    flags[i][j] = true;
                }
            }

            if (hiddenMask != null)
            {
                foreach (var slot in hiddenMask)
                {
                    var box = slot / capacity;
                    var index = slot % capacity;
                    if (slot < 0 || box >= copy.Length || index >= copy[box].Length || index == copy[box].Length - 1)
                    {
                        throw new ArgumentException($"遮盖位置 {slot} 没有物品，或落在盒顶。", nameof(hiddenMask));
                    }

                    flags[box][index] = false;
                }
            }

            Capacity = capacity;
            this.boxes = copy;
            revealed = flags;
        }

        BoardState(int capacity, int[][] ownedBoxes, bool[][] ownedRevealed)
        {
            Capacity = capacity;
            boxes = ownedBoxes;
            revealed = ownedRevealed;
        }

        public int Capacity { get; }

        public int BoxCount => boxes.Length;

        /// <summary>返回第 index 盒从底到顶的内容，只读。</summary>
        public IReadOnlyList<int> GetBox(int index) => Array.AsReadOnly(boxes[index]);

        public bool IsRevealed(int boxIndex, int itemIndex)
        {
            if (itemIndex < 0 || itemIndex >= boxes[boxIndex].Length)
            {
                throw new ArgumentOutOfRangeException(nameof(itemIndex));
            }

            return revealed[boxIndex][itemIndex];
        }

        /// <summary>当前仍未揭晓的位置，编码与开局 hiddenMask 相同。</summary>
        public int[] GetHiddenMask()
        {
            var hidden = new List<int>();
            for (var box = 0; box < boxes.Length; box++)
            {
                for (var index = 0; index < boxes[box].Length; index++)
                {
                    if (!revealed[box][index])
                    {
                        hidden.Add(box * Capacity + index);
                    }
                }
            }

            return hidden.ToArray();
        }

        internal bool Contains(int boxIndex) => boxIndex >= 0 && boxIndex < boxes.Length;

        internal int[] RawBox(int index) => boxes[index];

        internal bool[] RawRevealed(int index) => revealed[index];

        /// <summary>把 from 顶部的 count 件移到 to 顶部。合法性由 SortRules 负责。</summary>
        internal BoardState WithMoved(int from, int to, int count)
        {
            var source = boxes[from];
            var target = boxes[to];
            var sourceFlags = revealed[from];
            var targetFlags = revealed[to];

            var newSource = new int[source.Length - count];
            var newSourceFlags = new bool[sourceFlags.Length - count];
            Array.Copy(source, newSource, newSource.Length);
            Array.Copy(sourceFlags, newSourceFlags, newSourceFlags.Length);
            if (newSource.Length > 0)
            {
                // 新露出来的盒顶揭晓。只揭晓这一件。
                newSourceFlags[newSourceFlags.Length - 1] = true;
            }

            var newTarget = new int[target.Length + count];
            var newTargetFlags = new bool[targetFlags.Length + count];
            Array.Copy(target, newTarget, target.Length);
            Array.Copy(targetFlags, newTargetFlags, targetFlags.Length);
            Array.Copy(source, newSource.Length, newTarget, target.Length, count);
            Array.Copy(sourceFlags, newSourceFlags.Length, newTargetFlags, targetFlags.Length, count);

            if (newTarget.Length == Capacity && AllSame(newTarget))
            {
                for (var i = 0; i < newTargetFlags.Length; i++)
                {
                    newTargetFlags[i] = true;
                }
            }

            var nextBoxes = (int[][])boxes.Clone();
            var nextFlags = (bool[][])revealed.Clone();
            nextBoxes[from] = newSource;
            nextFlags[from] = newSourceFlags;
            nextBoxes[to] = newTarget;
            nextFlags[to] = newTargetFlags;
            return new BoardState(Capacity, nextBoxes, nextFlags);
        }

        /// <summary>在末尾加一只空盒。原物品和揭晓状态不变。</summary>
        public BoardState WithExtraBox()
        {
            var nextBoxes = new int[boxes.Length + 1][];
            var nextFlags = new bool[revealed.Length + 1][];
            Array.Copy(boxes, nextBoxes, boxes.Length);
            Array.Copy(revealed, nextFlags, revealed.Length);
            nextBoxes[boxes.Length] = Array.Empty<int>();
            nextFlags[revealed.Length] = Array.Empty<bool>();
            return new BoardState(Capacity, nextBoxes, nextFlags);
        }

        static bool AllSame(int[] box)
        {
            for (var i = 1; i < box.Length; i++)
            {
                if (box[i] != box[0])
                {
                    return false;
                }
            }

            return box.Length > 0;
        }
    }
}
