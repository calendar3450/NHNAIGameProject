using System;
using System.Collections.Generic;
using Game.Core.Runtime;

namespace Game.Cards
{
    /// <summary>
    /// Coordinates validation and execution of supported cards.
    /// </summary>
    public sealed class CardBattleController
    {
        private readonly BattleContext _battleContext;
        private readonly DeckRuntime _deckRuntime;
        private readonly CardEffectResolver _effectResolver;
        private bool _isResolvingCardPlay;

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
            CardPlayFailureReason failureReason = ValidateCommon(card);
            if (failureReason != CardPlayFailureReason.None)
            {
                return new CardPlayResult(failureReason, card, requestedTarget);
            }

            failureReason = ValidateAttackCard(card, requestedTarget);
            if (failureReason != CardPlayFailureReason.None)
            {
                return new CardPlayResult(failureReason, card, requestedTarget);
            }

            failureReason = ValidateEnergy(card);
            if (failureReason != CardPlayFailureReason.None)
            {
                return new CardPlayResult(failureReason, card, requestedTarget);
            }

            IReadOnlyList<DamageResult> damageResults;
            _isResolvingCardPlay = true;
            try
            {
                damageResults = _effectResolver.ResolveAttackEffects(
                    card,
                    requestedTarget,
                    _battleContext.PlayerState);

                if (!_deckRuntime.TryCommitCardPlay(card, card.Data.Cost))
                {
                    throw new InvalidOperationException(
                        "Card play settlement became unavailable after the request was validated.");
                }
            }
            finally
            {
                _isResolvingCardPlay = false;
            }

            CardPlayResult result = new CardPlayResult(
                CardPlayFailureReason.None,
                card,
                requestedTarget,
                damageResults);
            OnCardPlayed?.Invoke(result);
            return result;
        }

        /// <summary>
        /// Validates and resolves a supported self-target defense card.
        /// </summary>
        public CardPlayResult TryPlayDefenseCard(CardRuntime card)
        {
            CardPlayFailureReason failureReason = ValidateCommon(card);
            if (failureReason != CardPlayFailureReason.None)
            {
                return new CardPlayResult(failureReason, card, target: null);
            }

            failureReason = ValidateDefenseCard(card);
            if (failureReason != CardPlayFailureReason.None)
            {
                return new CardPlayResult(failureReason, card, target: null);
            }

            // Confirm the full block operation can succeed before spending energy.
            _effectResolver.ValidateBlockEffects(card, _battleContext.PlayerState);

            failureReason = ValidateEnergy(card);
            if (failureReason != CardPlayFailureReason.None)
            {
                return new CardPlayResult(failureReason, card, target: null);
            }

            if (!_deckRuntime.TrySpendEnergy(card.Data.Cost))
            {
                throw new InvalidOperationException(
                    "Energy became unavailable after the card play request was validated.");
            }

            int blockGained =
                _effectResolver.ResolveBlockEffects(card, _battleContext.PlayerState);

            if (!_deckRuntime.TryDiscardFromHand(card))
            {
                throw new InvalidOperationException(
                    "The played card left the hand before it could be discarded.");
            }

            CardPlayResult result = new CardPlayResult(
                CardPlayFailureReason.None,
                card,
                target: null,
                blockGained: blockGained);
            OnCardPlayed?.Invoke(result);
            return result;
        }

        /// <summary>
        /// Validates and resolves a supported self-target draw card.
        /// </summary>
        public CardPlayResult TryPlayDrawCard(CardRuntime card)
        {
            CardPlayFailureReason failureReason = ValidateCommon(card);
            if (failureReason != CardPlayFailureReason.None)
            {
                return new CardPlayResult(failureReason, card, target: null);
            }

            failureReason = ValidateDrawCard(card, out int requestedDraws);
            if (failureReason != CardPlayFailureReason.None)
            {
                return new CardPlayResult(failureReason, card, target: null);
            }

            failureReason = ValidateEnergy(card);
            if (failureReason != CardPlayFailureReason.None)
            {
                return new CardPlayResult(failureReason, card, target: null);
            }

            int cardsDrawn = _deckRuntime.Draw(
                requestedDraws,
                () =>
                {
                    if (!_deckRuntime.TrySpendEnergy(card.Data.Cost))
                    {
                        throw new InvalidOperationException(
                            "Energy became unavailable after the card play request was validated.");
                    }
                });
            if (!_deckRuntime.TryDiscardFromHand(card))
            {
                throw new InvalidOperationException(
                    "The played card left the hand before it could be discarded.");
            }

            CardPlayResult result = new CardPlayResult(
                CardPlayFailureReason.None,
                card,
                target: null,
                cardsDrawn: cardsDrawn);
            OnCardPlayed?.Invoke(result);
            return result;
        }

        /// <summary>Applies a supported selected-enemy status card.</summary>
        public CardPlayResult TryPlayStatusCard(CardRuntime card, EnemyState requestedTarget)
        {
            CardPlayFailureReason failureReason = ValidateCommon(card);
            if (failureReason != CardPlayFailureReason.None)
                return new CardPlayResult(failureReason, card, requestedTarget);

            if (card.Data.CardType != CardType.Debuff
                || card.Data.TargetType != CardTargetType.SingleEnemy
                || requestedTarget == null
                || !ReferenceEquals(_battleContext.SelectedCardTarget, requestedTarget)
                || requestedTarget.IsDead)
                return new CardPlayResult(CardPlayFailureReason.UnsupportedCard, card, requestedTarget);

            if (!_effectResolver.TryValidateStatusEffects(
                    card,
                    requestedTarget,
                    out _))
                return new CardPlayResult(CardPlayFailureReason.UnsupportedEffect, card, requestedTarget);

            failureReason = ValidateEnergy(card);
            if (failureReason != CardPlayFailureReason.None)
                return new CardPlayResult(failureReason, card, requestedTarget);
            if (!_deckRuntime.TrySpendEnergy(card.Data.Cost))
                throw new InvalidOperationException("Energy became unavailable after the card play request was validated.");

            _effectResolver.ResolveStatusEffects(card, requestedTarget);
            if (!_deckRuntime.TryDiscardFromHand(card))
                throw new InvalidOperationException("The played card left the hand before it could be discarded.");

            CardPlayResult result = new CardPlayResult(CardPlayFailureReason.None, card, requestedTarget);
            OnCardPlayed?.Invoke(result);
            return result;
        }

        private CardPlayFailureReason ValidateCommon(CardRuntime card)
        {
            if (_isResolvingCardPlay)
            {
                return CardPlayFailureReason.CardTurnLocked;
            }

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

            if (_battleContext.IsCardTurnResolving)
            {
                return CardPlayFailureReason.CardTurnLocked;
            }

            if (card == null)
            {
                return CardPlayFailureReason.CardMissing;
            }

            if (!ContainsReference(_deckRuntime.Hand, card))
            {
                return CardPlayFailureReason.CardNotInHand;
            }

            return CardPlayFailureReason.None;
        }

        private CardPlayFailureReason ValidateEnergy(CardRuntime card)
        {
            return _deckRuntime.CurrentEnergy < card.Data.Cost
                ? CardPlayFailureReason.InsufficientEnergy
                : CardPlayFailureReason.None;
        }

        private CardPlayFailureReason ValidateAttackCard(
            CardRuntime card,
            EnemyState requestedTarget)
        {
            CardData data = card.Data;
            if (data.CardType != CardType.Attack
                || data.TargetType != CardTargetType.SingleEnemy)
            {
                return CardPlayFailureReason.UnsupportedCard;
            }

            // Runtime cards reference static data, but ScriptableObject fields can still
            // be edited externally. Revalidate before any energy or combat mutation.
            if (!data.TryValidate(out _))
            {
                return CardPlayFailureReason.UnsupportedEffect;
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

            if (!_effectResolver.TryValidateAttackEffects(
                    card,
                    requestedTarget,
                    out _))
            {
                return CardPlayFailureReason.UnsupportedEffect;
            }

            return CardPlayFailureReason.None;
        }

        private static CardPlayFailureReason ValidateDefenseCard(CardRuntime card)
        {
            CardData data = card.Data;
            if (data.CardType != CardType.Defense
                || data.TargetType != CardTargetType.Self)
            {
                return CardPlayFailureReason.UnsupportedCard;
            }

            for (int i = 0; i < data.Effects.Length; i++)
            {
                CardEffectData effect = data.Effects[i];
                if (effect.EffectType != CardEffectType.GainBlock
                    || effect.TargetRule != CardTargetRule.Self
                    || effect.BaseValue <= 0)
                {
                    return CardPlayFailureReason.UnsupportedEffect;
                }
            }

            return CardPlayFailureReason.None;
        }

        private static CardPlayFailureReason ValidateDrawCard(
            CardRuntime card,
            out int requestedDraws)
        {
            requestedDraws = 0;
            CardData data = card.Data;
            if (data.CardType != CardType.Utility
                || data.TargetType != CardTargetType.Self)
            {
                return CardPlayFailureReason.UnsupportedCard;
            }

            long total = 0;
            for (int i = 0; i < data.Effects.Length; i++)
            {
                CardEffectData effect = data.Effects[i];
                if (effect.EffectType != CardEffectType.Draw
                    || effect.TargetRule != CardTargetRule.Self
                    || effect.BaseValue <= 0)
                {
                    return CardPlayFailureReason.UnsupportedEffect;
                }

                total += effect.BaseValue;
                if (total > int.MaxValue)
                {
                    return CardPlayFailureReason.UnsupportedEffect;
                }
            }

            requestedDraws = (int)total;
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
