using System;
using System.Collections.Generic;
using Game.Core.Runtime;

namespace Game.Cards
{
    /// <summary>
    /// Coordinates validation and execution of supported attack cards.
    /// </summary>
    public sealed class CardBattleController
    {
        private readonly BattleContext _battleContext;
        private readonly DeckRuntime _deckRuntime;
        private readonly CardEffectResolver _effectResolver;

        public CardBattleController(
            BattleContext battleContext,
            DeckRuntime deckRuntime,
            CardEffectResolver effectResolver)
        {
            _battleContext = battleContext
                ?? throw new ArgumentNullException(nameof(battleContext));
            _deckRuntime = deckRuntime
                ?? throw new ArgumentNullException(nameof(deckRuntime));
            _effectResolver = effectResolver
                ?? throw new ArgumentNullException(nameof(effectResolver));
        }

        /// <summary>
        /// Raised once after energy, damage, and discard operations all succeed.
        /// </summary>
        public event Action<CardPlayResult> OnCardPlayed;

        /// <summary>
        /// Validates the complete request before spending energy or mutating combat state.
        /// </summary>
        public CardPlayResult TryPlayAttackCard(CardRuntime card, EnemyState requestedTarget)
        {
            CardPlayFailureReason failureReason = Validate(card, requestedTarget);
            if (failureReason != CardPlayFailureReason.None)
            {
                return new CardPlayResult(failureReason, card, requestedTarget);
            }

            if (!_deckRuntime.TrySpendEnergy(card.Data.Cost))
            {
                throw new InvalidOperationException(
                    "Energy became unavailable after the card play request was validated.");
            }

            IReadOnlyList<DamageResult> damageResults =
                _effectResolver.ResolveDamageEffects(card, requestedTarget);

            if (!_deckRuntime.TryDiscardFromHand(card))
            {
                throw new InvalidOperationException(
                    "The played card left the hand before it could be discarded.");
            }

            CardPlayResult result = new CardPlayResult(
                CardPlayFailureReason.None,
                card,
                requestedTarget,
                damageResults);
            OnCardPlayed?.Invoke(result);
            return result;
        }

        private CardPlayFailureReason Validate(CardRuntime card, EnemyState requestedTarget)
        {
            if (_battleContext.BattleResult != BattleResult.None
                || _battleContext.CurrentBattleMode == BattleMode.BattleResolving
                || _battleContext.CurrentBattleMode == BattleMode.BattleEnded)
            {
                return CardPlayFailureReason.BattleEnded;
            }

            if (_battleContext.PlayerState.IsDead)
            {
                return CardPlayFailureReason.PlayerDead;
            }

            if (_battleContext.CurrentBattleMode != BattleMode.CardMode)
            {
                return CardPlayFailureReason.NotInCardMode;
            }

            if (!_battleContext.IsCardDuelActive)
            {
                return CardPlayFailureReason.CardDuelInactive;
            }

            if (card == null)
            {
                return CardPlayFailureReason.CardMissing;
            }

            if (!ContainsReference(_deckRuntime.Hand, card))
            {
                return CardPlayFailureReason.CardNotInHand;
            }

            CardData data = card.Data;
            if (data.CardType != CardType.Attack
                || data.TargetType != CardTargetType.SingleEnemy)
            {
                return CardPlayFailureReason.UnsupportedCard;
            }

            for (int i = 0; i < data.Effects.Length; i++)
            {
                CardEffectData effect = data.Effects[i];
                if (effect.EffectType != CardEffectType.Damage
                    || effect.TargetRule != CardTargetRule.SelectedTarget
                    || effect.BaseValue <= 0)
                {
                    return CardPlayFailureReason.UnsupportedEffect;
                }
            }

            if (requestedTarget == null)
            {
                return CardPlayFailureReason.TargetMissing;
            }

            if (!ContainsReference(_battleContext.EnemyStates, requestedTarget)
                || !ReferenceEquals(_battleContext.SelectedCardTarget, requestedTarget))
            {
                return CardPlayFailureReason.TargetNotSelected;
            }

            if (requestedTarget.IsDead)
            {
                return CardPlayFailureReason.TargetDead;
            }

            if (_deckRuntime.CurrentEnergy < data.Cost)
            {
                return CardPlayFailureReason.InsufficientEnergy;
            }

            return CardPlayFailureReason.None;
        }

        private static bool ContainsReference<T>(IReadOnlyList<T> items, T item)
            where T : class
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (ReferenceEquals(items[i], item))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
