using System;

namespace MakeupSort.Core
{
    /// <summary>
    /// 一次移动。Count 是实际放入件数，对应关卡 JSON 见证解里的 k。
    /// </summary>
    public readonly struct Move : IEquatable<Move>
    {
        public Move(int from, int to, int count)
        {
            From = from;
            To = to;
            Count = count;
        }

        public int From { get; }

        public int To { get; }

        public int Count { get; }

        public bool Equals(Move other) => From == other.From && To == other.To && Count == other.Count;

        public override bool Equals(object obj) => obj is Move other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(From, To, Count);

        public override string ToString() => $"{From}->{To} x{Count}";
    }
}
