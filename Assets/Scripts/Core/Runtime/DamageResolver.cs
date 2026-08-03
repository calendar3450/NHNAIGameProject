using System;
using System.Collections.Generic;

namespace Game.Core.Runtime
{
    /// <summary>
    /// 카드와 액션이 공유하는 단일 피해 처리 경로 (TECH_ARCHITECTURE 14, COMBAT_RULES 12.1).
    /// 처리 순서: 기본 피해 → 공격자 증감 → 대상 취약·저항 → 내림 →
    /// Block 정책 → 체력 적용 → 공격 시도 알림 → 사망 결과 반환.
    /// </summary>
    public sealed class DamageResolver
    {
        /// <summary>
        /// 유효한 Attack 타격마다 해결 순서대로 한 번 발행된다.
        /// 수치 피해 0, 무적, 완전 Block도 유효한 공격 시도에 포함한다.
        /// </summary>
        public event Action<AttackResolvedEventArgs> AttackResolved;

        internal IReadOnlyList<Exception> PublishCommittedAttack(
            in DamageRequest request,
            CombatantState source,
            CombatantState target,
            in DamageResult result)
        {
            var errors = new List<Exception>();
            if (request.Cause != DamageCause.Attack || AttackResolved == null)
            {
                return errors.AsReadOnly();
            }

            var args = new AttackResolvedEventArgs(
                source,
                target,
                request.HitIndex,
                request,
                result);
            foreach (Action<AttackResolvedEventArgs> observer in
                     AttackResolved.GetInvocationList())
            {
                try
                {
                    observer(args);
                }
                catch (Exception exception)
                {
                    errors.Add(exception);
                }
            }

            return errors.AsReadOnly();
        }

        public DamageResult Resolve(
            in DamageRequest request,
            CombatantState target,
            CombatantState source = null)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            // 이미 처치된 대상은 중복 처리하지 않는다 (COMBAT_RULES 3).
            if (target.IsDead)
            {
                return new DamageResult(
                    request.BaseDamage,
                    0,
                    0,
                    0,
                    target.CurrentHealth,
                    isKilled: true);
            }

            DamageResult result;

            // 무적 중 수치 피해는 0이지만 유효한 Attack 시도 알림은 유지한다.
            if (target.IsInvincible)
            {
                result = new DamageResult(
                    request.BaseDamage,
                    0,
                    0,
                    0,
                    target.CurrentHealth,
                    isKilled: false);
                PublishAttackIfApplicable(in request, source, target, in result);
                return result;
            }

            int damage = CalculateDamageAfterAttackerMultiplier(
                request.BaseDamage,
                request.AttackerDamageMultiplier);
            damage = ApplyTargetModifiers(damage, target);

            bool respectBlock =
                request.BlockPolicy == DamageBlockPolicy.RespectBlock;
            (int blocked, int healthDamage, bool isLethal) =
                target.ApplyDamageForResolver(damage, respectBlock);

            result = new DamageResult(
                request.BaseDamage,
                damage,
                blocked,
                healthDamage,
                target.CurrentHealth,
                isLethal);
            try
            {
                PublishAttackIfApplicable(in request, source, target, in result);
            }
            finally
            {
                // 공격 반응형 효과가 사망 알림보다 먼저 실행되도록 최종화를 미룬다.
                target.FinalizePendingDeath(isLethal);
            }

            return result;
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

            double scaled = (double)baseDamage * attackerDamageMultiplier;
            if (scaled > int.MaxValue)
            {
                throw new InvalidOperationException(
                    "공격자 피해 배율 적용 결과가 지원 범위를 초과했습니다.");
            }

            return (int)Math.Floor(scaled);
        }

        // M8(취약·저항)에서 구현.
        private static int ApplyTargetModifiers(int damage, CombatantState target) => damage;

        private void PublishAttackIfApplicable(
            in DamageRequest request,
            CombatantState source,
            CombatantState target,
            in DamageResult result)
        {
            if (request.Cause != DamageCause.Attack)
            {
                return;
            }

            AttackResolved?.Invoke(
                new AttackResolvedEventArgs(
                    source,
                    target,
                    request.HitIndex,
                    request,
                    result));
        }
    }
}
