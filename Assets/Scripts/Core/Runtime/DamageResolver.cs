using System;

namespace Game.Core.Runtime
{
    /// <summary>
    /// 카드와 액션이 공유하는 단일 피해 처리 경로 (TECH_ARCHITECTURE 14, COMBAT_RULES 12.1).
    /// 처리 순서: 기본 피해 → 공격자 증감 → 대상 취약·저항 → 최소 피해 보정 →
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

            int damage = request.BaseDamage;
            damage = ApplyAttackerModifiers(damage, in request);
            damage = ApplyTargetModifiers(damage, target);
            damage = Math.Max(damage, MinimumDamage);

            (int blocked, _) = target.ApplyDamage(damage);

            return new DamageResult(request.BaseDamage, damage, blocked, target.CurrentHealth, target.IsDead);
        }

        // M8(약화·강화)에서 구현. 배율 도입 시 합연산 후 (int)Math.Floor로 버림 처리 (COMBAT_RULES 12.2).
        private static int ApplyAttackerModifiers(int damage, in DamageRequest request) => damage;

        // M8(취약·저항)에서 구현.
        private static int ApplyTargetModifiers(int damage, CombatantState target) => damage;
    }
}
