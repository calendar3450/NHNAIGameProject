using System;

namespace Game.Core.Runtime
{
    /// <summary>피해 처리 결과 (TECH_ARCHITECTURE 14.1).</summary>
    public readonly struct DamageResult
    {
        public DamageResult(
            int requestedDamage,
            int finalDamage,
            int blockedDamage,
            int healthDamage,
            int remainingHealth,
            bool isKilled)
        {
            if (requestedDamage < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(requestedDamage));
            }

            if (finalDamage < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(finalDamage));
            }

            if (blockedDamage < 0 || blockedDamage > finalDamage)
            {
                throw new ArgumentOutOfRangeException(nameof(blockedDamage));
            }

            if (healthDamage < 0
                || (long)blockedDamage + healthDamage > finalDamage)
            {
                throw new ArgumentOutOfRangeException(nameof(healthDamage));
            }

            if (remainingHealth < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(remainingHealth));
            }

            RequestedDamage = requestedDamage;
            FinalDamage = finalDamage;
            BlockedDamage = blockedDamage;
            HealthDamage = healthDamage;
            RemainingHealth = remainingHealth;
            IsKilled = isKilled;
        }

        /// <summary>요청된 기본 피해.</summary>
        public int RequestedDamage { get; }

        /// <summary>모든 배율과 내림을 적용한, 방어도 차감 전 피해.</summary>
        public int FinalDamage { get; }

        /// <summary>방어도가 흡수한 양.</summary>
        public int BlockedDamage { get; }

        /// <summary>체력에 적용된 피해.</summary>
        public int HealthDamage { get; }

        public int RemainingHealth { get; }

        public bool IsKilled { get; }
    }
}
