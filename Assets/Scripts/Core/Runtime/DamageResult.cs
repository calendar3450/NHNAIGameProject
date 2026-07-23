namespace Game.Core.Runtime
{
    /// <summary>피해 처리 결과 (TECH_ARCHITECTURE 14.1).</summary>
    public readonly struct DamageResult
    {
        public DamageResult(int requestedDamage, int finalDamage, int blockedDamage, int remainingHealth, bool isKilled)
        {
            RequestedDamage = requestedDamage;
            FinalDamage = finalDamage;
            BlockedDamage = blockedDamage;
            RemainingHealth = remainingHealth;
            IsKilled = isKilled;
        }

        /// <summary>요청된 기본 피해.</summary>
        public int RequestedDamage { get; }

        /// <summary>증감·최소 피해 보정을 마친, 방어도 차감 전 피해.</summary>
        public int FinalDamage { get; }

        /// <summary>방어도가 흡수한 양.</summary>
        public int BlockedDamage { get; }

        /// <summary>체력에 적용된 피해.</summary>
        public int HealthDamage => FinalDamage - BlockedDamage;

        public int RemainingHealth { get; }

        public bool IsKilled { get; }
    }
}
