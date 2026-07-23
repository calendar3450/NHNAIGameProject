using System;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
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
        [SerializeField] private Text energyText;
        [SerializeField] private Text pileText;
        [SerializeField] private Text phaseText;
        [SerializeField] private Text completedTurnsText;
        [SerializeField] private Text intentText;
        [SerializeField] private Text resultText;
        [SerializeField] private Button endTurnButton;
        [SerializeField] private Button completeEnemyTurnButton;

        private BattleContext battleContext;
        private DeckRuntime deckRuntime;
        private CardBattleController cardBattleController;
        private CardTurnController cardTurnController;
        private bool areListenersRegistered;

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
            CardTurnController turnController)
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

            if (!handPresenter.Bind(deckRuntime, HandleCardClicked, CanPlayCard))
            {
                battleContext = null;
                deckRuntime = null;
                cardBattleController = null;
                cardTurnController = null;
                return false;
            }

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
            ClearDisplays();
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
            }

            RegisterListeners();
            RefreshAll();
        }

        private void OnDisable()
        {
            UnregisterListeners();
            handPresenter?.Unbind();
        }

        private void OnDestroy()
        {
            UnregisterListeners();
            handPresenter?.Unbind();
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
            endTurnButton.onClick.AddListener(HandleEndTurnClicked);
            completeEnemyTurnButton.onClick.AddListener(
                HandleCompleteEnemyTurnClicked);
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

            endTurnButton?.onClick.RemoveListener(HandleEndTurnClicked);
            completeEnemyTurnButton?.onClick.RemoveListener(
                HandleCompleteEnemyTurnClicked);
            areListenersRegistered = false;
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

            CardTurnResult result = cardTurnController.RequestEndTurn();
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
            intentText.text = FormatIntent(cardTurnController.CurrentIntent);
            handPresenter.Refresh();
            RefreshButtons();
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
                && !battleContext.IsCardTurnResolving
                && cardTurnController.Phase == CardTurnPhase.PlayerCardPhase;
            completeEnemyTurnButton.interactable =
                battleContext != null
                && battleContext.BattleResult == BattleResult.None
                && battleContext.IsCardTurnResolving
                && cardTurnController.Phase == CardTurnPhase.EnemyActionPhase;
        }

        private static string FormatIntent(EnemyActionData intent)
        {
            if (intent == null)
            {
                return "Intent: -";
            }

            switch (intent.IntentType)
            {
                case IntentType.Attack:
                    return $"Intent: Attack {intent.DamagePerHit} x {intent.HitCount}";
                case IntentType.Defend:
                    return $"Intent: Defend +{intent.BlockAmount}";
                case IntentType.ApplyStatus:
                    return "Intent: Status";
                default:
                    return "Intent: Unknown";
            }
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

            if (completeEnemyTurnButton != null)
            {
                completeEnemyTurnButton.interactable = false;
            }
        }

        private bool HasValidReferences()
        {
            return handPresenter != null
                && energyText != null
                && pileText != null
                && phaseText != null
                && completedTurnsText != null
                && intentText != null
                && resultText != null
                && endTurnButton != null
                && completeEnemyTurnButton != null;
        }
    }
}
