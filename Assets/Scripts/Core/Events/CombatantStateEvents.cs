namespace Game.Core.Events
{
    /// <summary>상태 효과 목록에서 발생한 논리 변경의 종류.</summary>
    public enum StatusEffectsChangeKind
    {
        Applied,
        Reapplied,
        Advanced,
        Removed
    }

    /// <summary>
    /// 상태 효과 변경 통지 인자. 여러 효과가 한 번의 시간 진행으로 함께
    /// 변경되어도 호출당 한 번만 발행된다.
    /// </summary>
    public readonly struct StatusEffectsChangedEventArgs
    {
        public StatusEffectsChangedEventArgs(
            StatusEffectsChangeKind kind,
            string statusEffectId)
        {
            Kind = kind;
            StatusEffectId = statusEffectId;
        }

        public StatusEffectsChangeKind Kind { get; }

        /// <summary>
        /// 단일 적용·재적용이면 해당 ID이며, 여러 효과의 진행이면 null일 수 있다.
        /// </summary>
        public string StatusEffectId { get; }
    }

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

    /// <summary>
     /// Describes why the shared Block pool changed. Presentation code uses this
     /// provenance instead of guessing from the numeric delta.
    /// </summary>
    public enum BlockChangeReason
    {
        Unknown,
        Gain,
        DamageAbsorbed,
        Expired,
        Consumed
    }

    public readonly struct BlockChangedEventArgs
    {
        public BlockChangedEventArgs(
            int previous,
            int current,
            BlockChangeReason reason)
        {
            Previous = previous;
            Current = current;
            Reason = reason;
        }

        public int Previous { get; }

        public int Current { get; }

        public BlockChangeReason Reason { get; }
    }
}
