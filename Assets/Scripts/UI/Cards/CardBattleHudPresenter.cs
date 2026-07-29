using System;
using Game.Audio;
using Game.Battle;
using Game.Cards;
using Game.Cards.Presentation;
using Game.Core.Events;
using Game.Core.Runtime;
using Game.Enemies;
using Game.UI.Cards.Demo;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Cards
{
    /// <summary>
    /// Presents card-battle state and forwards UI requests to the runtime
    /// controllers without directly mutating combat state.
    /// </summary>
    public sealed class CardBattleHudPresenter : MonoBehaviour
    {
        [SerializeField] private CardHandPresenter handPresenter;
        [SerializeField] private Text playerHealthText;
        [SerializeField] private Slider playerHealthBar;
        [SerializeField] private Text blockText;
        [SerializeField] private Text enemyHealthText;
        [SerializeField] private Slider enemyHealthBar;
        [SerializeField] private Text energyText;
        [SerializeField] private Text pileText;
        [SerializeField] private Text phaseText;
        [SerializeField] private Text completedTurnsText;
        [SerializeField] private Text intentText;
        [SerializeField] private Text resultText;
        [SerializeField] private Button endTurnButton;
        [SerializeField] private Button completeEnemyTurnButton;
        [SerializeField] private Button actionModeButton;
        [SerializeField] private TMPro.TMP_Text actionModeRequirementText;
        [SerializeField] private bool requireCombatantHud;
        [SerializeField] private CardEnemyTurnPresentationCoordinator
            enemyTurnCoordinator;
        [Header("Card Mode Demo")]
        [SerializeField] private Sprite playerPortrait;
        [SerializeField] private EnemyCardViewCatalog enemyViewCatalog;
        [SerializeField] private CardModeCombatantHudPresenter playerCombatantHud;
        [SerializeField] private CardModeCombatantHudPresenter enemyCombatantHud;
        [SerializeField] private EnemyIntentHudPresenter enemyIntentHud;
        [SerializeField] private CombatantStatusHudPresenter playerStatusHud;
        [SerializeField] private CombatantStatusHudPresenter enemyStatusHud;
        [SerializeField] private CombatHitFeedbackPresenter playerHitFeedback;
        [SerializeField] private CombatHitFeedbackPresenter enemyHitFeedback;
        [SerializeField] private CardPilePresenter drawPilePresenter;
        [SerializeField] private CardPilePresenter discardPilePresenter;
        [SerializeField] private CardPileModalPresenter pileModalPresenter;

        private BattleContext battleContext;
        private DeckRuntime deckRuntime;
        private CardBattleController cardBattleController;
        private CardTurnController cardTurnController;
        private DamageResolver damageResolver;
        private PlayerState registeredPlayerState;
        private EnemyState registeredEnemyState;
        private bool areListenersRegistered;
        private bool isPileModalOpen;
        private bool isCoordinatorListenerRegistered;
        private BattleModePolicy actionModePolicy;
        private Func<bool> actionModeReturnRequested;

        public event Action<
            CardEnemyTurnPresentationState,
            CardTurnResult> OnEnemyTurnPresentationFailed;

        /// <summary>
        /// Connects the optional action-return affordance to the controller-owned
        /// transition path. The HUD only presents policy state and requests action.
        /// </summary>
        public void ConfigureActionModeReturn(
            BattleModePolicy policy,
            Func<bool> onReturnRequested)
        {
            actionModePolicy = policy;
            actionModeReturnRequested = onReturnRequested;
            RefreshActionModeReturn();
        }

        public bool Initialize(
            CardHandPresenter hand,
            Text playerHealth,
            Slider playerHealthSlider,
            Text block,
            Text enemyHealth,
            Slider enemyHealthSlider,
            Text energy,
            Text piles,
            Text phase,
            Text completedTurns,
            Text intent,
            Text result,
            Button endTurn,
            Button completeEnemyTurn)
        {
            if (playerHealth == null
                || playerHealthSlider == null
                || block == null
                || enemyHealth == null
                || enemyHealthSlider == null)
            {
                Debug.LogError(
                    "CardBattleHudPresenter requires player and enemy health UI plus block text.",
                    this);
                return false;
            }

            playerHealthText = playerHealth;
            playerHealthBar = playerHealthSlider;
            blockText = block;
            enemyHealthText = enemyHealth;
            enemyHealthBar = enemyHealthSlider;
            bool initialized = Initialize(
                hand,
                energy,
                piles,
                phase,
                completedTurns,
                intent,
                result,
                endTurn,
                completeEnemyTurn);
            requireCombatantHud = initialized;
            return initialized;
        }

        /// <summary>
        /// Legacy setup overload retained for older development scenes. New card HUDs
        /// should use the overload that also supplies health bars and block text.
        /// </summary>
        public bool Initialize(
            CardHandPresenter hand,
            Text energy,
            Text piles,
            Text phase,
            Text completedTurns,
            Text intent,
            Text result,
            Button endTurn,
            Button completeEnemyTurn)
        {
            if (hand == null
                || energy == null
                || piles == null
                || phase == null
                || completedTurns == null
                || intent == null
                || result == null
                || endTurn == null
                || completeEnemyTurn == null)
            {
                Debug.LogError(
                    "CardBattleHudPresenter requires its hand, status texts, and turn buttons.",
                    this);
                return false;
            }

            UnregisterListeners();
            handPresenter?.Unbind();
            handPresenter = hand;
            energyText = energy;
            pileText = piles;
            phaseText = phase;
            completedTurnsText = completedTurns;
            intentText = intent;
            resultText = result;
            endTurnButton = endTurn;
            completeEnemyTurnButton = completeEnemyTurn;
            if (deckRuntime != null
                && cardBattleController != null
                && cardTurnController != null)
            {
                handPresenter.Bind(
                    deckRuntime,
                    HandleCardClicked,
                    CanPlayCard);
            }

            RegisterListeners();
            RefreshAll();
            return true;
        }

        public bool Bind(
            BattleContext context,
            DeckRuntime deck,
            CardBattleController battleController,
            CardTurnController turnController,
            DamageResolver sharedDamageResolver = null)
        {
            if (context == null
                || deck == null
                || battleController == null
                || turnController == null)
            {
                Debug.LogError(
                    "CardBattleHudPresenter requires all card battle runtime dependencies.",
                    this);
                return false;
            }

            if (!HasValidReferences())
            {
                Debug.LogError(
                    "CardBattleHudPresenter cannot bind because its UI references are missing.",
                    this);
                return false;
            }

            UnregisterListeners();
            handPresenter.Unbind();
            battleContext = context;
            deckRuntime = deck;
            cardBattleController = battleController;
            cardTurnController = turnController;
            damageResolver = sharedDamageResolver;
            enemyTurnCoordinator?.Bind(cardTurnController);
            RegisterCoordinatorListener();

            if (!handPresenter.Bind(deckRuntime, HandleCardClicked, CanPlayCard))
            {
                battleContext = null;
                deckRuntime = null;
                cardBattleController = null;
                cardTurnController = null;
                damageResolver = null;
                return false;
            }

            BindDemoPresenters();
            RegisterListeners();
            SetResult("Card battle HUD bound.");
            RefreshAll();
            return true;
        }

        public void Unbind()
        {
            UnregisterListeners();
            handPresenter?.Unbind();
            battleContext = null;
            deckRuntime = null;
            cardBattleController = null;
            cardTurnController = null;
            damageResolver = null;
            UnregisterCoordinatorListener();
            enemyTurnCoordinator?.Unbind();
            UnbindDemoPresenters();
            ClearDisplays();
        }

        public void SetEnemyTurnCoordinator(
            CardEnemyTurnPresentationCoordinator coordinator)
        {
            UnregisterCoordinatorListener();
            enemyTurnCoordinator?.Unbind();
            enemyTurnCoordinator = coordinator;
            if (enemyTurnCoordinator != null && cardTurnController != null)
            {
                enemyTurnCoordinator.Bind(cardTurnController);
            }

            RegisterCoordinatorListener();
            RefreshButtons();
        }

        private void OnEnable()
        {
            if (deckRuntime != null
                && cardBattleController != null
                && cardTurnController != null)
            {
                handPresenter?.Bind(
                    deckRuntime,
                    HandleCardClicked,
                    CanPlayCard);
                BindDemoPresenters();
            }

            RegisterListeners();
            RegisterCoordinatorListener();
            RefreshAll();
        }

        private void OnDisable()
        {
            UnregisterListeners();
            UnregisterCoordinatorListener();
            handPresenter?.Unbind();
            UnbindDemoPresenters();
        }

        private void OnDestroy()
        {
            UnregisterListeners();
            // OnDisable already unbinds the hand while the hierarchy is still valid.
            // Calling Unbind again during scene destruction can try to reactivate
            // child UI objects that Unity is currently destroying.
        }

        private void RegisterListeners()
        {
            if (areListenersRegistered
                || !isActiveAndEnabled
                || deckRuntime == null
                || cardBattleController == null
                || cardTurnController == null
                || endTurnButton == null
                || completeEnemyTurnButton == null)
            {
                return;
            }

            deckRuntime.OnEnergyChanged += HandleEnergyChanged;
            deckRuntime.OnCardsChanged += HandleCardsChanged;
            cardBattleController.OnCardPlayed += HandleCardPlayed;
            cardTurnController.OnPhaseChanged += HandlePhaseChanged;
            cardTurnController.OnEnemyIntentChanged += HandleIntentChanged;
            cardTurnController.OnTurnCompleted += HandleTurnCompleted;
            registeredPlayerState = battleContext?.PlayerState;
            if (registeredPlayerState != null)
            {
                registeredPlayerState.OnHealthChanged += HandlePlayerHealthChanged;
                registeredPlayerState.OnBlockChanged += HandlePlayerBlockChanged;
            }

            registeredEnemyState = battleContext?.SelectedCardTarget;
            if (registeredEnemyState != null)
            {
                registeredEnemyState.OnHealthChanged += HandleEnemyHealthChanged;
            }

            endTurnButton.onClick.AddListener(HandleEndTurnClicked);
            completeEnemyTurnButton.onClick.AddListener(
                HandleCompleteEnemyTurnClicked);
            actionModeButton?.onClick.AddListener(
                HandleActionModeReturnClicked);
            areListenersRegistered = true;
        }

        private void UnregisterListeners()
        {
            if (!areListenersRegistered)
            {
                return;
            }

            if (deckRuntime != null)
            {
                deckRuntime.OnEnergyChanged -= HandleEnergyChanged;
                deckRuntime.OnCardsChanged -= HandleCardsChanged;
            }

            if (cardBattleController != null)
            {
                cardBattleController.OnCardPlayed -= HandleCardPlayed;
            }

            if (cardTurnController != null)
            {
                cardTurnController.OnPhaseChanged -= HandlePhaseChanged;
                cardTurnController.OnEnemyIntentChanged -= HandleIntentChanged;
                cardTurnController.OnTurnCompleted -= HandleTurnCompleted;
            }

            if (registeredPlayerState != null)
            {
                registeredPlayerState.OnHealthChanged -= HandlePlayerHealthChanged;
                registeredPlayerState.OnBlockChanged -= HandlePlayerBlockChanged;
                registeredPlayerState = null;
            }

            if (registeredEnemyState != null)
            {
                registeredEnemyState.OnHealthChanged -= HandleEnemyHealthChanged;
                registeredEnemyState = null;
            }

            endTurnButton?.onClick.RemoveListener(HandleEndTurnClicked);
            completeEnemyTurnButton?.onClick.RemoveListener(
                HandleCompleteEnemyTurnClicked);
            actionModeButton?.onClick.RemoveListener(
                HandleActionModeReturnClicked);
            areListenersRegistered = false;
        }

        private void HandleActionModeReturnClicked()
        {
            // Both TAB and this button converge on BattleModeController's
            // idempotent transition commit; the view never spends energy itself.
            actionModeReturnRequested?.Invoke();
            RefreshAll();
        }

        private void HandleCardClicked(CardRuntime card)
        {
            if (cardBattleController == null || battleContext == null)
            {
                return;
            }

            CardPlayResult result;
            switch (card.Data.CardType)
            {
                case CardType.Attack:
                    result = cardBattleController.TryPlayAttackCard(
                        card,
                        battleContext.SelectedCardTarget);
                    break;
                case CardType.Defense:
                    result = cardBattleController.TryPlayDefenseCard(card);
                    break;
                case CardType.Utility:
                    result = cardBattleController.TryPlayDrawCard(card);
                    break;
                case CardType.Debuff:
                    result = cardBattleController.TryPlayStatusCard(
                        card,
                        battleContext.SelectedCardTarget);
                    break;
                default:
                    SetResult(
                        $"Play {card.Data.DisplayName} failed: unsupported card type.");
                    RefreshAll();
                    return;
            }

            if (!result.Succeeded)
            {
                SetResult(
                    $"Play {card.Data.DisplayName} failed: {result.FailureReason}.");
            }

            RefreshAll();
        }

        private void HandleEndTurnClicked()
        {
            if (cardTurnController == null)
            {
                return;
            }

            pileModalPresenter?.Close();
            CardTurnResult result = cardTurnController.RequestEndTurn();
            if (result.Succeeded && enemyTurnCoordinator != null)
            {
                enemyTurnCoordinator.TryStart();
            }
            SetResult(result.Succeeded
                ? $"End turn requested: discarded {result.CardsDiscarded} card(s)."
                : $"End turn failed: {result.FailureReason}.");
            RefreshAll();
        }

        private void HandleCompleteEnemyTurnClicked()
        {
            if (cardTurnController == null)
            {
                return;
            }

            CardTurnResult result = cardTurnController.CompleteEnemyTurn();
            SetResult(result.Succeeded
                ? $"Enemy turn completed. Completed turns: {result.CompletedTurns}."
                : $"Enemy turn failed: {result.FailureReason}.");
            RefreshAll();
        }

        private void HandleEnergyChanged(EnergyChangedEventArgs args)
        {
            RefreshAll();
        }

        private void HandleCardsChanged()
        {
            RefreshAll();
        }

        private void HandleCardPlayed(CardPlayResult result)
        {
            SfxPlayer.Play(SfxIds.CardUse);   // OnCardPlayed는 성공 경로에서만 발행된다

            if (result.CardsDrawn > 0)
            {
                SetResult(
                    $"Played {result.Card.Data.DisplayName}: drew {result.CardsDrawn} card(s).");
            }
            else if (result.BlockGained > 0)
            {
                SetResult(
                    $"Played {result.Card.Data.DisplayName}: gained {result.BlockGained} block.");
            }
            else
            {
                int totalDamage = 0;
                for (int index = 0; index < result.DamageResults.Count; index++)
                {
                    totalDamage += result.DamageResults[index].HealthDamage;
                }

                SetResult(
                    $"Played {result.Card.Data.DisplayName}: dealt {totalDamage} damage.");
            }

            RefreshAll();
        }

        private void HandlePhaseChanged(CardTurnPhase phase)
        {
            RefreshAll();
        }

        private void HandleIntentChanged(EnemyActionData intent)
        {
            RefreshAll();
        }

        private void HandleTurnCompleted(CardTurnResult result)
        {
            SetResult(
                $"Enemy action completed. Completed turns: {result.CompletedTurns}.");
            RefreshAll();
        }

        private void HandlePlayerHealthChanged(HealthChangedEventArgs args)
        {
            RefreshCombatantDisplays();
        }

        private void HandlePlayerBlockChanged(BlockChangedEventArgs args)
        {
            RefreshCombatantDisplays();
        }

        private void HandleEnemyHealthChanged(HealthChangedEventArgs args)
        {
            RefreshCombatantDisplays();
        }

        private bool CanPlayCard(CardRuntime card)
        {
            return card != null
                && battleContext != null
                && deckRuntime != null
                && cardTurnController != null
                && battleContext.BattleResult == BattleResult.None
                && !battleContext.PlayerState.IsDead
                && battleContext.CurrentBattleMode == BattleMode.CardMode
                && battleContext.IsCardDuelActive
                && !battleContext.IsCardTurnResolving
                && !isPileModalOpen
                && battleContext.SelectedCardTarget != null
                && !battleContext.SelectedCardTarget.IsDead
                && cardTurnController.Phase == CardTurnPhase.PlayerCardPhase
                && deckRuntime.CurrentEnergy >= card.Data.Cost;
        }

        private void RefreshAll()
        {
            if (!HasValidReferences())
            {
                return;
            }

            if (deckRuntime == null || cardTurnController == null)
            {
                ClearDisplays();
                return;
            }

            RefreshSelectedEnemyListener();
            RefreshCombatantDisplays();
            energyText.text =
                $"Energy: {deckRuntime.CurrentEnergy} / {deckRuntime.MaxEnergy}";
            pileText.text =
                $"Total {GetTotalCardCount()} | Draw {deckRuntime.DrawPile.Count} | "
                + $"Hand {deckRuntime.Hand.Count} | "
                + $"Discard {deckRuntime.DiscardPile.Count} | "
                + $"Exhaust {deckRuntime.ExhaustPile.Count}";
            phaseText.text = $"Phase: {cardTurnController.Phase}";
            completedTurnsText.text =
                $"Completed Turns: {battleContext.CardModeCompletedTurns}";
            intentText.text = FormatIntent(
                cardTurnController.CurrentIntent,
                battleContext.SelectedCardTarget);
            handPresenter.SetEmptyHandMessageVisible(
                cardTurnController.Phase == CardTurnPhase.PlayerCardPhase
                && !battleContext.IsCardTurnResolving);
            handPresenter.Refresh();
            RefreshPiles();
            RefreshButtons();
        }

        private void RefreshSelectedEnemyListener()
        {
            if (!areListenersRegistered || battleContext == null)
            {
                return;
            }

            EnemyState selectedEnemy = battleContext.SelectedCardTarget;
            if (ReferenceEquals(registeredEnemyState, selectedEnemy))
            {
                return;
            }

            if (registeredEnemyState != null)
            {
                registeredEnemyState.OnHealthChanged -= HandleEnemyHealthChanged;
            }

            registeredEnemyState = selectedEnemy;
            if (registeredEnemyState != null)
            {
                registeredEnemyState.OnHealthChanged += HandleEnemyHealthChanged;
            }
        }

        private void RefreshCombatantDisplays()
        {
            PlayerState player = battleContext?.PlayerState;
            if (playerHealthText != null)
            {
                playerHealthText.text = player == null
                    ? "Player HP: -"
                    : $"Player HP: {player.CurrentHealth} / {player.MaxHealth}";
            }

            if (playerHealthBar != null)
            {
                SetHealthBar(
                    playerHealthBar,
                    player?.CurrentHealth ?? 0,
                    player?.MaxHealth ?? 0);
            }

            if (blockText != null)
            {
                blockText.text = $"Block: {player?.Block ?? 0}";
            }

            EnemyState enemy = battleContext?.SelectedCardTarget;
            if (enemyHealthText != null)
            {
                enemyHealthText.text = enemy == null
                    ? "Enemy HP: -"
                    : $"Enemy HP: {enemy.CurrentHealth} / {enemy.MaxHealth}"
                        + FormatStatusSummary(enemy);
            }

            if (enemyHealthBar != null)
            {
                SetHealthBar(
                    enemyHealthBar,
                    enemy?.CurrentHealth ?? 0,
                    enemy?.MaxHealth ?? 0);
            }
        }

        private static void SetHealthBar(Slider slider, int current, int maximum)
        {
            slider.wholeNumbers = true;
            slider.minValue = 0f;
            slider.maxValue = Mathf.Max(1, maximum);
            slider.value = Mathf.Clamp(current, 0, maximum);
        }

        private int GetTotalCardCount()
        {
            return deckRuntime.DrawPile.Count
                + deckRuntime.Hand.Count
                + deckRuntime.DiscardPile.Count
                + deckRuntime.ExhaustPile.Count;
        }

        private void RefreshButtons()
        {
            bool battleOngoing = battleContext != null
                && battleContext.BattleResult == BattleResult.None
                && !battleContext.PlayerState.IsDead
                && battleContext.CurrentBattleMode == BattleMode.CardMode
                && battleContext.IsCardDuelActive
                && battleContext.SelectedCardTarget != null
                && !battleContext.SelectedCardTarget.IsDead;
            endTurnButton.interactable =
                battleOngoing
                && !isPileModalOpen
                && !battleContext.IsCardTurnResolving
                && cardTurnController.Phase == CardTurnPhase.PlayerCardPhase;
            completeEnemyTurnButton.interactable =
                enemyTurnCoordinator == null
                && battleContext != null
                && battleContext.BattleResult == BattleResult.None
                && battleContext.IsCardTurnResolving
                && cardTurnController.Phase == CardTurnPhase.EnemyActionPhase;
            completeEnemyTurnButton.gameObject.SetActive(
                enemyTurnCoordinator == null);
            RefreshActionModeReturn();
        }

        private void RefreshActionModeReturn()
        {
            if (actionModeButton == null)
            {
                return;
            }

            bool hasState = battleContext != null
                && deckRuntime != null
                && cardTurnController != null
                && actionModePolicy != null;
            bool canReturn = hasState
                && battleContext.BattleResult == BattleResult.None
                && battleContext.CurrentBattleMode == BattleMode.CardMode
                && battleContext.IsCardDuelActive
                && actionModePolicy.CanReturnToActionMode(
                    battleContext.CardModeCompletedTurns,
                    deckRuntime.CurrentEnergy,
                    cardTurnController.Phase,
                    battleContext.IsCardTurnResolving,
                    isTransitioning: false);
            actionModeButton.interactable = canReturn;

            if (actionModeRequirementText != null)
            {
                actionModeRequirementText.text = !hasState
                    ? string.Empty
                    : canReturn
                        ? "액션 모드 전환 가능 (TAB)"
                        : $"완료 턴 {battleContext.CardModeCompletedTurns}"
                            + $" / {actionModePolicy.CardTurnsBeforeActionMode}"
                            + $"  ·  에너지 {deckRuntime.CurrentEnergy}"
                            + $" / {actionModePolicy.ActionModeEnergyCost}";
            }
        }

        private void BindDemoPresenters()
        {
            if (battleContext == null || deckRuntime == null || cardTurnController == null)
            {
                return;
            }

            PlayerState player = battleContext.PlayerState;
            EnemyState enemy = battleContext.SelectedCardTarget;
            Sprite enemyPortrait = null;
            enemyViewCatalog?.TryResolve(enemy?.DefinitionId, out enemyPortrait);

            playerCombatantHud?.Bind(player, playerPortrait);
            enemyCombatantHud?.Bind(enemy, enemyPortrait);
            playerStatusHud?.Bind(player);
            enemyStatusHud?.Bind(enemy);
            enemyIntentHud?.Bind(cardTurnController);
            enemyIntentHud?.BindPresentationCoordinator(enemyTurnCoordinator);

            if (damageResolver != null)
            {
                playerHitFeedback?.Bind(damageResolver, player);
                enemyHitFeedback?.Bind(damageResolver, enemy);
            }

            drawPilePresenter?.Bind(
                deckRuntime,
                CardPileKind.Draw,
                HandlePileOpenRequested,
                CanOpenPileModal);
            discardPilePresenter?.Bind(
                deckRuntime,
                CardPileKind.Discard,
                HandlePileOpenRequested,
                CanOpenPileModal);
        }

        private void RegisterCoordinatorListener()
        {
            if (isCoordinatorListenerRegistered
                || !isActiveAndEnabled
                || enemyTurnCoordinator == null)
            {
                return;
            }

            enemyTurnCoordinator.OnFailed += HandleEnemyTurnPresentationFailed;
            enemyTurnCoordinator.OnCompleted +=
                HandleEnemyTurnPresentationCompleted;
            isCoordinatorListenerRegistered = true;
        }

        private void UnregisterCoordinatorListener()
        {
            if (!isCoordinatorListenerRegistered)
            {
                return;
            }

            if (enemyTurnCoordinator != null)
            {
                enemyTurnCoordinator.OnFailed -= HandleEnemyTurnPresentationFailed;
                enemyTurnCoordinator.OnCompleted -=
                    HandleEnemyTurnPresentationCompleted;
            }

            isCoordinatorListenerRegistered = false;
        }

        private void HandleEnemyTurnPresentationFailed(
            CardEnemyTurnPresentationState state,
            CardTurnResult result)
        {
            string failure = result == null
                ? "exception before result"
                : result.FailureReason.ToString();
            SetResult(
                $"Enemy presentation failed: {state} ({failure})");
            OnEnemyTurnPresentationFailed?.Invoke(state, result);
        }

        private void HandleEnemyTurnPresentationCompleted()
        {
            // The next PlayerCardPhase is committed inside the coordinator's
            // completion callback while IsRunning is still true. Refresh once
            // the sequence is terminal so pile buttons use the settled state.
            RefreshPiles();
            RefreshButtons();
        }

        private void UnbindDemoPresenters()
        {
            pileModalPresenter?.Close();
            isPileModalOpen = false;
            drawPilePresenter?.Unbind();
            discardPilePresenter?.Unbind();
            playerCombatantHud?.Unbind();
            enemyCombatantHud?.Unbind();
            playerStatusHud?.Unbind();
            enemyStatusHud?.Unbind();
            enemyIntentHud?.Unbind();
            playerHitFeedback?.Unbind();
            enemyHitFeedback?.Unbind();
        }

        private void HandlePileOpenRequested(CardPileSnapshot snapshot)
        {
            if (!CanOpenPileModal())
            {
                return;
            }

            pileModalPresenter?.Open(snapshot, HandlePileModalVisibilityChanged);
        }

        private void HandlePileModalVisibilityChanged(bool visible)
        {
            isPileModalOpen = visible;
            handPresenter?.Refresh();
            RefreshPiles();
            RefreshButtons();
        }

        /// <summary>
        /// Re-evaluates pile interaction against the latest committed battle mode.
        /// Deck events alone are insufficient because mode entry can change the
        /// predicate without changing any pile contents.
        /// </summary>
        private void RefreshPiles()
        {
            drawPilePresenter?.RefreshPresentation();
            discardPilePresenter?.RefreshPresentation();
        }

        private bool CanOpenPileModal()
        {
            return battleContext != null
                && cardTurnController != null
                && battleContext.BattleResult == BattleResult.None
                && battleContext.CurrentBattleMode == BattleMode.CardMode
                && battleContext.IsCardDuelActive
                && !battleContext.IsCardTurnResolving
                && (enemyTurnCoordinator == null || !enemyTurnCoordinator.IsRunning)
                && !isPileModalOpen;
        }

        private static string FormatIntent(EnemyActionData intent, EnemyState owner)
        {
            if (intent == null)
            {
                return "Intent: -";
            }

            switch (intent.IntentType)
            {
                case IntentType.Attack:
                    if (StatusEffects.HasSlow(owner))
                    {
                        int reducedDamage =
                            DamageResolver.CalculateDamageAfterAttackerMultiplier(
                                intent.DamagePerHit,
                                StatusEffects.SlowMultiplier);
                        return $"Intent: Attack {intent.DamagePerHit} x {intent.HitCount} "
                            + $"→ Slow {reducedDamage} x {intent.HitCount}";
                    }
                    return $"Intent: Attack {intent.DamagePerHit} x {intent.HitCount}";
                case IntentType.Defend:
                    return $"Intent: Defend +{intent.BlockAmount}";
                case IntentType.ApplyStatus:
                    return "Intent: Status";
                default:
                    return "Intent: Unknown";
            }
        }

        private static string FormatStatusSummary(EnemyState enemy)
        {
            for (int index = 0; index < enemy.StatusEffects.Count; index++)
            {
                StatusEffectRuntime effect = enemy.StatusEffects[index];
                if (effect.StatusEffectId == StatusEffects.SlowId)
                {
                    return $" | Slow: {effect.StackCount} turn(s), -25% damage / projectile speed";
                }
            }

            return string.Empty;
        }

        private void SetResult(string message)
        {
            if (resultText != null)
            {
                resultText.text = "Result: " + (message ?? string.Empty);
            }
        }

        private void ClearDisplays()
        {
            if (playerHealthText != null)
            {
                playerHealthText.text = "Player HP: -";
            }

            if (playerHealthBar != null)
            {
                SetHealthBar(playerHealthBar, 0, 0);
            }

            if (blockText != null)
            {
                blockText.text = "Block: 0";
            }

            if (enemyHealthText != null)
            {
                enemyHealthText.text = "Enemy HP: -";
            }

            if (enemyHealthBar != null)
            {
                SetHealthBar(enemyHealthBar, 0, 0);
            }

            if (energyText != null)
            {
                energyText.text = "Energy: 0 / 0";
            }

            if (pileText != null)
            {
                pileText.text =
                    "Total 0 | Draw 0 | Hand 0 | Discard 0 | Exhaust 0";
            }

            if (phaseText != null)
            {
                phaseText.text = "Phase: NotStarted";
            }

            if (completedTurnsText != null)
            {
                completedTurnsText.text = "Completed Turns: 0";
            }

            if (intentText != null)
            {
                intentText.text = "Intent: -";
            }

            if (resultText != null)
            {
                resultText.text = "Result: -";
            }

            if (endTurnButton != null)
            {
                endTurnButton.interactable = false;
            }
            if (actionModeButton != null)
            {
                actionModeButton.interactable = false;
            }
            if (actionModeRequirementText != null)
            {
                actionModeRequirementText.text = string.Empty;
            }

            if (completeEnemyTurnButton != null)
            {
                completeEnemyTurnButton.interactable = false;
            }
        }

        private bool HasValidReferences()
        {
            bool hasCoreReferences = handPresenter != null
                && energyText != null
                && pileText != null
                && phaseText != null
                && completedTurnsText != null
                && intentText != null
                && resultText != null
                && endTurnButton != null
                && completeEnemyTurnButton != null;

            return hasCoreReferences
                && (!requireCombatantHud
                    || (playerHealthText != null
                        && playerHealthBar != null
                        && blockText != null
                        && enemyHealthText != null
                        && enemyHealthBar != null));
        }
    }
}
