using System;

namespace Game.Battle
{
    public enum RoomReinforcementState
    {
        Planned,
        Eligible,
        PendingMode,
        PendingPlacement,
        Spawning,
        Rearming,
        Exhausted,
        Cancelled
    }

    public enum ReinforcementSpawnOutcome
    {
        Committed,
        PlacementUnavailable,
        FatalFailure
    }

    /// <summary>
    /// Pure encounter-scoped reinforcement lifecycle. The owner supplies death,
    /// mode, placement retry, and spawn commit inputs explicitly.
    /// </summary>
    public sealed class RoomReinforcementStateMachine
    {
        private readonly int _plannedWaveCount;
        private readonly int _eligibilityLiveThreshold;
        private int _committedWaveCount;
        private bool _requiresPlacementRetry;

        public RoomReinforcementStateMachine(int plannedWaveCount, int eligibilityLiveThreshold)
        {
            if (plannedWaveCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(plannedWaveCount));
            }

            if (eligibilityLiveThreshold < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(eligibilityLiveThreshold));
            }

            _plannedWaveCount = plannedWaveCount;
            _eligibilityLiveThreshold = eligibilityLiveThreshold;
            State = plannedWaveCount == 0
                ? RoomReinforcementState.Exhausted
                : RoomReinforcementState.Planned;
        }

        public RoomReinforcementState State { get; private set; }

        public int PlannedWaveCount => _plannedWaveCount;

        public int CommittedWaveCount => _committedWaveCount;

        public int PendingWaveCount => State == RoomReinforcementState.Cancelled
            ? 0
            : _plannedWaveCount - _committedWaveCount;

        public bool HasPendingReservation => PendingWaveCount > 0;

        public bool HandleEnemyDeath(int currentLiveEnemyCount, bool isActionMode)
        {
            if (currentLiveEnemyCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(currentLiveEnemyCount));
            }

            if (currentLiveEnemyCount > _eligibilityLiveThreshold ||
                (State != RoomReinforcementState.Planned && State != RoomReinforcementState.Rearming))
            {
                return false;
            }

            State = RoomReinforcementState.Eligible;
            State = isActionMode
                ? RoomReinforcementState.PendingPlacement
                : RoomReinforcementState.PendingMode;
            _requiresPlacementRetry = false;
            return true;
        }

        public bool HandleActionModeResumed()
        {
            if (State != RoomReinforcementState.PendingMode)
            {
                return false;
            }

            State = RoomReinforcementState.PendingPlacement;
            _requiresPlacementRetry = false;
            return true;
        }

        public bool BeginSpawnAttempt()
        {
            if (State != RoomReinforcementState.PendingPlacement || _requiresPlacementRetry)
            {
                return false;
            }

            State = RoomReinforcementState.Spawning;
            return true;
        }

        public bool RetryPlacement()
        {
            if (State != RoomReinforcementState.PendingPlacement || !_requiresPlacementRetry)
            {
                return false;
            }

            State = RoomReinforcementState.Spawning;
            _requiresPlacementRetry = false;
            return true;
        }

        /// <summary>
        /// Committed must be reported only after materialization and both shared
        /// registrations have succeeded. Until then the reservation is retained.
        /// </summary>
        public void CompleteSpawnAttempt(ReinforcementSpawnOutcome outcome)
        {
            if (State != RoomReinforcementState.Spawning)
            {
                throw new InvalidOperationException("No reinforcement spawn attempt is active.");
            }

            switch (outcome)
            {
                case ReinforcementSpawnOutcome.Committed:
                    _committedWaveCount++;
                    State = _committedWaveCount >= _plannedWaveCount
                        ? RoomReinforcementState.Exhausted
                        : RoomReinforcementState.Rearming;
                    _requiresPlacementRetry = false;
                    break;

                case ReinforcementSpawnOutcome.PlacementUnavailable:
                    State = RoomReinforcementState.PendingPlacement;
                    _requiresPlacementRetry = true;
                    break;

                case ReinforcementSpawnOutcome.FatalFailure:
                    State = RoomReinforcementState.Cancelled;
                    _requiresPlacementRetry = false;
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null);
            }
        }

        public bool Cancel()
        {
            if (State == RoomReinforcementState.Cancelled)
            {
                return false;
            }

            State = RoomReinforcementState.Cancelled;
            _requiresPlacementRetry = false;
            return true;
        }
    }
}
