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
        private readonly EnemyCardPatternRuntime _enemyCardPatternRuntime;
        private readonly EnemyCardActionResolver _enemyActionResolver;
        private readonly DamageResolver _damageResolver;
        private readonly BlockRuntime _playerBlockRuntime;
        private readonly BlockRuntime _enemyBlockRuntime;
        private readonly CardAttackReactionRuntime _attackReactionRuntime;
        private readonly EnemyCardTurnTransaction _enemyTurnTransaction;
        private readonly bool _ownsPlayerBlockRuntime;
        private readonly bool _ownsEnemyBlockRuntime;
        private EnemyState _intentOwner;
        private bool _ownsCurrentCardActionId;
        private CardTurnResult _resolvedEnemyTurn;
        private bool _playerWindowStatusesAdvanced;
        private bool _isResolvingEnemyAction;
        private int _reportedObserverExceptionCount;
        private bool _isDisposed;
        private bool _ownsActiveModeSeal;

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
            _enemyTurnTransaction = new EnemyCardTurnTransaction();
            _playerBlockRuntime = new BlockRuntime(
                _battleContext.PlayerState,
                playerBlockDurationTurns);
            _ownsPlayerBlockRuntime = true;
            EnemyState target = _battleContext.SelectedCardTarget
                ?? throw new ArgumentException(
                    "A selected enemy is required for Block timing.",
                    nameof(battleContext));
            _enemyBlockRuntime = new BlockRuntime(
                target,
                DefaultPlayerBlockDurationTurns);
            _ownsEnemyBlockRuntime = true;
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
                null,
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
                null,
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
                null,
                damageResolver,
                attackReactionRuntime,
                ownsPlayerBlockRuntime: false)
        {
        }

        public CardTurnController(
            BattleContext battleContext,
            DeckRuntime deckRuntime,
            EnemyActionData enemyAction,
            EnemyCardPatternRuntime enemyCardPatternRuntime,
            EnemyCardActionResolver enemyActionResolver,
            BlockRuntime playerBlockRuntime,
            BlockRuntime enemyBlockRuntime,
            DamageResolver damageResolver,
            CardAttackReactionRuntime attackReactionRuntime)
            : this(
                battleContext,
                deckRuntime,
                enemyAction,
                enemyActionResolver,
                playerBlockRuntime,
                enemyBlockRuntime,
                damageResolver,
                attackReactionRuntime,
                ownsPlayerBlockRuntime: false,
                enemyCardPatternRuntime: enemyCardPatternRuntime)
        {
        }

        public CardTurnController(
            BattleContext battleContext,
            DeckRuntime deckRuntime,
            EnemyActionData enemyAction,
            EnemyCardPatternRuntime enemyCardPatternRuntime,
            EnemyCardActionResolver enemyActionResolver,
            BlockRuntime playerBlockRuntime,
            BlockRuntime enemyBlockRuntime,
            DamageResolver damageResolver,
            CardAttackReactionRuntime attackReactionRuntime,
            EnemyCardTurnTransaction enemyTurnTransaction)
            : this(
                battleContext,
                deckRuntime,
                enemyAction,
                enemyActionResolver,
                playerBlockRuntime,
                enemyBlockRuntime,
                damageResolver,
                attackReactionRuntime,
                ownsPlayerBlockRuntime: false,
                enemyCardPatternRuntime: enemyCardPatternRuntime,
                enemyTurnTransaction: enemyTurnTransaction)
        {
        }

        public CardTurnController(
            BattleContext battleContext,
            DeckRuntime deckRuntime,
            EnemyActionData enemyAction,
            EnemyCardActionResolver enemyActionResolver,
            BlockRuntime playerBlockRuntime,
            BlockRuntime enemyBlockRuntime,
            DamageResolver damageResolver,
            CardAttackReactionRuntime attackReactionRuntime)
            : this(
                battleContext,
                deckRuntime,
                enemyAction,
                enemyActionResolver,
                playerBlockRuntime,
                enemyBlockRuntime,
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
            BlockRuntime enemyBlockRuntime,
            DamageResolver damageResolver,
            CardAttackReactionRuntime attackReactionRuntime,
            bool ownsPlayerBlockRuntime,
            EnemyCardPatternRuntime enemyCardPatternRuntime = null,
            EnemyCardTurnTransaction enemyTurnTransaction = null)
        {
            _battleContext = battleContext
                ?? throw new ArgumentNullException(nameof(battleContext));
            _deckRuntime = deckRuntime
                ?? throw new ArgumentNullException(nameof(deckRuntime));
            _enemyAction = enemyAction
                ?? throw new ArgumentNullException(nameof(enemyAction));
            _enemyCardPatternRuntime = enemyCardPatternRuntime;
            _enemyActionResolver = enemyActionResolver
                ?? throw new ArgumentNullException(nameof(enemyActionResolver));
            _damageResolver = damageResolver
                ?? throw new ArgumentNullException(nameof(damageResolver));
            _attackReactionRuntime = attackReactionRuntime;
            _enemyTurnTransaction = enemyTurnTransaction
                ?? new EnemyCardTurnTransaction();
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

            EnemyState selectedTarget = _battleContext.SelectedCardTarget
                ?? throw new ArgumentException(
                    "A selected enemy is required for Block timing.",
                    nameof(battleContext));
            if (enemyBlockRuntime == null)
            {
                _enemyBlockRuntime = new BlockRuntime(
                    selectedTarget,
                    DefaultPlayerBlockDurationTurns);
                _ownsEnemyBlockRuntime = true;
            }
            else
            {
                if (!ReferenceEquals(enemyBlockRuntime.Owner, selectedTarget))
                {
                    throw new ArgumentException(
                        "The enemy Block runtime must belong to the selected enemy.",
                        nameof(enemyBlockRuntime));
                }

                _enemyBlockRuntime = enemyBlockRuntime;
                _ownsEnemyBlockRuntime = false;
            }

            _ownsPlayerBlockRuntime = ownsPlayerBlockRuntime;
            if (_enemyCardPatternRuntime != null
                && !ReferenceEquals(
                    _enemyCardPatternRuntime.Owner,
                    selectedTarget))
            {
                throw new ArgumentException(
                    "The card-pattern runtime must belong to the selected enemy.",
                    nameof(enemyCardPatternRuntime));
            }
            Phase = CardTurnPhase.NotStarted;
        }

        public CardTurnPhase Phase { get; private set; }
        public EnemyActionData CurrentIntent { get; private set; }
        public EnemyCardPatternStepData CurrentCardAction =>
            _enemyCardPatternRuntime?.CurrentStep;
        public EnemyState SelectedEnemy => _battleContext.SelectedCardTarget;
        public PlayerState PlayerState => _battleContext.PlayerState;
        public BlockRuntime PlayerBlockRuntime => _playerBlockRuntime;
        public BlockRuntime EnemyBlockRuntime => _enemyBlockRuntime;
        public bool HasResolvedEnemyAction => _resolvedEnemyTurn != null;
        public IReadOnlyList<Exception> LastObserverExceptions { get; private set; } =
            Array.Empty<Exception>();

        public event Action<CardTurnPhase> OnPhaseChanged;
        public event Action<EnemyActionData> OnEnemyIntentChanged;
        public event Action<CardTurnResult> OnTurnCompleted;
        public event Action<Exception> OnObserverException;

        /// <summary>
        /// Resets only patterns that explicitly opt into voluntary-exit reset.
        /// The transition owner calls this after its manual commit succeeds.
        /// </summary>
        public bool ResetPatternForSuccessfulManualExit()
        {
            ThrowIfDisposed();
            return _enemyCardPatternRuntime?.ResetForSuccessfulManualExit()
                ?? false;
        }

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
            _enemyBlockRuntime.AdvanceUnit();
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
                || _resolvedEnemyTurn != null
                || _isResolvingEnemyAction)
            {
                return Failure(CardTurnFailureReason.InvalidPhase);
            }

            _isResolvingEnemyAction = true;
            try
            {
                return ResolveEnemyActionCore();
            }
            finally
            {
                _isResolvingEnemyAction = false;
            }
        }

        private CardTurnResult ResolveEnemyActionCore()
        {
            if (!_playerWindowStatusesAdvanced)
            {
                LastObserverExceptions = Array.Empty<Exception>();
                _reportedObserverExceptionCount = 0;
            }
            var observerErrors = new List<Exception>(LastObserverExceptions);

            CardTurnFailureReason failure = ValidateBattleState();
            if (failure != CardTurnFailureReason.None)
            {
                return AbortEnemyPhase(failure);
            }

            if (!_playerWindowStatusesAdvanced)
            {
                observerErrors.AddRange(
                    _enemyTurnTransaction.AdvancePlayerWindowStatuses(
                        _battleContext.PlayerState,
                        _playerBlockRuntime,
                        _damageResolver));
                _playerWindowStatusesAdvanced = true;
                LastObserverExceptions = observerErrors.AsReadOnly();
                ReportUnreportedObserverExceptions();
            }

            if (_battleContext.PlayerState.IsDead)
            {
                EnemyActionResult skippedAction = new EnemyActionResult(
                    action: _enemyCardPatternRuntime == null
                        ? _enemyAction
                        : null,
                    cardAction: _enemyCardPatternRuntime?.CurrentStep);
                BattleResult terminalResult =
                    _battleContext.EvaluateBattleResult();
                CardTurnResult terminal = Success(
                    enemyActionResult: skippedAction,
                    battleResult: terminalResult);
                _resolvedEnemyTurn = terminal;
                LastObserverExceptions = observerErrors.AsReadOnly();
                PublishTurnCompleted(terminal);
                return terminal;
            }

            failure = ValidateEnemyAction();
            if (failure != CardTurnFailureReason.None)
            {
                // The definition may have been edited after RequestEndTurn.
                // Preserve the coherent locked phase so the caller can repair it and retry.
                return Failure(failure);
            }

            EnemyState actionOwner = _battleContext.SelectedCardTarget;
            EnemyCardTurnTransactionResult transactionResult =
                _enemyTurnTransaction.Execute(
                    _enemyCardPatternRuntime == null ? _enemyAction : null,
                    _enemyCardPatternRuntime?.CurrentStep,
                    actionOwner,
                    _battleContext.PlayerState,
                    _enemyBlockRuntime,
                    _playerBlockRuntime,
                    _attackReactionRuntime,
                    _damageResolver,
                    deferObserverPublication: true);
            EnemyActionResult actionResult = transactionResult.ActionResult;
            actionResult = WithResolutionSteps(
                actionResult,
                transactionResult.BurnStacksBeforeTick,
                transactionResult.ActionEndStatusDamage);
            int completedTurnsBefore = _battleContext.CardModeCompletedTurns;
            int cursorBefore = actionOwner.CardPatternCursor;
            string cardActionIdBefore = actionOwner.CurrentCardActionId;
            bool sealWasActive = _battleContext.IsModeSwitchSealed;
            int sealTurnsBefore = _battleContext.ModeSealRemainingCardTurns;
            bool ownedSealBefore = _ownsActiveModeSeal;
            EnemyCardPatternStepData resolvedCardAction = actionResult.CardAction;
            try
            {
                _battleContext.CardModeCompletedTurns++;
                _battleContext.TickModeSealCardTurn();
                if (_ownsActiveModeSeal
                    && !_battleContext.IsModeSwitchSealed)
                {
                    _ownsActiveModeSeal = false;
                }

                if (resolvedCardAction?.ActionType == EnemyCardActionType.ModeSeal)
                {
                    _battleContext.ActivateModeSeal(
                        resolvedCardAction.ModeSealCardTurns);
                    _ownsActiveModeSeal = true;
                }

                _enemyCardPatternRuntime?.CommitAndAdvance();
            }
            catch
            {
                _battleContext.CardModeCompletedTurns = completedTurnsBefore;
                actionOwner.CardPatternCursor = cursorBefore;
                actionOwner.CurrentCardActionId = cardActionIdBefore;
                if (sealWasActive)
                {
                    _battleContext.ActivateModeSeal(sealTurnsBefore);
                }
                else
                {
                    _battleContext.ClearModeSeal();
                }
                _ownsActiveModeSeal = ownedSealBefore;
                transactionResult.Rollback();
                throw;
            }

            BattleResult battleResult = _battleContext.EvaluateBattleResult();

            CardTurnResult completion = Success(
                enemyActionResult: actionResult,
                battleResult: battleResult);
            _resolvedEnemyTurn = completion;
            observerErrors.AddRange(transactionResult.PublishObservers());
            LastObserverExceptions = observerErrors.AsReadOnly();
            PublishTurnCompleted(completion);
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
                steps.AsReadOnly(),
                actionResult.CardAction);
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

            if (_ownsEnemyBlockRuntime)
            {
                _enemyBlockRuntime.Dispose();
            }

            if (_ownsActiveModeSeal)
            {
                _battleContext.ClearModeSeal();
                _ownsActiveModeSeal = false;
            }

            ClearIntent();
            _resolvedEnemyTurn = null;
            _battleContext.IsCardTurnResolving = false;
            _isDisposed = true;
        }

        private CardTurnResult StartTurnCore()
        {
            _resolvedEnemyTurn = null;
            _playerWindowStatusesAdvanced = false;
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
                if (_enemyCardPatternRuntime == null)
                {
                    _enemyActionResolver.Validate(
                        _enemyAction,
                        _battleContext.SelectedCardTarget);
                }
                else
                {
                    _enemyActionResolver.Validate(
                        _enemyCardPatternRuntime.CurrentStep,
                        _battleContext.SelectedCardTarget,
                        _battleContext.PlayerState,
                        _enemyBlockRuntime);
                }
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
            bool sameOwner = ReferenceEquals(_intentOwner, owner);
            if (_intentOwner != null
                && !sameOwner
                && _ownsCurrentCardActionId)
            {
                _intentOwner.CurrentCardActionId = null;
            }

            _intentOwner = owner;
            CurrentIntent = intent;
            if (sameOwner && _ownsCurrentCardActionId)
            {
                owner.CurrentCardActionId = intent.Id;
            }
            else if (string.IsNullOrWhiteSpace(owner.CurrentCardActionId))
            {
                owner.CurrentCardActionId = intent.Id;
                _ownsCurrentCardActionId = true;
            }
            else
            {
                // A card-pattern runtime owns this persistent ID. Legacy intent
                // presentation must not replace or clear it.
                _ownsCurrentCardActionId = false;
            }

            OnEnemyIntentChanged?.Invoke(intent);
        }

        private void ClearIntent()
        {
            if (_intentOwner != null && _ownsCurrentCardActionId)
            {
                _intentOwner.CurrentCardActionId = null;
            }

            _intentOwner = null;
            _ownsCurrentCardActionId = false;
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

        private void PublishTurnCompleted(CardTurnResult result)
        {
            var errors = new List<Exception>(LastObserverExceptions);
            if (OnTurnCompleted != null)
            {
                foreach (Action<CardTurnResult> observer in
                         OnTurnCompleted.GetInvocationList())
                {
                    try
                    {
                        observer(result);
                    }
                    catch (Exception exception)
                    {
                        errors.Add(exception);
                    }
                }
            }

            LastObserverExceptions = errors.AsReadOnly();
            ReportUnreportedObserverExceptions();
        }

        private void ReportUnreportedObserverExceptions()
        {
            if (OnObserverException == null)
            {
                return;
            }

            int reportStart = _reportedObserverExceptionCount;
            int reportEnd = LastObserverExceptions.Count;
            _reportedObserverExceptionCount = reportEnd;
            for (int index = reportStart;
                 index < reportEnd;
                 index++)
            {
                foreach (Action<Exception> reporter in
                         OnObserverException.GetInvocationList())
                {
                    try
                    {
                        reporter(LastObserverExceptions[index]);
                    }
                    catch
                    {
                        // Diagnostics must not change a committed combat result.
                    }
                }
            }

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
