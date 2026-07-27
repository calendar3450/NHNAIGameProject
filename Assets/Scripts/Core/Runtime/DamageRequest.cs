using System;
using System.Collections.Generic;

namespace Game.Core.Runtime
{
    /// <summary>
    /// 피해 요청 (TECH_ARCHITECTURE 14.1).
    /// 카드 효과와 탄환 충돌 모두 이 요청을 만들어 DamageResolver에 전달하며,
    /// 체력을 직접 수정하지 않는다.
    /// </summary>
    public readonly struct DamageRequest
    {
        private static readonly string[] Empty = Array.Empty<string>();

        public DamageRequest(
            string sourceId,
            string targetId,
            int baseDamage,
            DamageType damageType = DamageType.Normal,
            int hitIndex = 0,
            IReadOnlyList<string> tags = null,
            IReadOnlyList<string> appliedStatusEffectIds = null,
            float attackerDamageMultiplier = 1f,
            DamageCause cause = DamageCause.Attack,
            DamageBlockPolicy blockPolicy = DamageBlockPolicy.RespectBlock)
        {
            if (baseDamage <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(baseDamage), baseDamage, "기본 피해는 1 이상이어야 합니다.");
            }

            if (float.IsNaN(attackerDamageMultiplier)
                || float.IsInfinity(attackerDamageMultiplier)
                || attackerDamageMultiplier <= 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(attackerDamageMultiplier),
                    attackerDamageMultiplier,
                    "공격자 피해 배율은 유한한 양수여야 합니다.");
            }

            if (!Enum.IsDefined(typeof(DamageCause), cause))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(cause),
                    cause,
                    "정의되지 않은 피해 원인입니다.");
            }

            if (!Enum.IsDefined(typeof(DamageBlockPolicy), blockPolicy))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(blockPolicy),
                    blockPolicy,
                    "정의되지 않은 Block 정책입니다.");
            }

            SourceId = sourceId;
            TargetId = targetId;
            BaseDamage = baseDamage;
            DamageType = damageType;
            HitIndex = hitIndex;
            Tags = tags ?? Empty;
            AppliedStatusEffectIds = appliedStatusEffectIds ?? Empty;
            AttackerDamageMultiplier = attackerDamageMultiplier;
            Cause = cause;
            BlockPolicy = blockPolicy;
        }

        public string SourceId { get; }

        public string TargetId { get; }

        public int BaseDamage { get; }

        public DamageType DamageType { get; }

        /// <summary>다단히트(예: 5×3)에서 각 타격의 순번. 각 타격은 별도 요청으로 처리한다.</summary>
        public int HitIndex { get; }

        public IReadOnlyList<string> Tags { get; }

        /// <summary>피격 시 함께 적용할 상태 이상 ID 목록. M1에서는 보관만 하며 M8에서 처리한다.</summary>
        public IReadOnlyList<string> AppliedStatusEffectIds { get; }

        /// <summary>기본 피해에 적용할 공격자 측 피해 배율. 계산 결과는 내림하며 0이 될 수 있다.</summary>
        public float AttackerDamageMultiplier { get; }

        /// <summary>공격 반응형 효과 실행 여부를 결정하는 피해 발생 원인.</summary>
        public DamageCause Cause { get; }

        /// <summary>공유 Block을 소모할지 결정하는 정책.</summary>
        public DamageBlockPolicy BlockPolicy { get; }
    }
}
