using System;
using Game.Core.Runtime;

namespace Game.Cards
{
    public enum CardResolutionStepType
    {
        EnemyHit = 0,
        AttackReaction = 1,
        ActionEndStatus = 2
    }

    /// <summary>
    /// Immutable presentation projection for one ordered enemy-action outcome.
    /// </summary>
    public sealed class CardResolutionStep
    {
        internal CardResolutionStep(
            CardResolutionStepType stepType,
            int hitIndex,
            string statusEffectId,
            int value,
            DamageResult? damageResult)
        {
            if (hitIndex < -1)
            {
                throw new ArgumentOutOfRangeException(nameof(hitIndex));
            }

            StepType = stepType;
            HitIndex = hitIndex;
            StatusEffectId = statusEffectId;
            Value = value;
            DamageResult = damageResult;
        }

        public CardResolutionStepType StepType { get; }
        public int HitIndex { get; }
        public string StatusEffectId { get; }
        public int Value { get; }
        public DamageResult? DamageResult { get; }
    }
}
