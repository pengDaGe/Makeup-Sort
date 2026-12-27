using System;
using System.Collections;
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
        const int MaxBoxCount = 12;
        const int MaxSingleRowBoxes = 4;
        const int MaxBoxesPerRow = 6;
        const float BoardWidth = 358f;
        const float MaxBoxWidth = 72f;
        const float ItemSideGap = 4f;
        const float ColumnGap = 8f;
        const float RowGap = 44f;

        // 演示时原位口红变淡，像是被拿走了，但还看得出在哪。
        const float DemoSourceAlpha = 0.25f;

        readonly List<BoxView> boxes = new List<BoxView>();
        readonly List<ItemView> pool = new List<ItemView>();
        GameSkin skin;
        IReadOnlyDictionary<int, string> patterns;
        GameSkin.ItemTheme theme;
        bool collector;
        SparkleBurst sparkles;
        readonly List<ItemView> ghosts = new List<ItemView>();
        readonly List<ItemView> dimmed = new List<ItemView>();
        Coroutine demo;
        Move? demoMove;
        int boxCount;
        float lift;

        /// <summary>本关使用的盒子，下标与盘面盒号一致。</summary>
        public IReadOnlyList<BoxView> Boxes => boxes.Take(boxCount).ToArray();

        /// <summary>正在循环演示的提示，没有时为 null。</summary>
        public Move? DemoMove => demoMove;

        /// <summary>演示用的替身口红，不属于任何盒子。</summary>
        public IReadOnlyList<ItemView> DemoItems => ghosts.Where(g => g.gameObject.activeSelf).ToArray();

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
            var demoLayer = AddLayer(root, "Hint Demo");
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

            for (var i = 0; i < LevelCurve.Capacity; i++)
            {
                var ghost = ItemView.Create(demoLayer, demoLayer, skin, i);
                ghost.name = $"Ghost {i}";
                ghost.Hide();
                view.ghosts.Add(ghost);
            }

            return view;
        }

        /// <summary>
        /// 循环演示一步：源盒顶部的口红浮起、飞进目标盒的空位，停一下再淡出。盘面和盒内归属都不变。
        /// 同一步已经在演示时不打断。move 为 null 时停止。
        /// </summary>
        internal void SetDemo(Move? move)
        {
            if (demoMove.Equals(move))
            {
                return;
            }

            StopDemo();
            if (move is Move step)
            {
                demoMove = step;
                demo = StartCoroutine(PlayDemo(step));
            }
        }

        void StopDemo()
        {
            if (demo != null)
            {
                StopCoroutine(demo);
                demo = null;
            }

            demoMove = null;
            foreach (var ghost in ghosts)
            {
                ghost.Hide();
            }

            foreach (var item in dimmed)
            {
                item.SetAlpha(1f);
            }

            dimmed.Clear();
        }

        IEnumerator PlayDemo(Move step)
        {
            var source = boxes[step.From];
            var target = boxes[step.To];
            var bottom = source.Items.Count - step.Count;
            var landing = target.Items.Count;
            var lift = Vector2.up * MotionSpec.LiftDistance;
            var flySeconds = MotionSpec.DemoFlySeconds + (step.Count - 1) * MotionSpec.DemoStagger;
            dimmed.AddRange(source.Items.Skip(bottom));

            // 等选中的口红落回原格，再开始演示。
            yield return new WaitForSeconds(MotionSpec.DemoStartDelay);
            while (true)
            {
                for (var i = 0; i < step.Count; i++)
                {
                    var item = dimmed[i];
                    ghosts[i].Show(item.PatternId, item.Sprite, source.GetSlotPosition(bottom + i), item.BaseScale);
                }

                yield return Motion.Run(0f, MotionSpec.DemoLiftSeconds, t =>
                {
                    var k = Motion.EaseOut(t);
                    for (var i = 0; i < step.Count; i++)
                    {
                        ghosts[i].PoseLifted(source.GetSlotPosition(bottom + i) + lift * k, k);
                        dimmed[i].SetAlpha(Mathf.Lerp(1f, DemoSourceAlpha, k));
                    }
                });
                yield return Motion.Run(0f, flySeconds, t =>
                {
                    for (var i = 0; i < step.Count; i++)
                    {
                        var own = Mathf.Clamp01((t * flySeconds - i * MotionSpec.DemoStagger) / MotionSpec.DemoFlySeconds);
                        var from = source.GetSlotPosition(bottom + i) + lift;
                        ghosts[i].PoseLifted(Motion.Arc(from, target.GetSlotPosition(landing + i), Motion.EaseInOut(own)), 1f - own);
                    }
                });
                yield return new WaitForSeconds(MotionSpec.DemoHoldSeconds);
                yield return Motion.Run(0f, MotionSpec.DemoFadeSeconds, t =>
                {
                    for (var i = 0; i < step.Count; i++)
                    {
                        ghosts[i].SetAlpha(1f - t);
                        dimmed[i].SetAlpha(Mathf.Lerp(DemoSourceAlpha, 1f, t));
                    }
                });
                yield return new WaitForSeconds(MotionSpec.DemoPauseSeconds);
            }
        }

        /// <summary>底部留给道具栏时，盘面上移，免得和按钮叠在一起。</summary>
        internal void SetLift(float points) => lift = points;

        /// <summary>设置本关物品和收纳盒外观，下一次 Show 时生效。只换切图。</summary>
        /// <param name="collectorLipstick">正红口红是否已换成典藏外壳。</param>
        internal void SetLook(GameSkin.ItemTheme itemTheme, bool collectorLipstick, GameSkin.CosmeticArt boxStyle)
        {
            theme = itemTheme;
            collector = collectorLipstick;
            foreach (var item in pool.Concat(ghosts))
            {
                item.SetMask(theme.mask);
            }

            foreach (var box in boxes)
            {
                box.SetStyle(boxStyle);
            }
        }

        /// <summary>停掉所有动画，直接摆成给定盘面。未揭晓的口红显示问号。</summary>
        internal void Show(BoardState board, bool strongPattern)
        {
            StopDemo();
            StopAllCoroutines();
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
                    var revealed = board.IsRevealed(i, slot);
                    var pattern = revealed ? patterns[content[slot]] : "hidden";
                    var sprite = revealed ? skin.GetItem(theme, pattern, strongPattern, collector) : skin.lipstickHidden;
                    item.Show(pattern, sprite, boxes[i].GetSlotPosition(slot), itemScale);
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

        /// <summary>摆成撤回后的盘面，刚才移走的口红沿弧线飞回源盒。</summary>
        internal void ShowUndo(BoardState board, bool strongPattern, Move undone, bool fast, Action onDone)
        {
            var starts = LastItems(boxes[undone.To], undone.Count).Select(item => item.Position).ToArray();
            Show(board, strongPattern);
            var returning = LastItems(boxes[undone.From], undone.Count);
            var bottom = boxes[undone.From].Items.Count - undone.Count;
            var seconds = fast ? MotionSpec.FastMoveSeconds : MotionSpec.MoveSeconds;
            var stagger = fast ? MotionSpec.FastMoveStagger : MotionSpec.MoveStagger;
            for (var i = 0; i < returning.Length; i++)
            {
                var last = i == returning.Length - 1;
                returning[i].MoveTo(starts[i]);
                returning[i].Fly(boxes[undone.From].GetSlotPosition(bottom + i), i * stagger, seconds, () =>
                {
                    if (last)
                    {
                        onDone();
                    }
                });
            }
        }

        static ItemView[] LastItems(BoxView box, int count) => box.Items.Skip(box.Items.Count - count).ToArray();

        /// <summary>摆成加盒后的盘面：新空盒从底部滑入，其他盒子平滑让位。</summary>
        internal void ShowExtraBox(BoardState board, bool strongPattern, Action onDone)
        {
            var starts = Boxes.Select(box => box.Center).ToList();
            Show(board, strongPattern);
            var ends = Boxes.Select(box => box.Center).ToArray();
            starts.Add(ends[ends.Length - 1] + Vector2.down * MotionSpec.BoxSlideDistance);
            StartCoroutine(SlideBoxes(starts, ends, onDone));
        }

        IEnumerator SlideBoxes(IReadOnlyList<Vector2> starts, IReadOnlyList<Vector2> ends, Action onDone)
        {
            yield return Motion.Run(0f, MotionSpec.BoxSlideSeconds, t =>
            {
                for (var i = 0; i < ends.Count; i++)
                {
                    boxes[i].MoveTo(Vector2.Lerp(starts[i], ends[i], Motion.EaseOut(t)));
                }
            });
            onDone();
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

        /// <summary>画面仍是问号、规则已经揭晓的口红，按当前盘面露出来。返回是否揭晓了至少一件。</summary>
        internal bool RevealToMatch(BoardState board, bool strong)
        {
            var revealedAny = false;
            for (var box = 0; box < board.BoxCount; box++)
            {
                var items = boxes[box].Items;
                var content = board.GetBox(box);
                for (var slot = 0; slot < items.Count && slot < content.Count; slot++)
                {
                    if (items[slot].PatternId != "hidden" || !board.IsRevealed(box, slot))
                    {
                        continue;
                    }

                    revealedAny = true;
                    var pattern = patterns[content[slot]];
                    items[slot].Reveal(pattern, skin.GetItem(theme, pattern, strong, collector));
                }
            }

            return revealedAny;
        }

        /// <summary>第 12 关提示时，让还盖着的口红闪一下。</summary>
        internal void FlashHidden()
        {
            for (var i = 0; i < boxCount; i++)
            {
                foreach (var item in boxes[i].Items)
                {
                    if (item.PatternId == "hidden")
                    {
                        item.FlashHint();
                    }
                }
            }
        }

        /// <summary>4 盒以内排一行，11 盒以上每行最多 6 盒，其余上行多放一盒。返回口红缩放。</summary>
        float LayOutBoxes(int count)
        {
            var columns = count <= MaxSingleRowBoxes ? count : count >= 11 ? MaxBoxesPerRow : (count + 1) / 2;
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
                var y = lift + ((rows - 1) / 2f - row) * (BoxView.Height + RowGap);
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
