using System;
using System.Collections.Generic;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Randomness;

namespace Game.Cards
{
    /// <summary>
    /// Builds and starts a fresh card runtime for each card-mode entry.
    /// BattleModeController owns the external context mode/target fields and prepares them
    /// before calling this initializer.
    /// </summary>
    public sealed class CardModeSessionInitializer
    {
        private readonly DamageResolver _damageResolver;
        private readonly int _playerBlockDurationTurns;

        public CardModeSessionInitializer(
            DamageResolver damageResolver = null,
            int playerBlockDurationTurns = CardTurnController.DefaultPlayerBlockDurationTurns)
        {
            _damageResolver = damageResolver ?? new DamageResolver();
            if (playerBlockDurationTurns < 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(playerBlockDurationTurns),
                    playerBlockDurationTurns,
                    "Player block duration must be at least one turn.");
            }

            _playerBlockDurationTurns = playerBlockDurationTurns;
        }

        /// <summary>
        /// Creates a fresh deck and controllers, then starts its first player phase.
        /// A failed start disposes the partial runtime and restores the turn bookkeeping
        /// values observed before this call.
        /// </summary>
        public CardModeSession Create(
            BattleContext battleContext,
            IReadOnlyList<CardData> starterDeck,
            EnemyState target,
            EnemyActionData enemyAction,
            IRandomProvider randomProvider)
        {
            return CreateCore(
                battleContext,
                starterDeck,
                target,
                enemyAction,
                randomProvider,
                playerBlockRuntime: null);
        }

        /// <summary>
        /// Creates a card session over the battle-owned player block runtime.
        /// The returned session observes but never owns the injected runtime.
        /// </summary>
        public CardModeSession Create(
            BattleContext battleContext,
            IReadOnlyList<CardData> starterDeck,
            EnemyState target,
            EnemyActionData enemyAction,
            IRandomProvider randomProvider,
            BlockRuntime playerBlockRuntime)
        {
            if (playerBlockRuntime == null)
            {
                throw new ArgumentNullException(nameof(playerBlockRuntime));
            }

            return CreateCore(
                battleContext,
                starterDeck,
                target,
                enemyAction,
                randomProvider,
                playerBlockRuntime);
        }

        private CardModeSession CreateCore(
            BattleContext battleContext,
            IReadOnlyList<CardData> starterDeck,
            EnemyState target,
            EnemyActionData enemyAction,
            IRandomProvider randomProvider,
            BlockRuntime playerBlockRuntime)
        {
            ValidateEntry(
                battleContext,
                starterDeck,
                target,
                enemyAction,
                randomProvider);

            int previousCompletedTurns = battleContext.CardModeCompletedTurns;
            bool previousResolving = battleContext.IsCardTurnResolving;
            BattleMode entryMode = battleContext.CurrentBattleMode;
            CardModeSession session = null;

            try
            {
                DeckRuntime deckRuntime = new DeckRuntime(starterDeck, randomProvider);
                CardBattleController cardBattleController = new CardBattleController(
                    battleContext,
                    deckRuntime,
                    new CardEffectResolver(_damageResolver));
                EnemyCardActionResolver enemyActionResolver =
                    new EnemyCardActionResolver(_damageResolver);
                CardTurnController cardTurnController =
                    playerBlockRuntime == null
                        ? new CardTurnController(
                            battleContext,
                            deckRuntime,
                            enemyAction,
                            enemyActionResolver,
                            _playerBlockDurationTurns,
                            _damageResolver)
                        : new CardTurnController(
                            battleContext,
                            deckRuntime,
                            enemyAction,
                            enemyActionResolver,
                            playerBlockRuntime,
                            _damageResolver);

                session = new CardModeSession(
                    deckRuntime,
                    cardBattleController,
                    cardTurnController);
                battleContext.CardModeCompletedTurns = 0;
                battleContext.IsCardTurnResolving = false;

                // StartTurn validates the live card-mode contract. During atomic entry,
                // expose that contract only for this synchronous initialization call and
                // restore the transition marker before control returns to the mode owner.
                battleContext.CurrentBattleMode = BattleMode.CardMode;
                CardTurnResult startResult;
                try
                {
                    startResult = cardTurnController.StartTurn();
                }
                finally
                {
                    battleContext.CurrentBattleMode = entryMode;
                }

                if (!startResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        "The card-mode session could not start: "
                        + startResult.FailureReason + ".");
                }

                return session;
            }
            catch
            {
                session?.Dispose();
                battleContext.CardModeCompletedTurns = previousCompletedTurns;
                battleContext.IsCardTurnResolving = previousResolving;
                throw;
            }
        }

        private static void ValidateEntry(
            BattleContext battleContext,
            IReadOnlyList<CardData> starterDeck,
            EnemyState target,
            EnemyActionData enemyAction,
            IRandomProvider randomProvider)
        {
            if (battleContext == null)
            {
                throw new ArgumentNullException(nameof(battleContext));
            }

            if (starterDeck == null)
            {
                throw new ArgumentNullException(nameof(starterDeck));
            }

            if (starterDeck.Count < CardTurnController.CardsPerTurn)
            {
                throw new ArgumentException(
                    "A card-mode starter deck must contain at least five cards.",
                    nameof(starterDeck));
            }

            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            if (enemyAction == null)
            {
                throw new ArgumentNullException(nameof(enemyAction));
            }

            if (randomProvider == null)
            {
                throw new ArgumentNullException(nameof(randomProvider));
            }

            bool isCardEntryMode =
                battleContext.CurrentBattleMode == BattleMode.ModeTransitionToCard
                || battleContext.CurrentBattleMode == BattleMode.CardMode;
            if (!isCardEntryMode
                || !battleContext.IsCardDuelActive
                || !ReferenceEquals(battleContext.SelectedCardTarget, target)
                || !ContainsReference(battleContext.EnemyStates, target))
            {
                throw new InvalidOperationException(
                    "The battle context is not prepared for the selected card-mode target.");
            }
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
