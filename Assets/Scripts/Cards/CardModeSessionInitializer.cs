using System;
using System.Collections.Generic;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Randomness;
using Game.Weapons;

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
        private readonly BasicAttackCardCatalog _basicAttackCardCatalog;
        private readonly BasicAttackDeckResolver _basicAttackDeckResolver;
        private readonly int _playerBlockDurationTurns;

        public CardModeSessionInitializer(
            DamageResolver damageResolver,
            BasicAttackCardCatalog basicAttackCardCatalog,
            BasicAttackDeckResolver basicAttackDeckResolver,
            int playerBlockDurationTurns = CardTurnController.DefaultPlayerBlockDurationTurns)
        {
            _damageResolver = damageResolver
                ?? throw new ArgumentNullException(nameof(damageResolver));
            _basicAttackCardCatalog = basicAttackCardCatalog
                ?? throw new ArgumentNullException(nameof(basicAttackCardCatalog));
            _basicAttackDeckResolver = basicAttackDeckResolver
                ?? throw new ArgumentNullException(nameof(basicAttackDeckResolver));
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
            WeaponInventory weaponInventory,
            EnemyState target,
            EnemyActionData enemyAction,
            EnemyCardPatternData enemyCardPattern,
            IRandomProvider randomProvider)
        {
            return CreateWithValidatedPattern(
                battleContext,
                starterDeck,
                null,
                weaponInventory,
                target,
                enemyAction,
                enemyCardPattern,
                randomProvider,
                playerBlockRuntime: null);
        }

        public CardModeSession Create(
            BattleContext battleContext,
            IReadOnlyList<CardData> starterDeck,
            int requiredBasicAttackSlotCount,
            WeaponInventory weaponInventory,
            EnemyState target,
            EnemyActionData enemyAction,
            EnemyCardPatternData enemyCardPattern,
            IRandomProvider randomProvider,
            BlockRuntime playerBlockRuntime,
            BlockRuntime enemyBlockRuntime = null)
        {
            if (playerBlockRuntime == null)
            {
                throw new ArgumentNullException(nameof(playerBlockRuntime));
            }

            return CreateWithValidatedPattern(
                battleContext,
                starterDeck,
                requiredBasicAttackSlotCount,
                weaponInventory,
                target,
                enemyAction,
                enemyCardPattern,
                randomProvider,
                playerBlockRuntime,
                enemyBlockRuntime);
        }

        public CardModeSession Create(
            BattleContext battleContext,
            IReadOnlyList<CardData> starterDeck,
            WeaponInventory weaponInventory,
            EnemyState target,
            EnemyActionData enemyAction,
            EnemyCardPatternData enemyCardPattern,
            IRandomProvider randomProvider,
            BlockRuntime playerBlockRuntime,
            BlockRuntime enemyBlockRuntime = null)
        {
            if (playerBlockRuntime == null)
            {
                throw new ArgumentNullException(nameof(playerBlockRuntime));
            }

            return CreateWithValidatedPattern(
                battleContext,
                starterDeck,
                null,
                weaponInventory,
                target,
                enemyAction,
                enemyCardPattern,
                randomProvider,
                playerBlockRuntime,
                enemyBlockRuntime);
        }

        public CardModeSession Create(
            BattleContext battleContext,
            IReadOnlyList<CardData> starterDeck,
            WeaponInventory weaponInventory,
            EnemyState target,
            EnemyActionData enemyAction,
            IRandomProvider randomProvider)
        {
            return CreateCore(
                battleContext,
                starterDeck,
                null,
                weaponInventory,
                target,
                enemyAction,
                randomProvider,
                playerBlockRuntime: null);
        }

        private CardModeSession CreateWithValidatedPattern(
            BattleContext battleContext,
            IReadOnlyList<CardData> starterDeck,
            int? requiredBasicAttackSlotCount,
            WeaponInventory weaponInventory,
            EnemyState target,
            EnemyActionData enemyAction,
            EnemyCardPatternData enemyCardPattern,
            IRandomProvider randomProvider,
            BlockRuntime playerBlockRuntime,
            BlockRuntime enemyBlockRuntime = null)
        {
            EnemyCardPatternValidator.EnsureValid(enemyCardPattern);
            return CreateCore(
                battleContext,
                starterDeck,
                requiredBasicAttackSlotCount,
                weaponInventory,
                target,
                enemyAction,
                randomProvider,
                playerBlockRuntime,
                enemyBlockRuntime,
                enemyCardPattern);
        }

        public CardModeSession Create(
            BattleContext battleContext,
            IReadOnlyList<CardData> starterDeck,
            int requiredBasicAttackSlotCount,
            WeaponInventory weaponInventory,
            EnemyState target,
            EnemyActionData enemyAction,
            IRandomProvider randomProvider)
        {
            return CreateCore(
                battleContext,
                starterDeck,
                requiredBasicAttackSlotCount,
                weaponInventory,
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
            WeaponInventory weaponInventory,
            EnemyState target,
            EnemyActionData enemyAction,
            IRandomProvider randomProvider,
            BlockRuntime playerBlockRuntime,
            BlockRuntime enemyBlockRuntime = null)
        {
            if (playerBlockRuntime == null)
            {
                throw new ArgumentNullException(nameof(playerBlockRuntime));
            }

            return CreateCore(
                battleContext,
                starterDeck,
                null,
                weaponInventory,
                target,
                enemyAction,
                randomProvider,
                playerBlockRuntime,
                enemyBlockRuntime);
        }

        public CardModeSession Create(
            BattleContext battleContext,
            IReadOnlyList<CardData> starterDeck,
            int requiredBasicAttackSlotCount,
            WeaponInventory weaponInventory,
            EnemyState target,
            EnemyActionData enemyAction,
            IRandomProvider randomProvider,
            BlockRuntime playerBlockRuntime,
            BlockRuntime enemyBlockRuntime = null)
        {
            if (playerBlockRuntime == null)
            {
                throw new ArgumentNullException(nameof(playerBlockRuntime));
            }

            return CreateCore(
                battleContext,
                starterDeck,
                requiredBasicAttackSlotCount,
                weaponInventory,
                target,
                enemyAction,
                randomProvider,
                playerBlockRuntime,
                enemyBlockRuntime);
        }

        private CardModeSession CreateCore(
            BattleContext battleContext,
            IReadOnlyList<CardData> starterDeck,
            int? requiredBasicAttackSlotCount,
            WeaponInventory weaponInventory,
            EnemyState target,
            EnemyActionData enemyAction,
            IRandomProvider randomProvider,
            BlockRuntime playerBlockRuntime,
            BlockRuntime enemyBlockRuntime = null,
            EnemyCardPatternData enemyCardPattern = null)
        {
            ValidateEntry(
                battleContext,
                starterDeck,
                weaponInventory,
                target,
                enemyAction,
                randomProvider);

            WeaponInventorySnapshot weaponSnapshot = weaponInventory.CreateSnapshot();
            BasicAttackDeckResolution deckResolution;
            string deckError;
            bool deckResolved = requiredBasicAttackSlotCount.HasValue
                ? _basicAttackDeckResolver.TryResolve(
                    starterDeck,
                    requiredBasicAttackSlotCount.Value,
                    weaponSnapshot,
                    _basicAttackCardCatalog,
                    out deckResolution,
                    out deckError)
                : _basicAttackDeckResolver.TryResolve(
                    starterDeck,
                    weaponSnapshot,
                    _basicAttackCardCatalog,
                    out deckResolution,
                    out deckError);
            if (!deckResolved)
            {
                throw new InvalidOperationException(
                    "The card-session deck could not be resolved: " + deckError);
            }

            int previousCompletedTurns = battleContext.CardModeCompletedTurns;
            bool previousResolving = battleContext.IsCardTurnResolving;
            string previousCardActionId = target.CurrentCardActionId;
            BattleMode entryMode = battleContext.CurrentBattleMode;
            CardModeSession session = null;
            CardAttackReactionRuntime attackReactionRuntime = null;
            BlockRuntime effectiveBlockRuntime = playerBlockRuntime;
            BlockRuntime effectiveEnemyBlockRuntime = enemyBlockRuntime;
            bool ownsBlockRuntime = false;
            bool ownsEnemyBlockRuntime = false;

            try
            {
                if (effectiveBlockRuntime == null)
                {
                    effectiveBlockRuntime = new BlockRuntime(
                        battleContext.PlayerState,
                        _playerBlockDurationTurns);
                    ownsBlockRuntime = true;
                }

                if (effectiveEnemyBlockRuntime == null)
                {
                    effectiveEnemyBlockRuntime = new BlockRuntime(
                        target,
                        CardTurnController.DefaultPlayerBlockDurationTurns);
                    ownsEnemyBlockRuntime = true;
                }

                if (!ReferenceEquals(effectiveBlockRuntime.Owner, battleContext.PlayerState))
                {
                    throw new ArgumentException(
                        "The player Block runtime belongs to another combatant.",
                        nameof(playerBlockRuntime));
                }

                if (!ReferenceEquals(effectiveEnemyBlockRuntime.Owner, target))
                {
                    throw new ArgumentException(
                        "The enemy Block runtime belongs to another combatant.",
                        nameof(enemyBlockRuntime));
                }

                DeckRuntime deckRuntime =
                    new DeckRuntime(deckResolution.Cards, randomProvider);
                // A card-mode entry always starts from a freshly shuffled draw pile.
                // This must happen before StartTurn draws the opening hand.
                deckRuntime.ShuffleDrawPile();
                attackReactionRuntime =
                    new CardAttackReactionRuntime(_damageResolver);
                CardBattleController cardBattleController = new CardBattleController(
                    battleContext,
                    deckRuntime,
                    new CardEffectResolver(
                        _damageResolver,
                        effectiveBlockRuntime,
                        attackReactionRuntime));
                EnemyCardActionResolver enemyActionResolver =
                    new EnemyCardActionResolver(_damageResolver);
                EnemyCardPatternRuntime enemyCardPatternRuntime =
                    enemyCardPattern == null
                        ? null
                        : new EnemyCardPatternRuntime(enemyCardPattern, target);
                CardTurnController cardTurnController =
                    enemyCardPatternRuntime == null
                        ? new CardTurnController(
                            battleContext,
                            deckRuntime,
                            enemyAction,
                            enemyActionResolver,
                            effectiveBlockRuntime,
                            effectiveEnemyBlockRuntime,
                            _damageResolver,
                            attackReactionRuntime)
                        : new CardTurnController(
                            battleContext,
                            deckRuntime,
                            enemyAction,
                            enemyCardPatternRuntime,
                            enemyActionResolver,
                            effectiveBlockRuntime,
                            effectiveEnemyBlockRuntime,
                            _damageResolver,
                            attackReactionRuntime);

                session = new CardModeSession(
                    deckRuntime,
                    cardBattleController,
                    cardTurnController,
                    attackReactionRuntime,
                    effectiveBlockRuntime,
                    ownsBlockRuntime,
                    effectiveEnemyBlockRuntime,
                    ownsEnemyBlockRuntime,
                    weaponInventory,
                    weaponSnapshot,
                    deckResolution.EffectiveWeaponId,
                    deckResolution.RequiresPistolRecovery);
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
                if (session == null)
                {
                    attackReactionRuntime?.Dispose();
                    if (ownsBlockRuntime)
                    {
                        effectiveBlockRuntime?.Dispose();
                    }
                    if (ownsEnemyBlockRuntime)
                    {
                        effectiveEnemyBlockRuntime?.Dispose();
                    }
                }
                battleContext.CardModeCompletedTurns = previousCompletedTurns;
                battleContext.IsCardTurnResolving = previousResolving;
                target.CurrentCardActionId = previousCardActionId;
                throw;
            }
        }

        private static void ValidateEntry(
            BattleContext battleContext,
            IReadOnlyList<CardData> starterDeck,
            WeaponInventory weaponInventory,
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

            if (weaponInventory == null)
            {
                throw new ArgumentNullException(nameof(weaponInventory));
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
