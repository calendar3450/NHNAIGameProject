using System;
using System.Collections.Generic;
using Game.Core.Runtime;

namespace Game.Cards
{
    public readonly struct CardCombatPreviewForecast
    {
        public CardCombatPreviewForecast(IReadOnlyList<int> adjustedDirectDamageHits)
        {
            AdjustedDirectDamageHits = adjustedDirectDamageHits
                ?? throw new ArgumentNullException(nameof(adjustedDirectDamageHits));
        }

        public IReadOnlyList<int> AdjustedDirectDamageHits { get; }
    }

    public readonly struct CardEndTurnStatusForecast
    {
        public CardEndTurnStatusForecast(int rawDamage, bool isLethal)
        {
            RawDamage = rawDamage;
            IsLethal = isLethal;
        }

        public int RawDamage { get; }

        public bool IsLethal { get; }
    }

    /// <summary>
    /// Computes card-combat values shown by UI without owning presentation or
    /// mutating battle state.
    /// </summary>
    public static class CardCombatForecast
    {
        public static bool TryCreateSlowAttackPreview(
            CardData data,
            PlayerState player,
            EnemyState target,
            out CardCombatPreviewForecast forecast)
        {
            forecast = default;
            if (data == null
                || data.CardType != CardType.Attack
                || !StatusEffects.HasSlow(player)
                || data.Effects == null)
            {
                return false;
            }

            var adjustedHits = new List<int>();
            for (int index = 0; index < data.Effects.Length; index++)
            {
                CardEffectData effect = data.Effects[index];
                if (effect == null)
                {
                    continue;
                }

                if (!TryGetDirectDamageBeforeSlow(
                        effect,
                        player,
                        target,
                        out int directDamage))
                {
                    continue;
                }

                adjustedHits.Add((int)Math.Floor(
                    directDamage * (double)StatusEffects.SlowMultiplier));
            }

            if (adjustedHits.Count == 0)
            {
                return false;
            }

            forecast = new CardCombatPreviewForecast(adjustedHits.ToArray());
            return true;
        }

        public static CardEndTurnStatusForecast CreateEndTurnStatus(
            PlayerState player)
        {
            int burnStacks = StatusEffects.GetBurnStacks(player);
            int rawDamage = checked(
                burnStacks * StatusEffects.BurnDamagePerStack);
            return new CardEndTurnStatusForecast(
                rawDamage,
                player != null
                    && rawDamage > 0
                    && rawDamage >= player.CurrentHealth);
        }

        private static bool TryGetDirectDamageBeforeSlow(
            CardEffectData effect,
            PlayerState player,
            EnemyState target,
            out int damage)
        {
            int cardSpecificDamage;
            switch (effect.EffectType)
            {
                case CardEffectType.Damage:
                    cardSpecificDamage = effect.BaseValue;
                    break;
                case CardEffectType.DamageFromBlock:
                    if (!CardEffectResolver.TryCalculateFormulaDamage(
                        effect.BaseValue,
                        player?.Block ?? 0,
                        effect.Multiplier,
                        out cardSpecificDamage))
                    {
                        damage = 0;
                        return false;
                    }
                    break;
                case CardEffectType.ConsumeStatusForDamage:
                    if (!CardEffectResolver.TryCalculateFormulaDamage(
                        0,
                        StatusEffects.GetBurnStacks(target),
                        effect.Multiplier,
                        out cardSpecificDamage))
                    {
                        damage = 0;
                        return false;
                    }
                    break;
                default:
                    damage = 0;
                    return false;
            }

            return CardEffectResolver.TryCalculateFinalDirectDamage(
                       cardSpecificDamage,
                       effect.FinalDamageMultiplier,
                       out damage)
                   && damage > 0;
        }
    }
}
