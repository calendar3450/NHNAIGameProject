using System;

namespace Game.Core.Runtime
{
    /// <summary>Shared operations for the small MVP status-effect surface.</summary>
    public static class StatusEffects
    {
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

        /// <summary>Consumes one card-turn duration from the target's slow effect.</summary>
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
