namespace MakeupSort.LevelTools
{
    /// <summary>
    /// 固定算法（SplitMix64）的随机数。System.Random 的序列不保证跨运行时一致，
    /// 关卡复现不能依赖它。
    /// </summary>
    public sealed class StableRandom
    {
        ulong state;

        public StableRandom(int seed)
        {
            state = unchecked((ulong)seed);
        }

        /// <summary>返回 0 到 maxExclusive - 1。</summary>
        public int Next(int maxExclusive)
        {
            unchecked
            {
                state += 0x9E3779B97F4A7C15UL;
                var z = state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return (int)(z % (ulong)maxExclusive);
            }
        }
    }
}
