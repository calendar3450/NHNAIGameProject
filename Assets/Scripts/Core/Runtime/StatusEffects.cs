using System;

namespace Game.Core.Runtime
{
    /// <summary>Shared operations for the small MVP status-effect surface.</summary>
    public static class StatusEffects
    {
        private const double UnitBoundaryToleranceFactor = 0.000001d;

        public const string SlowId = "status.slow";
        public const float SlowMultiplier = 0.75f;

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
                target.StatusEffects.Add(new StatusEffectRuntime(SlowId, turns, sourceId));
                return;
            }

            existing.StackCount = checked(existing.StackCount + turns);
        }

        /// <summary>
        /// Advances every unit-based status on the target by action-mode time.
        /// Completed units are consumed in one calculation so large injected deltas do not require per-unit loops.
        /// </summary>
        public static void AdvanceActionTime(
            CombatantState target,
            float deltaSeconds,
            StatusTimingConfig timingConfig)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (timingConfig == null) throw new ArgumentNullException(nameof(timingConfig));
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

            double unitSeconds = timingConfig.ActionSecondsPerUnit;
            for (int index = target.StatusEffects.Count - 1; index >= 0; index--)
            {
                StatusEffectRuntime effect = target.StatusEffects[index];
                if (effect.StackCount <= 0)
                {
                    target.StatusEffects.RemoveAt(index);
                    continue;
                }

                double accumulatedSeconds = effect.UnitProgressSeconds + (double)deltaSeconds;
                double completedUnits = Math.Floor(accumulatedSeconds / unitSeconds);
                double unitProgressSeconds =
                    accumulatedSeconds - (completedUnits * unitSeconds);

                // Float ticks can accumulate just below a mathematical boundary. Snap within a
                // unit-relative tolerance and keep the stored progress in the [0, unit) interval.
                double boundaryTolerance = unitSeconds * UnitBoundaryToleranceFactor;
                if (unitSeconds - unitProgressSeconds <= boundaryTolerance)
                {
                    completedUnits++;
                    unitProgressSeconds = 0d;
                }

                if (completedUnits >= effect.StackCount)
                {
                    target.StatusEffects.RemoveAt(index);
                    continue;
                }

                effect.StackCount -= (int)completedUnits;
                effect.UnitProgressSeconds = (float)unitProgressSeconds;
            }
        }

        /// <summary>
        /// Consumes one card-turn duration from the target's slow effect.
        /// Partial action progress is retained so switching modes preserves the exact remaining duration.
        /// </summary>
        public static void AdvanceCardTurn(CombatantState target)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            for (int index = target.StatusEffects.Count - 1; index >= 0; index--)
            {
                StatusEffectRuntime effect = target.StatusEffects[index];
                if (effect.StatusEffectId != SlowId) continue;
                effect.StackCount--;
                if (effect.StackCount <= 0) target.StatusEffects.RemoveAt(index);
            }
        }

        private static StatusEffectRuntime Find(CombatantState target, string id)
        {
            if (target == null) return null;
            for (int index = 0; index < target.StatusEffects.Count; index++)
            {
                StatusEffectRuntime effect = target.StatusEffects[index];
                if (effect.StatusEffectId == id && effect.StackCount > 0) return effect;
            }
            return null;
        }
    }
}
