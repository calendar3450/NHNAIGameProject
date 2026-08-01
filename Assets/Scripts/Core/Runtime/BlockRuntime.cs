using System;
using Game.Core.Events;

namespace Game.Core.Runtime
{
    /// <summary>
    /// Tracks the remaining shared duration units for one combatant's block pool.
    /// Positive Block gain resets partial progress while preserving any longer
    /// remaining lifetime, with one unit as the minimum.
    /// </summary>
    public sealed class BlockRuntime : IDisposable
    {
        private const double UnitBoundaryToleranceFactor = 0.000001d;

        private readonly CombatantState owner;
        private bool isDisposed;

        public BlockRuntime(CombatantState owner, int durationUnits)
        {
            this.owner = owner ?? throw new ArgumentNullException(nameof(owner));
            if (durationUnits < 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(durationUnits),
                    durationUnits,
                    "Block duration must be at least one unit.");
            }

            DurationUnits = durationUnits;
            RemainingUnits = owner.Block > 0 ? durationUnits : 0;
            owner.OnBlockChanged += HandleBlockChanged;
        }

        public CombatantState Owner => owner;

        public int CurrentAmount => owner.Block;

        public int DurationUnits { get; }

        public int RemainingUnits { get; private set; }

        /// <summary>
        /// Action-mode seconds accumulated toward the next shared duration unit.
        /// </summary>
        public float UnitProgressSeconds { get; private set; }

        /// <summary>
        /// Advances one completed card-turn duration unit.
        /// Partial action-mode progress is preserved across the mode boundary.
        /// </summary>
        public void AdvanceUnit()
        {
            ThrowIfDisposed();
            if (owner.Block == 0)
            {
                RemainingUnits = 0;
                UnitProgressSeconds = 0f;
                return;
            }

            if (RemainingUnits > 0)
            {
                RemainingUnits--;
            }

            if (RemainingUnits == 0)
            {
                owner.ClearBlock();
            }
        }

        /// <summary>
        /// Advances the shared block lifetime by injected action-mode time.
        /// Completed units are consumed in one calculation so large deltas stay O(1).
        /// </summary>
        public void AdvanceActionTime(
            float deltaSeconds,
            StatusTimingConfig timingConfig)
        {
            ThrowIfDisposed();
            if (timingConfig == null)
            {
                throw new ArgumentNullException(nameof(timingConfig));
            }

            if (float.IsNaN(deltaSeconds)
                || float.IsInfinity(deltaSeconds)
                || deltaSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(deltaSeconds),
                    deltaSeconds,
                    "Block time delta must be finite and non-negative.");
            }

            // Zero is an explicit no-op and must not normalize stored progress.
            if (deltaSeconds == 0f)
            {
                return;
            }

            if (owner.Block == 0 || RemainingUnits == 0)
            {
                RemainingUnits = 0;
                UnitProgressSeconds = 0f;
                return;
            }

            double unitSeconds = timingConfig.ActionSecondsPerUnit;
            double accumulatedSeconds =
                UnitProgressSeconds + (double)deltaSeconds;
            double completedUnits = Math.Floor(accumulatedSeconds / unitSeconds);
            double unitProgressSeconds =
                accumulatedSeconds - (completedUnits * unitSeconds);

            // Repeated float ticks can land just below a mathematical boundary.
            // Snap within a unit-relative tolerance and keep progress in [0, unit).
            double boundaryTolerance =
                unitSeconds * UnitBoundaryToleranceFactor;
            if (unitSeconds - unitProgressSeconds <= boundaryTolerance)
            {
                completedUnits++;
                unitProgressSeconds = 0d;
            }

            if (completedUnits >= RemainingUnits)
            {
                // ClearBlock publishes the single expiry event; its subscription also
                // resets both duration fields before this method returns.
                owner.ClearBlock();
                return;
            }

            RemainingUnits -= (int)completedUnits;
            UnitProgressSeconds = (float)unitProgressSeconds;
        }

        /// <summary>남은 Block 수명을 늘리되 지정한 상한을 넘지 않는다.</summary>
        public void ExtendLifetime(int units, int maximumUnits)
        {
            ThrowIfDisposed();
            if (units < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(units));
            }

            if (maximumUnits < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumUnits));
            }

            if (owner.Block == 0 || units == 0)
            {
                return;
            }

            RemainingUnits = (int)Math.Min(
                (long)RemainingUnits + units,
                maximumUnits);
        }

        /// <summary>카드 효과로 현재 Block 풀 전체를 소비한다.</summary>
        public void ConsumeAll()
        {
            ThrowIfDisposed();
            owner.ClearBlock(BlockChangeReason.Consumed);
        }

        public void Dispose()
        {
            if (isDisposed)
            {
                return;
            }

            owner.OnBlockChanged -= HandleBlockChanged;
            isDisposed = true;
        }

        private void HandleBlockChanged(BlockChangedEventArgs args)
        {
            if (args.Current == 0)
            {
                RemainingUnits = 0;
                UnitProgressSeconds = 0f;
            }
            else if (args.Current > args.Previous)
            {
                RemainingUnits = Math.Max(RemainingUnits, 1);
                UnitProgressSeconds = 0f;
            }
        }

        private void ThrowIfDisposed()
        {
            if (isDisposed)
            {
                throw new ObjectDisposedException(nameof(BlockRuntime));
            }
        }
    }
}
