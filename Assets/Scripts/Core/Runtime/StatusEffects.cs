using System;
using Game.Core.Events;

namespace Game.Core.Runtime
{
    /// <summary>Shared operations for the small MVP status-effect surface.</summary>
    public static class StatusEffects
    {
        private const double UnitBoundaryToleranceFactor = 0.000001d;

        public const string SlowId = "status.slow";
        public const string BurnId = "status.burn";
        public const float SlowMultiplier = 0.75f;
        public const int BurnMaxStacks = 5;
        public const int BurnDamagePerStack = 3;

        public static bool HasSlow(CombatantState target)
        {
            return Find(target, SlowId) != null;
        }

        public static void ApplySlow(CombatantState target, int turns, string sourceId)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (turns <= 0) throw new ArgumentOutOfRangeException(nameof(turns));

            StatusEffectRuntime existing = Find(target, SlowId);
            if (existing == null)
            {
                target.AddStatusEffect(
                    new StatusEffectRuntime(SlowId, turns, sourceId));
                target.NotifyStatusEffectsChanged(
                    StatusEffectsChangeKind.Applied,
                    SlowId);
                return;
            }

            existing.RemainingUnits = checked(existing.RemainingUnits + turns);
            target.NotifyStatusEffectsChanged(
                StatusEffectsChangeKind.Reapplied,
                SlowId);
        }

        public static bool HasBurn(CombatantState target)
        {
            return Find(target, BurnId) != null;
        }

        /// <summary>화상 중첩을 더하고 부분 진행도를 보존한다.</summary>
        public static void ApplyBurn(
            CombatantState target,
            int stacks,
            string sourceId)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (stacks <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stacks));
            }

            StatusEffectRuntime existing = Find(target, BurnId);
            if (existing == null)
            {
                target.AddStatusEffect(
                    new StatusEffectRuntime(
                        BurnId,
                        strength: 0,
                        remainingUnits: 0,
                        stackCount: Math.Min(stacks, BurnMaxStacks),
                        sourceId: sourceId));
                target.NotifyStatusEffectsChanged(
                    StatusEffectsChangeKind.Applied,
                    BurnId);
                return;
            }

            existing.StackCount = (int)Math.Min(
                (long)existing.StackCount + stacks,
                BurnMaxStacks);
            existing.TransferSource(sourceId);
            target.NotifyStatusEffectsChanged(
                StatusEffectsChangeKind.Reapplied,
                BurnId);
        }

        public static int GetBurnStacks(CombatantState target)
        {
            StatusEffectRuntime burn = Find(target, BurnId);
            return burn != null ? burn.StackCount : 0;
        }

        /// <summary>현재 화상 피해를 한 번 해결하되 중첩과 진행도는 변경하지 않는다.</summary>
        public static DamageResult TriggerBurn(
            CombatantState target,
            DamageResolver damageResolver)
        {
            TryTriggerBurn(target, damageResolver, out DamageResult result);
            return result;
        }

        public static bool TryTriggerBurn(
            CombatantState target,
            DamageResolver damageResolver,
            out DamageResult result)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (damageResolver == null) throw new ArgumentNullException(nameof(damageResolver));

            StatusEffectRuntime burn = Find(target, BurnId);
            if (burn == null)
            {
                result = default;
                return false;
            }

            DamageRequest request = CreateBurnDamageRequest(burn);
            result = damageResolver.Resolve(in request, target);
            return true;
        }

        /// <summary>화상을 먼저 제거하고 소비한 중첩 수를 반환한다.</summary>
        public static int ConsumeBurn(CombatantState target)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));

            for (int index = 0; index < target.StatusEffects.Count; index++)
            {
                StatusEffectRuntime effect = target.StatusEffects[index];
                if (effect.StatusEffectId != BurnId || effect.StackCount <= 0)
                {
                    continue;
                }

                int consumed = effect.StackCount;
                target.RemoveStatusEffectAt(index);
                target.NotifyStatusEffectsChanged(
                    StatusEffectsChangeKind.Removed,
                    BurnId);
                return consumed;
            }

            return 0;
        }

        /// <summary>
        /// Advances every unit-based status on the target by action-mode time.
        /// 지속시간만 가진 효과는 완료 단위를 일괄 소비하고, 화상처럼 단위마다
        /// 결과가 발생하는 효과는 완료 단위를 순서대로 해결한다.
        /// </summary>
        public static void AdvanceActionTime(
            CombatantState target,
            float deltaSeconds,
            StatusTimingConfig timingConfig)
        {
            AdvanceActionTime(
                target,
                deltaSeconds,
                timingConfig,
                new DamageResolver());
        }

        /// <summary>
        /// 공유 피해 Resolver를 사용해 액션 모드 상태 시간을 진행한다.
        /// </summary>
        public static void AdvanceActionTime(
            CombatantState target,
            float deltaSeconds,
            StatusTimingConfig timingConfig,
            DamageResolver damageResolver)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (timingConfig == null) throw new ArgumentNullException(nameof(timingConfig));
            if (damageResolver == null)
            {
                throw new ArgumentNullException(nameof(damageResolver));
            }

            if (float.IsNaN(deltaSeconds) ||
                float.IsInfinity(deltaSeconds) ||
                deltaSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(deltaSeconds),
                    deltaSeconds,
                    "Status time delta must be finite and non-negative.");
            }

            // Zero is an explicit no-op and must not normalize or remove existing runtime state.
            if (deltaSeconds == 0f)
            {
                return;
            }

            int initialCount = target.StatusEffects.Count;
            bool changed = false;
            double unitSeconds = timingConfig.ActionSecondsPerUnit;
            for (int index = target.StatusEffects.Count - 1; index >= 0; index--)
            {
                StatusEffectRuntime effect = target.StatusEffects[index];
                if (!IsActive(effect))
                {
                    target.RemoveStatusEffectAt(index);
                    changed = true;
                    continue;
                }

                if (effect.StatusEffectId == BurnId)
                {
                    AdvanceBurnActionTime(
                        target,
                        effect,
                        index,
                        deltaSeconds,
                        timingConfig.ActionSecondsPerUnit,
                        damageResolver);
                    changed = true;
                    if (target.IsDead)
                    {
                        break;
                    }

                    continue;
                }

                double accumulatedSeconds = effect.UnitProgressSeconds + (double)deltaSeconds;
                GetCompletedUnits(
                    accumulatedSeconds,
                    unitSeconds,
                    out long completedUnits,
                    out double unitProgressSeconds);

                if (completedUnits >= effect.RemainingUnits)
                {
                    target.RemoveStatusEffectAt(index);
                    changed = true;
                    continue;
                }

                effect.RemainingUnits -= (int)completedUnits;
                effect.UnitProgressSeconds = (float)unitProgressSeconds;
                changed = true;
            }

            if (changed)
            {
                target.NotifyStatusEffectsChanged(
                    target.StatusEffects.Count < initialCount
                        ? StatusEffectsChangeKind.Removed
                        : StatusEffectsChangeKind.Advanced);
            }
        }

        /// <summary>
        /// 대상의 카드 단위 상태를 한 번 처리한다.
        /// Partial action progress is retained so switching modes preserves the exact remaining duration.
        /// </summary>
        public static void AdvanceCardTurn(CombatantState target)
        {
            _ = AdvanceCardTurn(target, new DamageResolver());
        }

        /// <summary>
        /// 공유 피해 Resolver를 사용해 대상의 카드 단위 상태를 한 번 처리한다.
        /// 화상은 피해를 먼저 해결한 뒤 남은 단위를 감소시킨다.
        /// </summary>
        public static DamageResult? AdvanceCardTurn(
            CombatantState target,
            DamageResolver damageResolver)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (damageResolver == null)
            {
                throw new ArgumentNullException(nameof(damageResolver));
            }

            int initialCount = target.StatusEffects.Count;
            bool changed = false;
            string changedStatusEffectId = null;
            bool changedMultipleStatuses = false;
            DamageResult? burnDamageResult = null;
            for (int index = target.StatusEffects.Count - 1; index >= 0; index--)
            {
                StatusEffectRuntime effect = target.StatusEffects[index];
                if (!IsActive(effect))
                {
                    TrackChangedStatus(effect.StatusEffectId);
                    target.RemoveStatusEffectAt(index);
                    changed = true;
                    continue;
                }

                if (effect.StatusEffectId == BurnId)
                {
                    TrackChangedStatus(effect.StatusEffectId);
                    burnDamageResult =
                        ResolveBurnTick(target, effect, damageResolver);
                    effect.StackCount--;
                    changed = true;
                    if (effect.StackCount <= 0)
                    {
                        target.RemoveStatusEffectAt(index);
                    }

                    if (target.IsDead)
                    {
                        break;
                    }

                    continue;
                }

                if (effect.StatusEffectId != SlowId)
                {
                    continue;
                }

                effect.RemainingUnits--;
                TrackChangedStatus(effect.StatusEffectId);
                changed = true;
                if (effect.RemainingUnits <= 0)
                {
                    target.RemoveStatusEffectAt(index);
                }
            }

            if (changed)
            {
                target.NotifyStatusEffectsChanged(
                    target.StatusEffects.Count < initialCount
                        ? StatusEffectsChangeKind.Removed
                        : StatusEffectsChangeKind.Advanced,
                    changedMultipleStatuses ? null : changedStatusEffectId);
            }

            return burnDamageResult;

            void TrackChangedStatus(string statusEffectId)
            {
                if (changedStatusEffectId == null)
                {
                    changedStatusEffectId = statusEffectId;
                    return;
                }

                if (!string.Equals(
                    changedStatusEffectId,
                    statusEffectId,
                    StringComparison.Ordinal))
                {
                    changedMultipleStatuses = true;
                }
            }
        }

        private static void AdvanceBurnActionTime(
            CombatantState target,
            StatusEffectRuntime effect,
            int effectIndex,
            float deltaSeconds,
            double unitSeconds,
            DamageResolver damageResolver)
        {
            double accumulatedSeconds =
                effect.UnitProgressSeconds + (double)deltaSeconds;
            GetCompletedUnits(
                accumulatedSeconds,
                unitSeconds,
                out long completedUnits,
                out double unitProgressSeconds);

            if (completedUnits == 0)
            {
                effect.UnitProgressSeconds = (float)unitProgressSeconds;
                return;
            }

            long unitsToProcess = Math.Min(completedUnits, effect.StackCount);
            for (long unit = 0; unit < unitsToProcess; unit++)
            {
                ResolveBurnTick(target, effect, damageResolver);
                effect.StackCount--;
                effect.UnitProgressSeconds = 0f;

                if (effect.StackCount <= 0)
                {
                    target.RemoveStatusEffectAt(effectIndex);
                    return;
                }

                if (target.IsDead)
                {
                    return;
                }
            }

            effect.UnitProgressSeconds = (float)unitProgressSeconds;
        }

        private static DamageResult ResolveBurnTick(
            CombatantState target,
            StatusEffectRuntime effect,
            DamageResolver damageResolver)
        {
            DamageRequest request = CreateBurnDamageRequest(effect);
            return damageResolver.Resolve(in request, target);
        }

        private static DamageRequest CreateBurnDamageRequest(
            StatusEffectRuntime effect)
        {
            return new DamageRequest(
                effect.SourceId,
                targetId: null,
                baseDamage: checked(effect.StackCount * BurnDamagePerStack),
                cause: DamageCause.Status,
                blockPolicy: DamageBlockPolicy.RespectBlock);
        }

        private static void GetCompletedUnits(
            double accumulatedSeconds,
            double unitSeconds,
            out long completedUnits,
            out double unitProgressSeconds)
        {
            double completedUnitsValue = Math.Floor(accumulatedSeconds / unitSeconds);
            if (completedUnitsValue > long.MaxValue)
            {
                completedUnits = long.MaxValue;
                unitProgressSeconds = 0d;
                return;
            }

            completedUnits = (long)completedUnitsValue;
            unitProgressSeconds =
                accumulatedSeconds - (completedUnits * unitSeconds);

            // Float ticks can accumulate just below a mathematical boundary. Snap within a
            // unit-relative tolerance and keep the stored progress in the [0, unit) interval.
            double boundaryTolerance = unitSeconds * UnitBoundaryToleranceFactor;
            if (unitProgressSeconds <= boundaryTolerance)
            {
                // The completed-unit calculation already counted this boundary. Normalize
                // only the remainder so a tiny positive float error cannot leak into state.
                unitProgressSeconds = 0d;
            }
            else if (unitSeconds - unitProgressSeconds <= boundaryTolerance)
            {
                if (completedUnits < long.MaxValue)
                {
                    completedUnits++;
                }

                unitProgressSeconds = 0d;
            }
        }

        private static StatusEffectRuntime Find(CombatantState target, string id)
        {
            if (target == null) return null;
            for (int index = 0; index < target.StatusEffects.Count; index++)
            {
                StatusEffectRuntime effect = target.StatusEffects[index];
                if (effect.StatusEffectId == id && IsActive(effect)) return effect;
            }
            return null;
        }

        private static bool IsActive(StatusEffectRuntime effect)
        {
            return effect.StatusEffectId == BurnId
                ? effect.StackCount > 0
                : effect.RemainingUnits > 0;
        }
    }
}
