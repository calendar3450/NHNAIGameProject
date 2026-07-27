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
            if (card == null) throw new ArgumentNullException(nameof(card));
            if (target == null) throw new ArgumentNullException(nameof(target));

            foreach (CardEffectData effect in card.Data.Effects)
            {
                if (effect.EffectType != CardEffectType.ApplyStatus
                    || effect.TargetRule != CardTargetRule.SelectedTarget
                    || effect.StatusEffectId != StatusEffects.SlowId
                    || effect.Duration <= 0f)
                {
                    throw new InvalidOperationException("Unsupported status card effect.");
                }

                StatusEffects.ApplySlow(target, (int)Math.Ceiling(effect.Duration), card.Data.Id);
            }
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
    }
}
