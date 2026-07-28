using System;

namespace Game.Cards.Presentation
{
    /// <summary>
    /// Coordinates one enemy impact and the presentation gate that follows it.
    /// Combat resolution and turn completion are each invoked at most once.
    /// </summary>
    public sealed class CardEnemyTurnPresentationSequence
    {
        public const float DefaultGateSeconds = 1f;

        private readonly ICardPresentationClock _clock;
        private readonly float _gateSeconds;
        private readonly float _windupSeconds;
        private Func<CardTurnResult> _resolveImpact;
        private Action<EnemyActionResult> _presentImpact;
        private Func<CardTurnResult> _completeTurn;
        private float _elapsedGateSeconds;
        private float _elapsedWindupSeconds;

        public CardEnemyTurnPresentationSequence(
            ICardPresentationClock clock,
            float gateSeconds = DefaultGateSeconds,
            float windupSeconds = 0f)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            if (float.IsNaN(gateSeconds)
                || float.IsInfinity(gateSeconds)
                || gateSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(gateSeconds));
            }
            if (float.IsNaN(windupSeconds)
                || float.IsInfinity(windupSeconds)
                || windupSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(windupSeconds));
            }

            _gateSeconds = gateSeconds;
            _windupSeconds = windupSeconds;
            State = CardEnemyTurnPresentationState.NotStarted;
        }

        public CardEnemyTurnPresentationState State { get; private set; }
        public CardTurnResult ResolutionResult { get; private set; }
        public CardTurnResult CompletionResult { get; private set; }
        public Exception FailureException { get; private set; }
        public Exception VisualException { get; private set; }
        public float ElapsedGateSeconds => _elapsedGateSeconds;
        public bool IsTerminal =>
            State == CardEnemyTurnPresentationState.Completed
            || State == CardEnemyTurnPresentationState.FailedBeforeImpact
            || State == CardEnemyTurnPresentationState.FailedAfterImpact
            || State == CardEnemyTurnPresentationState.Cancelled;

        /// <summary>
        /// Arms the sequence once. Duplicate input is ignored without replacing the
        /// original callbacks.
        /// </summary>
        public bool TryStart(
            Func<CardTurnResult> resolveImpact,
            Action<EnemyActionResult> presentImpact,
            Func<CardTurnResult> completeTurn)
        {
            if (State != CardEnemyTurnPresentationState.NotStarted)
            {
                return false;
            }

            _resolveImpact = resolveImpact
                ?? throw new ArgumentNullException(nameof(resolveImpact));
            _presentImpact = presentImpact;
            _completeTurn = completeTurn
                ?? throw new ArgumentNullException(nameof(completeTurn));
            State = CardEnemyTurnPresentationState.Windup;
            return true;
        }

        /// <summary>
        /// Advances the sequence by the injected clock. The first tick owns impact;
        /// later ticks own only the one-second post-impact gate.
        /// </summary>
        public void Tick()
        {
            if (State == CardEnemyTurnPresentationState.Windup)
            {
                float windupDeltaTime = _clock.DeltaTime;
                if (!IsValidDeltaTime(windupDeltaTime))
                {
                    FailBeforeImpact(
                        new InvalidOperationException(
                            "Presentation clock returned an invalid delta time."));
                    return;
                }

                _elapsedWindupSeconds = Math.Min(
                    _windupSeconds,
                    _elapsedWindupSeconds + windupDeltaTime);
                if (_elapsedWindupSeconds >= _windupSeconds)
                {
                    ResolveImpactOnce();
                }
                return;
            }

            if (State != CardEnemyTurnPresentationState.WaitingForGate)
            {
                return;
            }

            float deltaTime = _clock.DeltaTime;
            if (!IsValidDeltaTime(deltaTime))
            {
                FailAfterImpact(
                    new InvalidOperationException(
                        "Presentation clock returned an invalid delta time."));
                return;
            }

            _elapsedGateSeconds = Math.Min(
                _gateSeconds,
                _elapsedGateSeconds + deltaTime);
            if (_elapsedGateSeconds >= _gateSeconds)
            {
                CompleteTurnOnce();
            }
        }

        /// <summary>
        /// Stops future callbacks during disable, destroy, or session rollback.
        /// Already resolved combat state is intentionally not reverted.
        /// </summary>
        public void Cancel()
        {
            if (IsTerminal)
            {
                return;
            }

            State = CardEnemyTurnPresentationState.Cancelled;
            ClearCallbacks();
        }

        private void ResolveImpactOnce()
        {
            try
            {
                ResolutionResult = _resolveImpact();
                if (ResolutionResult == null)
                {
                    throw new InvalidOperationException(
                        "Enemy impact resolver returned no result.");
                }

                if (!ResolutionResult.Succeeded)
                {
                    State = CardEnemyTurnPresentationState.FailedBeforeImpact;
                    ClearCallbacks();
                    return;
                }
            }
            catch (Exception exception)
            {
                FailureException = exception;
                State = CardEnemyTurnPresentationState.FailedBeforeImpact;
                ClearCallbacks();
                return;
            }

            // Visual failures happen after committed combat resolution. Record them,
            // then continue the gate without replaying or rolling back the action.
            try
            {
                _presentImpact?.Invoke(ResolutionResult.EnemyActionResult);
            }
            catch (Exception exception)
            {
                VisualException = exception;
            }

            State = CardEnemyTurnPresentationState.WaitingForGate;
            if (_gateSeconds == 0f)
            {
                CompleteTurnOnce();
            }
        }

        private void CompleteTurnOnce()
        {
            try
            {
                CompletionResult = _completeTurn();
                if (CompletionResult == null)
                {
                    throw new InvalidOperationException(
                        "Enemy turn completion returned no result.");
                }

                if (!CompletionResult.Succeeded)
                {
                    State = CardEnemyTurnPresentationState.FailedAfterImpact;
                    ClearCallbacks();
                    return;
                }

                State = CardEnemyTurnPresentationState.Completed;
                ClearCallbacks();
            }
            catch (Exception exception)
            {
                FailAfterImpact(exception);
            }
        }

        private void FailAfterImpact(Exception exception)
        {
            FailureException = exception;
            State = CardEnemyTurnPresentationState.FailedAfterImpact;
            ClearCallbacks();
        }

        private void FailBeforeImpact(Exception exception)
        {
            FailureException = exception;
            State = CardEnemyTurnPresentationState.FailedBeforeImpact;
            ClearCallbacks();
        }

        private static bool IsValidDeltaTime(float deltaTime)
        {
            return !float.IsNaN(deltaTime)
                && !float.IsInfinity(deltaTime)
                && deltaTime >= 0f;
        }

        private void ClearCallbacks()
        {
            _resolveImpact = null;
            _presentImpact = null;
            _completeTurn = null;
        }
    }
}
