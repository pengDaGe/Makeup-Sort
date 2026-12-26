namespace MakeupSort.Core
{
    /// <summary>
    /// 盒子顶部连续同色的一叠。空盒的 Length 和 ShadeId 都是 0。
    /// </summary>
    public readonly struct TopRun
    {
        public TopRun(int shadeId, int length)
        {
            ShadeId = shadeId;
            Length = length;
        }

        public int ShadeId { get; }

        public int Length { get; }
    }
}
