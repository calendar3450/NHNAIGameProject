using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Game.Core.Runtime;

namespace Game.Cards
{
    /// <summary>
    /// Converts supported card effects into the shared core damage request path.
    /// </summary>
    public sealed class CardEffectResolver
    {
        private readonly DamageResolver _damageResolver;

        public CardEffectResolver(DamageResolver damageResolver)
        {
            _damageResolver = damageResolver
                ?? throw new ArgumentNullException(nameof(damageResolver));
        }

        /// <summary>
        /// Resolves prevalidated damage effects in their definition order.
        /// </summary>
        public IReadOnlyList<DamageResult> ResolveDamageEffects(
            CardRuntime card,
            EnemyState target,
            CombatantState source = null)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }

            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            CardData data = card.Data;

            // Validate the complete effect list before applying damage so direct callers
            // cannot observe a partially resolved card when a later effect is unsupported.
            for (int i = 0; i < data.Effects.Length; i++)
            {
                CardEffectData effect = data.Effects[i];
                if (effect.EffectType != CardEffectType.Damage
                    || effect.TargetRule != CardTargetRule.SelectedTarget
                    || effect.BaseValue <= 0)
                {
                    throw new InvalidOperationException(
                        $"Card effect at index {i} is not a supported selected-target damage effect.");
                }
            }

            List<DamageResult> results = new List<DamageResult>(data.Effects.Length);
            for (int i = 0; i < data.Effects.Length; i++)
            {
                CardEffectData effect = data.Effects[i];
                DamageRequest request = new DamageRequest(
                    data.Id,
                    target.EnemyId,
                    effect.BaseValue,
                    hitIndex: i,
                    tags: data.Tags);
                results.Add(_damageResolver.Resolve(in request, target, source));
            }

            return new ReadOnlyCollection<DamageResult>(results);
        }

        /// <summary>
        /// Resolves a prevalidated attack card's damage and status effects in definition
        /// order. A lethal damage effect ends target-bound execution, but every effect is
        /// validated before the first mutation.
        /// </summary>
        public IReadOnlyList<DamageResult> ResolveAttackEffects(
            CardRuntime card,
            EnemyState target,
            CombatantState source = null)
        {
            if (!TryValidateAttackEffects(card, target, out string validationError))
            {
                throw new InvalidOperationException(validationError);
            }

            CardData data = card.Data;
            List<DamageResult> damageResults =
                new List<DamageResult>(data.Effects.Length);
            int hitIndex = 0;
            for (int effectIndex = 0;
                 effectIndex < data.Effects.Length && !target.IsDead;
                 effectIndex++)
            {
                CardEffectData effect = data.Effects[effectIndex];
                switch (effect.EffectType)
                {
                    case CardEffectType.Damage:
                    {
                        DamageRequest request = new DamageRequest(
                            data.Id,
                            target.EnemyId,
                            effect.BaseValue,
                            hitIndex: hitIndex,
                            tags: data.Tags);
                        damageResults.Add(
                            _damageResolver.Resolve(in request, target, source));
                        hitIndex++;
                        break;
                    }
                    case CardEffectType.ApplyStatus:
                        ApplyStatusEffect(effect, target, data.Id);
                        break;
                    default:
                        // Complete validation above makes this branch unreachable.
                        throw new InvalidOperationException(
                            $"Card effect at index {effectIndex} became unsupported after validation.");
                }
            }

            return new ReadOnlyCollection<DamageResult>(damageResults);
        }

        /// <summary>
        /// Checks all target-bound attack effects, including cumulative status overflow,
        /// without changing card, deck, target, or status state.
        /// </summary>
        internal bool TryValidateAttackEffects(
            CardRuntime card,
            EnemyState target,
            out string error)
        {
            if (card == null)
            {
                error = "Attack card is missing.";
                return false;
            }

            if (target == null)
            {
                error = "Attack target is missing.";
                return false;
            }

            if (target.IsDead)
            {
                error = "Attack target is already dead.";
                return false;
            }

            CardEffectData[] effects = card.Data.Effects;
            if (effects == null || effects.Length == 0)
            {
                error = "Attack card requires at least one effect.";
                return false;
            }

            long projectedSlowUnits = GetRemainingStatusUnits(
                target,
                StatusEffects.SlowId);
            for (int index = 0; index < effects.Length; index++)
            {
                CardEffectData effect = effects[index];
                if (effect == null
                    || effect.TargetRule != CardTargetRule.SelectedTarget)
                {
                    error =
                        $"Card effect at index {index} is not a supported selected-target effect.";
                    return false;
                }

                switch (effect.EffectType)
                {
                    case CardEffectType.Damage:
                        if (effect.BaseValue <= 0)
                        {
                            error =
                                $"Card effect at index {index} requires positive damage.";
                            return false;
                        }

                        break;
                    case CardEffectType.ApplyStatus:
                        if (!TryValidateStatusEffect(
                                effect,
                                ref projectedSlowUnits,
                                out string statusError))
                        {
                            error = $"Card effect at index {index} is invalid: {statusError}";
                            return false;
                        }

                        break;
                    default:
                        error =
                            $"Card effect at index {index} is unsupported by attack cards.";
                        return false;
                }
            }

            error = string.Empty;
            return true;
        }

        /// <summary>
        /// Resolves prevalidated block effects in their definition order.
        /// </summary>
        public int ResolveBlockEffects(CardRuntime card, PlayerState target)
        {
            ValidateBlockEffects(card, target);

            CardData data = card.Data;
            int blockGained = 0;
            for (int i = 0; i < data.Effects.Length; i++)
            {
                int value = data.Effects[i].BaseValue;
                int previousBlock = target.Block;
                target.GainBlock(value);
                blockGained += target.Block - previousBlock;
            }

            return blockGained;
        }

        public void ResolveStatusEffects(CardRuntime card, EnemyState target)
        {
            if (!TryValidateStatusEffects(card, target, out string validationError))
            {
                throw new InvalidOperationException(validationError);
            }

            foreach (CardEffectData effect in card.Data.Effects)
                ApplyStatusEffect(effect, target, card.Data.Id);
        }

        /// <summary>
        /// Prevalidates a status-only card, including cumulative slow-duration overflow.
        /// </summary>
        internal bool TryValidateStatusEffects(
            CardRuntime card,
            EnemyState target,
            out string error)
        {
            if (card == null)
            {
                error = "Status card is missing.";
                return false;
            }

            if (target == null)
            {
                error = "Status target is missing.";
                return false;
            }

            CardEffectData[] effects = card.Data.Effects;
            if (effects == null || effects.Length == 0)
            {
                error = "Status card requires at least one effect.";
                return false;
            }

            long projectedSlowUnits = GetRemainingStatusUnits(
                target,
                StatusEffects.SlowId);
            for (int index = 0; index < effects.Length; index++)
            {
                CardEffectData effect = effects[index];
                if (effect == null)
                {
                    error = $"Status effect at index {index} is missing.";
                    return false;
                }

                if (effect.EffectType != CardEffectType.ApplyStatus
                    || effect.TargetRule != CardTargetRule.SelectedTarget)
                {
                    error =
                        $"Status effect at index {index} is not a supported selected-target status effect.";
                    return false;
                }

                if (!TryValidateStatusEffect(
                        effect,
                        ref projectedSlowUnits,
                        out string statusError))
                {
                    error = $"Status effect at index {index} is invalid: {statusError}";
                    return false;
                }
            }

            error = string.Empty;
            return true;
        }

        internal void ValidateBlockEffects(CardRuntime card, PlayerState target)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }

            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            CardData data = card.Data;

            // Validate the complete effect list before applying block so direct callers
            // cannot observe a partially resolved card when a later effect is unsupported.
            long resultingBlock = target.Block;
            for (int i = 0; i < data.Effects.Length; i++)
            {
                CardEffectData effect = data.Effects[i];
                if (effect.EffectType != CardEffectType.GainBlock
                    || effect.TargetRule != CardTargetRule.Self
                    || effect.BaseValue <= 0)
                {
                    throw new InvalidOperationException(
                        $"Card effect at index {i} is not a supported self-target block effect.");
                }

                resultingBlock += effect.BaseValue;
                if (resultingBlock > int.MaxValue)
                {
                    throw new InvalidOperationException(
                        $"Card effect at index {i} would exceed the supported block range.");
                }
            }
        }

        private static bool TryValidateStatusEffect(
            CardEffectData effect,
            ref long projectedSlowUnits,
            out string error)
        {
            if (effect == null)
            {
                error = "Status effect is missing.";
                return false;
            }

            if (float.IsNaN(effect.Duration)
                || float.IsInfinity(effect.Duration)
                || effect.Duration <= 0f)
            {
                error = "Status duration must be finite and positive.";
                return false;
            }

            double roundedDuration = Math.Ceiling(effect.Duration);
            if (roundedDuration > int.MaxValue)
            {
                error = "Status duration exceeds the supported range.";
                return false;
            }

            int durationUnits = (int)roundedDuration;
            if (effect.StatusEffectId == StatusEffects.SlowId)
            {
                if (effect.BaseValue != 0)
                {
                    error = "Slow does not accept a strength value.";
                    return false;
                }

                projectedSlowUnits += durationUnits;
                if (projectedSlowUnits > int.MaxValue)
                {
                    error = "Slow duration would exceed the supported range.";
                    return false;
                }

                error = string.Empty;
                return true;
            }

            if (effect.StatusEffectId == StatusEffects.BurnId)
            {
                if (effect.BaseValue <= 0)
                {
                    error = "Burn strength must be positive.";
                    return false;
                }

                error = string.Empty;
                return true;
            }

            error = $"Unsupported status ID: {effect.StatusEffectId}.";
            return false;
        }

        private static void ApplyStatusEffect(
            CardEffectData effect,
            EnemyState target,
            string sourceId)
        {
            int durationUnits = (int)Math.Ceiling(effect.Duration);
            if (effect.StatusEffectId == StatusEffects.SlowId)
            {
                StatusEffects.ApplySlow(target, durationUnits, sourceId);
                return;
            }

            if (effect.StatusEffectId == StatusEffects.BurnId)
            {
                StatusEffects.ApplyBurn(
                    target,
                    effect.BaseValue,
                    durationUnits,
                    sourceId);
                return;
            }

            throw new InvalidOperationException(
                $"Unsupported status ID: {effect.StatusEffectId}.");
        }

        private static int GetRemainingStatusUnits(
            CombatantState target,
            string statusId)
        {
            for (int index = 0; index < target.StatusEffects.Count; index++)
            {
                StatusEffectRuntime effect = target.StatusEffects[index];
                if (effect.StatusEffectId == statusId
                    && effect.RemainingUnits > 0)
                {
                    return effect.RemainingUnits;
                }
            }

            return 0;
        }
    }
}
