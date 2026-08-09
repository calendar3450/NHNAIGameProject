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
using UnityEngine.EventSystems;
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
        [SerializeField] private Selectable actionModeTooltipTarget;
        [SerializeField] private TMPro.TMP_Text actionModeRequirementText;
        [SerializeField] private Text endTurnStatusText;
        [SerializeField] private TooltipPresenter cardTooltip;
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
        private EventTrigger registeredActionModeTooltipTrigger;
        private EventTrigger registeredEnergyTooltipTrigger;
        private RectTransform energyTooltipTarget;

        public event Action<
            CardEnemyTurnPresentationState,
            CardTurnResult> OnEnemyTurnPresentationFailed;

        public bool IsPileModalOpen => isPileModalOpen;
        public string EndTurnWarningText { get; private set; } = string.Empty;
        public string ActionModeDisabledReason { get; private set; } = string.Empty;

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
            RegisterHudTooltipTriggers();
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
            RegisterHudTooltipTriggers();
            ApplyButtonFeedback();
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
            RegisterHudTooltipTriggers();
            ApplyButtonFeedback();
            RefreshAll();
        }

        private void OnDisable()
        {
            UnregisterListeners();
            UnregisterCoordinatorListener();
            handPresenter?.Unbind();
            UnbindDemoPresenters();
            cardTooltip?.Hide();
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
                registeredPlayerState.OnStatusEffectsChanged +=
                    HandlePlayerStatusEffectsChanged;
            }

            registeredEnemyState = battleContext?.SelectedCardTarget;
            if (registeredEnemyState != null)
            {
                registeredEnemyState.OnHealthChanged += HandleEnemyHealthChanged;
                registeredEnemyState.OnBlockChanged += HandleEnemyBlockChanged;
                registeredEnemyState.OnStatusEffectsChanged +=
                    HandleEnemyStatusEffectsChanged;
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
                registeredPlayerState.OnStatusEffectsChanged -=
                    HandlePlayerStatusEffectsChanged;
                registeredPlayerState = null;
            }

            if (registeredEnemyState != null)
            {
                registeredEnemyState.OnHealthChanged -= HandleEnemyHealthChanged;
                registeredEnemyState.OnBlockChanged -= HandleEnemyBlockChanged;
                registeredEnemyState.OnStatusEffectsChanged -=
                    HandleEnemyStatusEffectsChanged;
                registeredEnemyState = null;
            }

            endTurnButton?.onClick.RemoveListener(HandleEndTurnClicked);
            completeEnemyTurnButton?.onClick.RemoveListener(
                HandleCompleteEnemyTurnClicked);
            actionModeButton?.onClick.RemoveListener(
                HandleActionModeReturnClicked);
            areListenersRegistered = false;
        }

        /// <summary>
        /// 턴 버튼들이 '지금 눌리는 상태인지'를 시각적으로 보여주게 한다.
        /// 씬에 저장된 기본 ColorBlock은 호버 변화가 사실상 없어 여기서 덮어쓴다.
        /// </summary>
        private void ApplyButtonFeedback()
        {
            UiButtonFeedback.Apply(endTurnButton);
            UiButtonFeedback.Apply(completeEnemyTurnButton);
            UiButtonFeedback.Apply(actionModeButton);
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

            CardPlayResult result = cardBattleController.TryPlayCard(
                card,
                battleContext.SelectedCardTarget);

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
            RefreshAll();
        }

        private void HandlePlayerBlockChanged(BlockChangedEventArgs args)
        {
            RefreshAll();
        }

        private void HandlePlayerStatusEffectsChanged(
            StatusEffectsChangedEventArgs args)
        {
            RefreshAll();
        }

        private void HandleEnemyHealthChanged(HealthChangedEventArgs args)
        {
            RefreshAll();
        }

        private void HandleEnemyBlockChanged(BlockChangedEventArgs args)
        {
            RefreshAll();
        }

        private void HandleEnemyStatusEffectsChanged(
            StatusEffectsChangedEventArgs args)
        {
            RefreshAll();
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
            energyText.text = deckRuntime.CurrentEnergy.ToString();
            pileText.text =
                $"Total {GetTotalCardCount()} | Draw {deckRuntime.DrawPile.Count} | "
                + $"Hand {deckRuntime.Hand.Count} | "
                + $"Discard {deckRuntime.DiscardPile.Count} | "
                + $"Exhaust {deckRuntime.ExhaustPile.Count}";
            phaseText.text = $"Phase: {cardTurnController.Phase}";
            completedTurnsText.text =
                $"현재 턴 {battleContext.CardModeCompletedTurns + 1}";
            intentText.text = FormatIntent(
                cardTurnController,
                battleContext.SelectedCardTarget,
                battleContext.PlayerState);
            handPresenter.SetEmptyHandMessageVisible(
                cardTurnController.Phase == CardTurnPhase.PlayerCardPhase
                && !battleContext.IsCardTurnResolving);
            handPresenter.Refresh();
            RefreshCardCombatPreviews();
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
                registeredEnemyState.OnBlockChanged -= HandleEnemyBlockChanged;
                registeredEnemyState.OnStatusEffectsChanged -=
                    HandleEnemyStatusEffectsChanged;
            }

            registeredEnemyState = selectedEnemy;
            if (registeredEnemyState != null)
            {
                registeredEnemyState.OnHealthChanged += HandleEnemyHealthChanged;
                registeredEnemyState.OnBlockChanged += HandleEnemyBlockChanged;
                registeredEnemyState.OnStatusEffectsChanged +=
                    HandleEnemyStatusEffectsChanged;
            }
        }

        private void RefreshCardCombatPreviews()
        {
            if (handPresenter == null)
            {
                return;
            }

            PlayerState player = battleContext?.PlayerState;
            EnemyState target = battleContext?.SelectedCardTarget;
            for (int index = 0; index < handPresenter.VisibleCardCount; index++)
            {
                handPresenter.GetVisibleCardView(index)
                    ?.SetCombatPreview(player, target, cardTooltip);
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
            RefreshEndTurnWarning();
            RefreshActionModeReturn();
        }

        private void RefreshEndTurnWarning()
        {
            PlayerState player = battleContext?.PlayerState;
            CardEndTurnStatusForecast forecast =
                CardCombatForecast.CreateEndTurnStatus(player);
            EndTurnWarningText = forecast.RawDamage <= 0
                ? string.Empty
                : $"화상 예정 피해 {forecast.RawDamage}"
                    + (forecast.IsLethal ? " · 치명 가능" : string.Empty);
            if (endTurnStatusText != null)
            {
                endTurnStatusText.text = EndTurnWarningText;
                endTurnStatusText.color = forecast.IsLethal
                    ? new Color(0.95f, 0.25f, 0.2f, 1f)
                    : Color.white;
            }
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
                && !isPileModalOpen
                && battleContext.BattleResult == BattleResult.None
                && battleContext.CurrentBattleMode == BattleMode.CardMode
                && battleContext.IsCardDuelActive
                && actionModePolicy.CanReturnToActionMode(
                    battleContext.CardModeCompletedTurns,
                    deckRuntime.CurrentEnergy,
                    cardTurnController.Phase,
                    battleContext.IsCardTurnResolving,
                    isTransitioning: false,
                    isModeSwitchSealed: battleContext.IsModeSwitchSealed);
            actionModeButton.interactable = canReturn;
            ActionModeDisabledReason = hasState && !canReturn
                ? BuildActionModeDisabledReason()
                : string.Empty;
            if (canReturn || string.IsNullOrEmpty(ActionModeDisabledReason))
            {
                HideActionModeTooltip();
            }
            if (actionModeTooltipTarget != null)
            {
                actionModeTooltipTarget.gameObject.SetActive(
                    hasState
                    && !canReturn
                    && !string.IsNullOrEmpty(ActionModeDisabledReason));
            }

            if (actionModeRequirementText != null)
            {
                actionModeRequirementText.text = !hasState
                    ? string.Empty
                    : canReturn
                        ? "액션 모드 전환 가능 (TAB)"
                        : battleContext.IsModeSwitchSealed
                            && battleContext.ModeSealRemainingCardTurns > 0
                            ? ActionModeDisabledReason
                        : $"진행도 {battleContext.CardModeCompletedTurns}"
                            + $" / {actionModePolicy.CardTurnsBeforeActionMode}"
                            + $" · 에너지 {deckRuntime.CurrentEnergy}"
                            + $" / {actionModePolicy.ActionModeEnergyCost}";
            }
        }

        private string BuildActionModeDisabledReason()
        {
            if (battleContext.IsModeSwitchSealed
                && battleContext.ModeSealRemainingCardTurns > 0)
            {
                return "모드 전환 봉인 · "
                    + $"{battleContext.ModeSealRemainingCardTurns}턴";
            }

            if (battleContext.IsCardTurnResolving)
            {
                return "행동 해결 중입니다";
            }

            if (cardTurnController.Phase != CardTurnPhase.PlayerCardPhase)
            {
                return "지금은 전환할 수 없습니다";
            }

            if (isPileModalOpen
                || battleContext.BattleResult != BattleResult.None
                || battleContext.CurrentBattleMode != BattleMode.CardMode
                || !battleContext.IsCardDuelActive
                || battleContext.IsModeSwitchSealed)
            {
                return "전환이 잠겨 있습니다";
            }

            if (battleContext.CardModeCompletedTurns
                < actionModePolicy.CardTurnsBeforeActionMode)
            {
                return "턴 수가 부족합니다";
            }

            if (deckRuntime.CurrentEnergy < actionModePolicy.ActionModeEnergyCost)
            {
                return "에너지가 부족합니다";
            }

            return "전환이 잠겨 있습니다";
        }

        private void RegisterHudTooltipTriggers()
        {
            if (cardTooltip == null)
            {
                return;
            }

            GameObject resolvedActionTarget = ResolveActionModeTooltipTarget();
            if (resolvedActionTarget != null
                && (registeredActionModeTooltipTrigger == null
                    || registeredActionModeTooltipTrigger.gameObject
                        != resolvedActionTarget))
            {
                registeredActionModeTooltipTrigger =
                    GetOrAddEventTrigger(resolvedActionTarget);
                AddTooltipEntry(
                    registeredActionModeTooltipTrigger,
                    EventTriggerType.PointerEnter,
                    ShowActionModeDisabledTooltip);
                AddTooltipEntry(
                    registeredActionModeTooltipTrigger,
                    EventTriggerType.Select,
                    ShowActionModeDisabledTooltip);
                AddTooltipEntry(
                    registeredActionModeTooltipTrigger,
                    EventTriggerType.PointerExit,
                    HideActionModeTooltip);
                AddTooltipEntry(
                    registeredActionModeTooltipTrigger,
                    EventTriggerType.Deselect,
                    HideActionModeTooltip);
            }

            RectTransform resolvedEnergyTarget = ResolveEnergyTooltipTarget();
            if (resolvedEnergyTarget != null
                && (registeredEnergyTooltipTrigger == null
                    || registeredEnergyTooltipTrigger.gameObject
                        != resolvedEnergyTarget.gameObject))
            {
                energyTooltipTarget = resolvedEnergyTarget;
                registeredEnergyTooltipTrigger =
                    GetOrAddEventTrigger(energyTooltipTarget.gameObject);
                AddTooltipEntry(
                    registeredEnergyTooltipTrigger,
                    EventTriggerType.PointerEnter,
                    ShowEnergyTooltip);
                AddTooltipEntry(
                    registeredEnergyTooltipTrigger,
                    EventTriggerType.Select,
                    ShowEnergyTooltip);
                AddTooltipEntry(
                    registeredEnergyTooltipTrigger,
                    EventTriggerType.PointerExit,
                    HideEnergyTooltip);
                AddTooltipEntry(
                    registeredEnergyTooltipTrigger,
                    EventTriggerType.Deselect,
                    HideEnergyTooltip);
            }
        }

        private void ShowActionModeDisabledTooltip(BaseEventData _)
        {
            if (actionModeButton == null
                || actionModeButton.interactable
                || string.IsNullOrEmpty(ActionModeDisabledReason))
            {
                HideActionModeTooltip();
                return;
            }

            cardTooltip?.Schedule(
                ActionModeDisabledReason,
                ResolveActionModeTooltipTarget()?.transform as RectTransform);
        }

        private void ShowEnergyTooltip(BaseEventData _)
        {
            if (deckRuntime == null || energyText == null)
            {
                HideEnergyTooltip();
                return;
            }

            cardTooltip?.Schedule(
                $"에너지 {deckRuntime.CurrentEnergy} / {deckRuntime.MaxEnergy}",
                energyTooltipTarget ?? energyText.rectTransform);
        }

        private void HideActionModeTooltip(BaseEventData _ = null)
        {
            cardTooltip?.Hide(actionModeButton?.transform as RectTransform);
            if (actionModeTooltipTarget != null)
            {
                cardTooltip?.Hide(
                    actionModeTooltipTarget.transform as RectTransform);
            }
        }

        private void HideEnergyTooltip(BaseEventData _ = null)
        {
            cardTooltip?.Hide(energyTooltipTarget ?? energyText?.rectTransform);
        }

        private RectTransform ResolveEnergyTooltipTarget()
        {
            if (energyText == null)
            {
                return null;
            }

            RectTransform parent = energyText.transform.parent as RectTransform;
            Graphic parentGraphic = parent == null
                ? null
                : parent.GetComponent<Graphic>();
            return parentGraphic != null && parentGraphic.raycastTarget
                ? parent
                : energyText.rectTransform;
        }

        private GameObject ResolveActionModeTooltipTarget()
        {
            return actionModeTooltipTarget != null
                ? actionModeTooltipTarget.gameObject
                : actionModeButton?.gameObject;
        }

        private static EventTrigger GetOrAddEventTrigger(GameObject target)
        {
            EventTrigger trigger = target.GetComponent<EventTrigger>();
            return trigger == null ? target.AddComponent<EventTrigger>() : trigger;
        }

        private static void AddTooltipEntry(
            EventTrigger trigger,
            EventTriggerType eventType,
            Action<BaseEventData> callback)
        {
            trigger.triggers ??= new System.Collections.Generic.List<EventTrigger.Entry>();
            var entry = new EventTrigger.Entry { eventID = eventType };
            entry.callback.AddListener(data => callback(data));
            trigger.triggers.Add(entry);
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

            playerCombatantHud?.Bind(player, playerPortrait, damageResolver);
            enemyCombatantHud?.Bind(enemy, enemyPortrait, damageResolver);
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

        private static string FormatIntent(
            CardTurnController controller,
            EnemyState owner,
            PlayerState player)
        {
            EnemyCardPatternStepData cardAction = controller?.CurrentCardAction;
            if (cardAction != null)
            {
                EnemyIntentForecast forecast = EnemyIntentForecast.Create(
                    cardAction,
                    owner,
                    player,
                    controller.EnemyBlockRuntime);
                switch (cardAction.ActionType)
                {
                    case EnemyCardActionType.Attack:
                        return $"Intent: Attack {forecast.DamagePerHit} x {forecast.HitCount}";
                    case EnemyCardActionType.AttackThenStatus:
                        return $"Intent: Attack {forecast.DamagePerHit} x {forecast.HitCount}"
                            + $" then {cardAction.StatusEffectId} {cardAction.StatusAmount}";
                    case EnemyCardActionType.Block:
                        return $"Intent: Block +{forecast.BlockGained}"
                            + (cardAction.BlockCap > 0
                                ? $" ({forecast.FinalBlock}/{cardAction.BlockCap})"
                                : string.Empty);
                    case EnemyCardActionType.Prepare:
                        return "Intent: Prepare";
                    case EnemyCardActionType.ApplyStatus:
                        return $"Intent: {cardAction.StatusEffectId} {cardAction.StatusAmount}";
                }
            }

            EnemyActionData intent = controller?.CurrentIntent;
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
                    return $" | Slow: {effect.RemainingUnits} turn(s), -25% direct damage";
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
                energyText.text = "0";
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
                completedTurnsText.text = "현재 턴 1";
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
            EndTurnWarningText = string.Empty;
            ActionModeDisabledReason = string.Empty;
            if (endTurnStatusText != null)
            {
                endTurnStatusText.text = string.Empty;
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
