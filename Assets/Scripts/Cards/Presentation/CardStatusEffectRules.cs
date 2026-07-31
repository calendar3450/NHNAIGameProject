using System;
using Game.Core.Runtime;

namespace Game.Cards.Presentation
{
    /// <summary>
    /// Resolver와 UI가 함께 사용하는 상태 카드 정규화 결과다.
    /// </summary>
    public readonly struct CardStatusEffectValues
    {
        public CardStatusEffectValues(
            string statusEffectId,
            int strength,
            int durationUnits,
            int stackCount = 0)
        {
            StatusEffectId = statusEffectId;
            Strength = strength;
            DurationUnits = durationUnits;
            StackCount = stackCount;
        }

        public string StatusEffectId { get; }

        public int Strength { get; }

        public int DurationUnits { get; }

        public int StackCount { get; }
    }

    /// <summary>
    /// 상태 적용 수치의 단일 정규화 경로. Duration은 항상 올림하며,
    /// 둔화는 지속 단위만, 화상은 강도와 지속 단위를 사용한다.
    /// </summary>
    public static class CardStatusEffectRules
    {
        public static bool TryNormalize(
            CardEffectData effect,
            out CardStatusEffectValues values,
            out string error)
        {
            values = default;
            if (effect == null)
            {
                error = "Status effect is missing.";
                return false;
            }

            if (effect.EffectType != CardEffectType.ApplyStatus)
            {
                error = "Effect is not a status application.";
                return false;
            }

            if (float.IsNaN(effect.Duration)
                || float.IsInfinity(effect.Duration)
                || effect.Duration < 0f)
            {
                error = "Status duration must be finite and non-negative.";
                return false;
            }

            if (effect.StatusEffectId == StatusEffects.SlowId)
            {
                if (effect.Duration <= 0f)
                {
                    error = "Slow duration must be positive.";
                    return false;
                }

                if (effect.BaseValue != 0)
                {
                    error = "Slow does not accept a strength value.";
                    return false;
                }

                double roundedDuration = Math.Ceiling(effect.Duration);
                if (roundedDuration > int.MaxValue)
                {
                    error = "Status duration exceeds the supported range.";
                    return false;
                }

                values = new CardStatusEffectValues(
                    StatusEffects.SlowId,
                    strength: 0,
                    durationUnits: (int)roundedDuration);
                error = string.Empty;
                return true;
            }

            if (effect.StatusEffectId == StatusEffects.BurnId)
            {
                if (effect.BaseValue != 0 || effect.Duration != 0f)
                {
                    error = "Burn uses StackCount only.";
                    return false;
                }

                values = new CardStatusEffectValues(
                    StatusEffects.BurnId,
                    strength: 0,
                    durationUnits: 0,
                    stackCount: effect.StackCount);
                error = string.Empty;
                return true;
            }

            error = $"Unsupported status ID: {effect.StatusEffectId}.";
            return false;
        }
    }
}
