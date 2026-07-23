namespace Game.Core.Events
{
    /// <summary>체력 변경 통지 인자. Delta가 음수면 피해, 양수면 회복이다.</summary>
    public readonly struct HealthChangedEventArgs
    {
        public HealthChangedEventArgs(int previous, int current, int max)
        {
            Previous = previous;
            Current = current;
            Max = max;
        }

        public int Previous { get; }

        public int Current { get; }

        public int Max { get; }

        public int Delta => Current - Previous;
    }

    /// <summary>방어도 변경 통지 인자.</summary>
    public readonly struct BlockChangedEventArgs
    {
        public BlockChangedEventArgs(int previous, int current)
        {
            Previous = previous;
            Current = current;
        }

        public int Previous { get; }

        public int Current { get; }
    }
}
