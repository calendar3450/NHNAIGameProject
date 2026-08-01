using System;
using Game.Cards;
using Game.Cards.Presentation;
using UnityEngine;

namespace Game.UI.Cards.Demo
{
    /// <summary>
    /// Connects the pure enemy-turn sequence to Unity lifecycle and presentation.
    /// </summary>
    public sealed class CardEnemyTurnPresentationCoordinator : MonoBehaviour
    {
        [SerializeField] private CardModeVisualStyle visualStyle;

        private CardTurnController controller;
        private CardEnemyTurnPresentationSequence sequence;
        private ICardPresentationClock clock;

        public event Action<EnemyActionResult> OnImpact;
        public event Action OnWindupStarted;
        public event Action OnCompleted;
        public event Action<CardEnemyTurnPresentationState, CardTurnResult> OnFailed;

        public bool IsRunning =>
            sequence != null
            && (sequence.State == CardEnemyTurnPresentationState.Windup
                || sequence.State
                    == CardEnemyTurnPresentationState.WaitingForGate);

        public bool Bind(CardTurnController turnController)
        {
            return Bind(turnController, new UnityCardPresentationClock());
        }

        /// <summary>
        /// Binds a presentation clock explicitly so tests can advance the existing
        /// sequence without waiting for wall-clock time.
        /// </summary>
        public bool Bind(
            CardTurnController turnController,
            ICardPresentationClock presentationClock)
        {
            if (turnController == null || presentationClock == null)
            {
                return false;
            }

            Unbind();
            controller = turnController;
            clock = presentationClock;
            sequence = CreateSequence();
            return true;
        }

        public bool TryStart()
        {
            if (controller == null
                || controller.Phase != CardTurnPhase.EnemyActionPhase)
            {
                return false;
            }

            if (sequence == null || sequence.IsTerminal)
            {
                sequence = CreateSequence();
            }

            bool started = sequence.TryStart(
                controller.ResolveEnemyAction,
                result => OnImpact?.Invoke(result),
                controller.CompleteResolvedEnemyTurn);
            if (started)
            {
                OnWindupStarted?.Invoke();
            }

            return started;
        }

        public void Unbind()
        {
            sequence?.Cancel();
            sequence = null;
            clock = null;
            controller = null;
        }

        private void Update()
        {
            if (sequence == null || !IsRunning)
            {
                return;
            }

            sequence.Tick();
            if (sequence.State == CardEnemyTurnPresentationState.FailedBeforeImpact
                || sequence.State == CardEnemyTurnPresentationState.FailedAfterImpact)
            {
                OnFailed?.Invoke(sequence.State, sequence.ResolutionResult);
            }
            else if (sequence.State == CardEnemyTurnPresentationState.Completed)
            {
                // CompleteTurnOnce changes the turn phase before it marks the
                // sequence completed. Notify views after that terminal commit so
                // interaction predicates are not left with the prior running state.
                OnCompleted?.Invoke();
            }
        }

        private void OnDisable()
        {
            sequence?.Cancel();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private CardEnemyTurnPresentationSequence CreateSequence()
        {
            ICardPresentationClock activeClock =
                clock ?? new UnityCardPresentationClock();
            float windupSeconds = visualStyle == null
                ? 0.25f
                : visualStyle.IntentEmphasisSeconds;
            float totalSeconds = visualStyle == null
                ? CardEnemyTurnPresentationSequence.DefaultGateSeconds
                : visualStyle.EnemyActionPresentationSeconds;
            float gateSeconds = Mathf.Max(0f, totalSeconds - windupSeconds);
            return new CardEnemyTurnPresentationSequence(
                activeClock,
                gateSeconds,
                windupSeconds);
        }
    }
}
