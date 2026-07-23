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
            EnemyState target)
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
                results.Add(_damageResolver.Resolve(in request, target));
            }

            return new ReadOnlyCollection<DamageResult>(results);
        }
    }
}
