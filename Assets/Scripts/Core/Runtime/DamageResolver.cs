using System;

namespace Game.Core.Runtime
{
    /// <summary>
    /// 카드와 액션이 공유하는 단일 피해 처리 경로 (TECH_ARCHITECTURE 14, COMBAT_RULES 12.1).
    /// 처리 순서: 기본 피해 → 최소 기본 피해 보정 → 공격자 증감 → 대상 취약·저항 →
    /// 방어도 차감 → 체력 적용 → 사망 판정.
    /// </summary>
    public sealed class DamageResolver
    {
        /// <summary>최소 피해 (COMBAT_RULES 12.2). 방어도 차감 전에 적용한다.</summary>
        public const int MinimumDamage = 3;

        public DamageResult Resolve(in DamageRequest request, CombatantState target)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            // 이미 처치된 대상은 중복 처리하지 않는다 (COMBAT_RULES 3).
            if (target.IsDead)
            {
                return new DamageResult(request.BaseDamage, 0, 0, target.CurrentHealth, isKilled: true);
            }

            // 무적 중 피해 0 (COMBAT_RULES 12.2): 방어도도 소모하지 않고 이벤트도 발행하지 않는다.
            if (target.IsInvincible)
            {
                return new DamageResult(request.BaseDamage, 0, 0, target.CurrentHealth, isKilled: false);
            }

            int damage = CalculateDamageAfterAttackerMultiplier(
                request.BaseDamage,
                request.AttackerDamageMultiplier);
            damage = ApplyTargetModifiers(damage, target);

            (int blocked, _) = target.ApplyDamage(damage);

            return new DamageResult(request.BaseDamage, damage, blocked, target.CurrentHealth, target.IsDead);
        }

        public static int CalculateDamageAfterAttackerMultiplier(
            int baseDamage,
            float attackerDamageMultiplier)
        {
            if (baseDamage <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(baseDamage));
            }

            if (float.IsNaN(attackerDamageMultiplier)
                || float.IsInfinity(attackerDamageMultiplier)
                || attackerDamageMultiplier <= 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(attackerDamageMultiplier));
            }

            int minimumAdjustedDamage = Math.Max(baseDamage, MinimumDamage);
            double scaled =
                (double)minimumAdjustedDamage * attackerDamageMultiplier;
            if (scaled > int.MaxValue)
            {
                throw new InvalidOperationException(
                    "공격자 피해 배율 적용 결과가 지원 범위를 초과했습니다.");
            }

            return Math.Max(1, (int)Math.Floor(scaled));
        }

        // M8(취약·저항)에서 구현.
        private static int ApplyTargetModifiers(int damage, CombatantState target) => damage;
    }
}
