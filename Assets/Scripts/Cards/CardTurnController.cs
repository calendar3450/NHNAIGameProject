using System;
using System.Collections.Generic;
using Game.Core.Runtime;
using Game.Enemies;

namespace Game.Cards
{
    /// <summary>
    /// Owns the explicit player/end-request/enemy-completion card-turn flow.
    /// </summary>
    public sealed class CardTurnController : IDisposable
    {
        public const int CardsPerTurn = 5;
        public const int DefaultPlayerBlockDurationTurns = 1;

        private readonly BattleContext _battleContext;
        private readonly DeckRuntime _deckRuntime;
        private readonly EnemyActionData _enemyAction;
        private readonly EnemyCardActionResolver _enemyActionResolver;
        private readonly DamageResolver _damageResolver;
        private readonly BlockRuntime _playerBlockRuntime;
        private readonly CardAttackReactionRuntime _attackReactionRuntime;
        private readonly bool _ownsPlayerBlockRuntime;
        private EnemyState _intentOwner;
        private CardTurnResult _resolvedEnemyTurn;
        private bool _isDisposed;

        public CardTurnController(
            BattleContext battleContext,
            DeckRuntime deckRuntime,
            EnemyActionData enemyAction,
            EnemyCardActionResolver enemyActionResolver)
            : this(
                battleContext,
                deckRuntime,
                enemyAction,
                enemyActionResolver,
                DefaultPlayerBlockDurationTurns,
                new DamageResolver())
        {
        }

        public CardTurnController(
            BattleContext battleContext,
            DeckRuntime deckRuntime,
            EnemyActionData enemyAction,
            EnemyCardActionResolver enemyActionResolver,
            DamageResolver damageResolver)
            : this(
                battleContext,
                deckRuntime,
                enemyAction,
                enemyActionResolver,
                DefaultPlayerBlockDurationTurns,
                damageResolver)
        {
        }

        public CardTurnController(
            BattleContext battleContext,
            DeckRuntime deckRuntime,
            EnemyActionData enemyAction,
            EnemyCardActionResolver enemyActionResolver,
            int playerBlockDurationTurns)
            : this(
                battleContext,
                deckRuntime,
                enemyAction,
                enemyActionResolver,
                playerBlockDurationTurns,
                new DamageResolver())
        {
        }

        public CardTurnController(
            BattleContext battleContext,
            DeckRuntime deckRuntime,
            EnemyActionData enemyAction,
            EnemyCardActionResolver enemyActionResolver,
            int playerBlockDurationTurns,
            DamageResolver damageResolver)
        {
            // Validate every dependency before subscribing the owned BlockRuntime so
            // a failed construction cannot leak an OnBlockChanged subscription.
            _battleContext = battleContext
                ?? throw new ArgumentNullException(nameof(battleContext));
            _deckRuntime = deckRuntime
                ?? throw new ArgumentNullException(nameof(deckRuntime));
            _enemyAction = enemyAction
                ?? throw new ArgumentNullException(nameof(enemyAction));
            _enemyActionResolver = enemyActionResolver
                ?? throw new ArgumentNullException(nameof(enemyActionResolver));
            _damageResolver = damageResolver
                ?? throw new ArgumentNullException(nameof(damageResolver));
            _playerBlockRuntime = new BlockRuntime(
                _battleContext.PlayerState,
                playerBlockDurationTurns);
            _ownsPlayerBlockRuntime = true;
            Phase = CardTurnPhase.NotStarted;
        }

        /// <summary>
        /// Creates a transient card-turn controller over a battle-owned block runtime.
        /// Disposing this controller does not dispose the injected shared runtime.
        /// </summary>
        public CardTurnController(
            BattleContext battleContext,
            DeckRuntime deckRuntime,
            EnemyActionData enemyAction,
            EnemyCardActionResolver enemyActionResolver,
            BlockRuntime playerBlockRuntime)
            : this(
                battleContext,
                deckRuntime,
                enemyAction,
                enemyActionResolver,
                playerBlockRuntime,
                new DamageResolver(),
                attackReactionRuntime: null,
                ownsPlayerBlockRuntime: false)
        {
        }

        public CardTurnController(
            BattleContext battleContext,
            DeckRuntime deckRuntime,
            EnemyActionData enemyAction,
            EnemyCardActionResolver enemyActionResolver,
            BlockRuntime playerBlockRuntime,
            DamageResolver damageResolver)
            : this(
                battleContext,
                deckRuntime,
                enemyAction,
                enemyActionResolver,
                playerBlockRuntime,
                damageResolver,
                attackReactionRuntime: null,
                ownsPlayerBlockRuntime: false)
        {
        }

        public CardTurnController(
            BattleContext battleContext,
            DeckRuntime deckRuntime,
            EnemyActionData enemyAction,
            EnemyCardActionResolver enemyActionResolver,
            BlockRuntime playerBlockRuntime,
            DamageResolver damageResolver,
            CardAttackReactionRuntime attackReactionRuntime)
            : this(
                battleContext,
                deckRuntime,
                enemyAction,
                enemyActionResolver,
                playerBlockRuntime,
                damageResolver,
                attackReactionRuntime,
                ownsPlayerBlockRuntime: false)
        {
        }

        private CardTurnController(
            BattleContext battleContext,
            DeckRuntime deckRuntime,
            EnemyActionData enemyAction,
            EnemyCardActionResolver enemyActionResolver,
            BlockRuntime playerBlockRuntime,
            DamageResolver damageResolver,
            CardAttackReactionRuntime attackReactionRuntime,
            bool ownsPlayerBlockRuntime)
        {
            _battleContext = battleContext
                ?? throw new ArgumentNullException(nameof(battleContext));
            _deckRuntime = deckRuntime
                ?? throw new ArgumentNullException(nameof(deckRuntime));
            _enemyAction = enemyAction
                ?? throw new ArgumentNullException(nameof(enemyAction));
            _enemyActionResolver = enemyActionResolver
                ?? throw new ArgumentNullException(nameof(enemyActionResolver));
            _damageResolver = damageResolver
                ?? throw new ArgumentNullException(nameof(damageResolver));
            _attackReactionRuntime = attackReactionRuntime;
            _playerBlockRuntime = playerBlockRuntime
                ?? throw new ArgumentNullException(nameof(playerBlockRuntime));
            if (!ReferenceEquals(
                    _playerBlockRuntime.Owner,
                    _battleContext.PlayerState))
            {
                throw new ArgumentException(
                    "The block runtime must belong to the battle player.",
                    nameof(playerBlockRuntime));
            }

            _ownsPlayerBlockRuntime = ownsPlayerBlockRuntime;
            Phase = CardTurnPhase.NotStarted;
        }

        public CardTurnPhase Phase { get; private set; }
        public EnemyActionData CurrentIntent { get; private set; }
        public BlockRuntime PlayerBlockRuntime => _playerBlockRuntime;
        public bool HasResolvedEnemyAction => _resolvedEnemyTurn != null;

        public event Action<CardTurnPhase> OnPhaseChanged;
        public event Action<EnemyActionData> OnEnemyIntentChanged;
        public event Action<CardTurnResult> OnTurnCompleted;

        public CardTurnResult StartTurn()
        {
            ThrowIfDisposed();
            if (Phase != CardTurnPhase.NotStarted)
            {
                return Failure(CardTurnFailureReason.InvalidPhase);
            }

            CardTurnFailureReason failure = ValidateBattleState();
            if (failure != CardTurnFailureReason.None)
            {
                return Failure(failure);
            }

            failure = ValidateEnemyAction();
            if (failure != CardTurnFailureReason.None)
            {
                return Failure(failure);
            }

            return StartTurnCore();
        }

        public CardTurnResult RequestEndTurn()
        {
            ThrowIfDisposed();
            if (Phase != CardTurnPhase.PlayerCardPhase)
            {
                return Failure(CardTurnFailureReason.InvalidPhase);
            }

            CardTurnFailureReason failure = ValidateBattleState();
            if (failure != CardTurnFailureReason.None)
            {
                return Failure(failure);
            }

            failure = ValidateEnemyAction();
            if (failure != CardTurnFailureReason.None
                || _battleContext.CardModeCompletedTurns == int.MaxValue)
            {
                return Failure(CardTurnFailureReason.InvalidEnemyAction);
            }

            _battleContext.IsCardTurnResolving = true;
            SetPhase(CardTurnPhase.EnemyActionPhase);
            int discarded = _deckRuntime.DiscardHand();
            return Success(cardsDiscarded: discarded);
        }

        /// <summary>
        /// Resolves the enemy action exactly once while keeping the turn locked for
        /// presentation. The caller must finish the gate with
        /// <see cref="CompleteResolvedEnemyTurn"/>.
        /// </summary>
        public CardTurnResult ResolveEnemyAction()
        {
            ThrowIfDisposed();
            if (Phase != CardTurnPhase.EnemyActionPhase
                || !_battleContext.IsCardTurnResolving
                || _resolvedEnemyTurn != null)
            {
                return Failure(CardTurnFailureReason.InvalidPhase);
            }

            CardTurnFailureReason failure = ValidateBattleState();
            if (failure != CardTurnFailureReason.None)
            {
                return AbortEnemyPhase(failure);
            }

            failure = ValidateEnemyAction();
            if (failure != CardTurnFailureReason.None)
            {
                // The definition may have been edited after RequestEndTurn.
                // Preserve the coherent locked phase so the caller can repair it and retry.
                return Failure(failure);
            }

            EnemyState actionOwner = _battleContext.SelectedCardTarget;
            EnemyActionResult actionResult;
            _attackReactionRuntime?.BeginEnemyAction(
                _battleContext.PlayerState,
                actionOwner);
            try
            {
                actionResult = _enemyActionResolver.Resolve(
                    _enemyAction,
                    actionOwner,
                    _battleContext.PlayerState);
            }
            finally
            {
                _attackReactionRuntime?.EndEnemyAction();
            }
            int burnStacksBeforeTick =
                StatusEffects.GetBurnStacks(actionOwner);
            DamageResult? actionEndStatusDamage =
                StatusEffects.AdvanceCardTurn(
                actionOwner,
                _damageResolver);
            actionResult = WithResolutionSteps(
                actionResult,
                burnStacksBeforeTick,
                actionEndStatusDamage);
            BattleResult battleResult = _battleContext.EvaluateBattleResult();
            _battleContext.CardModeCompletedTurns++;
            // 보스 모드 전환 봉인은 카드 턴 완료를 단위로 풀린다 (3초=1턴 규약 — StatusTimingConfig).
            _battleContext.TickModeSealCardTurn();

            CardTurnResult completion = Success(
                enemyActionResult: actionResult,
                battleResult: battleResult);
            _resolvedEnemyTurn = completion;
            OnTurnCompleted?.Invoke(completion);
            return completion;
        }

        private EnemyActionResult WithResolutionSteps(
            EnemyActionResult actionResult,
            int burnStacksBeforeTick,
            DamageResult? actionEndStatusDamage)
        {
            var steps = new List<CardResolutionStep>(
                actionResult.DamageResults.Count + 2);
            for (int hitIndex = 0;
                 hitIndex < actionResult.DamageResults.Count;
                 hitIndex++)
            {
                steps.Add(
                    new CardResolutionStep(
                        CardResolutionStepType.EnemyHit,
                        hitIndex,
                        statusEffectId: null,
                        value: 0,
                        actionResult.DamageResults[hitIndex]));
                if (_attackReactionRuntime != null
                    && _attackReactionRuntime.TriggeredInCurrentAction
                    && _attackReactionRuntime.TriggeredHitIndex == hitIndex)
                {
                    steps.Add(
                        new CardResolutionStep(
                            CardResolutionStepType.AttackReaction,
                            hitIndex,
                            StatusEffects.BurnId,
                            _attackReactionRuntime.AppliedBurnStacks,
                            damageResult: null));
                }
            }

            if (actionEndStatusDamage.HasValue)
            {
                steps.Add(
                    new CardResolutionStep(
                        CardResolutionStepType.ActionEndStatus,
                        hitIndex: -1,
                        StatusEffects.BurnId,
                        burnStacksBeforeTick,
                        actionEndStatusDamage));
            }

            return new EnemyActionResult(
                actionResult.Action,
                actionResult.DamageResults,
                actionResult.BlockGained,
                steps.AsReadOnly());
        }

        /// <summary>
        /// Completes a previously resolved enemy turn after presentation has reached
        /// its gate. This method never resolves the enemy action again.
        /// </summary>
        public CardTurnResult CompleteResolvedEnemyTurn()
        {
            ThrowIfDisposed();
            if (Phase != CardTurnPhase.EnemyActionPhase
                || !_battleContext.IsCardTurnResolving
                || _resolvedEnemyTurn == null)
            {
                return Failure(CardTurnFailureReason.InvalidPhase);
            }

            CardTurnResult completion = _resolvedEnemyTurn;
            if (completion.BattleResult != BattleResult.None)
            {
                _resolvedEnemyTurn = null;
                _battleContext.IsCardTurnResolving = false;
                ClearIntent();
                SetPhase(CardTurnPhase.BattleEnded);
                return completion;
            }

            _playerBlockRuntime.AdvanceUnit();
            _resolvedEnemyTurn = null;
            StartTurnCore();
            return completion;
        }

        /// <summary>
        /// Compatibility wrapper for existing tests and development controls.
        /// New presentation code should call resolve and complete separately.
        /// </summary>
        public CardTurnResult CompleteEnemyTurn()
        {
            ThrowIfDisposed();
            CardTurnResult resolution = _resolvedEnemyTurn
                ?? ResolveEnemyAction();
            if (!resolution.Succeeded)
            {
                return resolution;
            }

            return CompleteResolvedEnemyTurn();
        }

        /// <summary>
        /// Releases the runtime block subscription and clears this turn's intent marker.
        /// The owner of the card-mode transition remains responsible for mode and target
        /// fields on <see cref="BattleContext"/>.
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            if (_ownsPlayerBlockRuntime)
            {
                _playerBlockRuntime.Dispose();
            }

            ClearIntent();
            _resolvedEnemyTurn = null;
            _battleContext.IsCardTurnResolving = false;
            _isDisposed = true;
        }

        private CardTurnResult StartTurnCore()
        {
            _resolvedEnemyTurn = null;
            _battleContext.IsCardTurnResolving = true;
            try
            {
                _deckRuntime.RefreshEnergy();
                int drawn = _deckRuntime.Draw(CardsPerTurn);
                SetIntent(_enemyAction, _battleContext.SelectedCardTarget);
                _battleContext.IsCardTurnResolving = false;
                SetPhase(CardTurnPhase.PlayerCardPhase);
                return Success(cardsDrawn: drawn);
            }
            catch
            {
                _battleContext.IsCardTurnResolving = false;
                ClearIntent();
                SetPhase(CardTurnPhase.BattleEnded);
                throw;
            }
        }

        private CardTurnFailureReason ValidateBattleState()
        {
            if (_battleContext.BattleResult != BattleResult.None
                || _battleContext.CurrentBattleMode == BattleMode.BattleResolving
                || _battleContext.CurrentBattleMode == BattleMode.BattleEnded)
            {
                return CardTurnFailureReason.BattleEnded;
            }

            if (_battleContext.PlayerState.IsDead)
            {
                return CardTurnFailureReason.PlayerDead;
            }

            if (_battleContext.CurrentBattleMode != BattleMode.CardMode)
            {
                return CardTurnFailureReason.NotInCardMode;
            }

            if (!_battleContext.IsCardDuelActive)
            {
                return CardTurnFailureReason.CardDuelInactive;
            }

            EnemyState target = _battleContext.SelectedCardTarget;
            if (target == null)
            {
                return CardTurnFailureReason.TargetMissing;
            }

            if (!ContainsReference(_battleContext.EnemyStates, target))
            {
                return CardTurnFailureReason.TargetNotSelected;
            }

            if (target.IsDead)
            {
                return CardTurnFailureReason.TargetDead;
            }

            return CardTurnFailureReason.None;
        }

        private CardTurnFailureReason ValidateEnemyAction()
        {
            try
            {
                _enemyActionResolver.Validate(
                    _enemyAction,
                    _battleContext.SelectedCardTarget);
                return CardTurnFailureReason.None;
            }
            catch (ArgumentException)
            {
                return CardTurnFailureReason.InvalidEnemyAction;
            }
            catch (InvalidOperationException)
            {
                return CardTurnFailureReason.InvalidEnemyAction;
            }
            catch (NotSupportedException)
            {
                return CardTurnFailureReason.InvalidEnemyAction;
            }
        }

        private void SetPhase(CardTurnPhase phase)
        {
            if (Phase == phase)
            {
                return;
            }

            Phase = phase;
            OnPhaseChanged?.Invoke(phase);
        }

        private CardTurnResult AbortEnemyPhase(CardTurnFailureReason reason)
        {
            _resolvedEnemyTurn = null;
            _battleContext.IsCardTurnResolving = false;
            _battleContext.EvaluateBattleResult();
            ClearIntent();
            SetPhase(CardTurnPhase.BattleEnded);
            return Failure(reason);
        }

        private void SetIntent(EnemyActionData intent, EnemyState owner)
        {
            if (_intentOwner != null && !ReferenceEquals(_intentOwner, owner))
            {
                _intentOwner.CurrentActionId = null;
            }

            _intentOwner = owner;
            CurrentIntent = intent;
            owner.CurrentActionId = intent.Id;
            OnEnemyIntentChanged?.Invoke(intent);
        }

        private void ClearIntent()
        {
            if (_intentOwner != null)
            {
                _intentOwner.CurrentActionId = null;
                _intentOwner = null;
            }

            CurrentIntent = null;
            OnEnemyIntentChanged?.Invoke(null);
        }

        private CardTurnResult Success(
            int cardsDrawn = 0,
            int cardsDiscarded = 0,
            EnemyActionResult enemyActionResult = null,
            BattleResult battleResult = BattleResult.None)
        {
            return new CardTurnResult(
                CardTurnFailureReason.None,
                cardsDrawn,
                cardsDiscarded,
                enemyActionResult,
                _battleContext.CardModeCompletedTurns,
                battleResult);
        }

        private CardTurnResult Failure(CardTurnFailureReason reason)
        {
            return new CardTurnResult(
                reason,
                completedTurns: _battleContext.CardModeCompletedTurns,
                battleResult: _battleContext.BattleResult);
        }

        private static bool ContainsReference<T>(
            System.Collections.Generic.IReadOnlyList<T> items,
            T item)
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

        private void ThrowIfDisposed()
        {
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(CardTurnController));
            }
        }
    }
}
