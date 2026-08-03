using System;
using Game.Core.Events;

namespace Game.Core.Runtime
{
    internal readonly struct BlockRuntimeSnapshot
    {
        public BlockRuntimeSnapshot(int remainingUnits, float unitProgressSeconds)
        {
            RemainingUnits = remainingUnits;
            UnitProgressSeconds = unitProgressSeconds;
        }

        public int RemainingUnits { get; }
        public float UnitProgressSeconds { get; }
    }

    public readonly struct BlockGrantResult
    {
        public BlockGrantResult(
            int requestedAmount,
            int appliedAmount,
            int previousAmount,
            int currentAmount,
            int previousLifetimeUnits,
            int currentLifetimeUnits,
            bool lifetimeRefreshed,
            float previousProgressSeconds,
            float currentProgressSeconds)
        {
            RequestedAmount = requestedAmount;
            AppliedAmount = appliedAmount;
            PreviousAmount = previousAmount;
            CurrentAmount = currentAmount;
            PreviousLifetimeUnits = previousLifetimeUnits;
            CurrentLifetimeUnits = currentLifetimeUnits;
            LifetimeRefreshed = lifetimeRefreshed;
            PreviousProgressSeconds = previousProgressSeconds;
            CurrentProgressSeconds = currentProgressSeconds;
        }

        public int RequestedAmount { get; }

        public int AppliedAmount { get; }

        public int PreviousAmount { get; }

        public int CurrentAmount { get; }

        public int PreviousLifetimeUnits { get; }

        public int CurrentLifetimeUnits { get; }

        public bool LifetimeRefreshed { get; }

        public float PreviousProgressSeconds { get; }

        public float CurrentProgressSeconds { get; }
    }

    /// <summary>
    /// Tracks the remaining shared duration units for one combatant's block pool.
    /// Positive Block gain resets partial progress while preserving any longer
    /// remaining lifetime, with one unit as the minimum.
    /// </summary>
    public sealed class BlockRuntime : IDisposable
    {
        private const double UnitBoundaryToleranceFactor = 0.000001d;

        private readonly CombatantState owner;
        private bool isApplyingGrant;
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
        /// Raised once for every valid positive grant request that changes the
        /// amount or refreshes the shared lifetime. Amount-only listeners keep
        /// using <see cref="CombatantState.OnBlockChanged"/>.
        /// </summary>
        public event Action<BlockGrantResult> OnGranted;

        internal BlockRuntimeSnapshot CaptureSnapshot()
        {
            ThrowIfDisposed();
            return new BlockRuntimeSnapshot(RemainingUnits, UnitProgressSeconds);
        }

        internal void ApplySnapshotSilently(BlockRuntimeSnapshot snapshot)
        {
            ThrowIfDisposed();
            RemainingUnits = snapshot.RemainingUnits;
            UnitProgressSeconds = snapshot.UnitProgressSeconds;
        }

        internal void PublishCommittedGrant(
            BlockGrantResult result,
            System.Collections.Generic.List<Exception> errors)
        {
            if (OnGranted == null)
            {
                return;
            }

            foreach (Action<BlockGrantResult> observer in
                     OnGranted.GetInvocationList())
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

        /// <summary>
        /// Atomically adds Block and applies the effect's declared shared lifetime.
        /// A same or longer declaration refreshes partial progress; a shorter one
        /// adds only the amount. A cap limits only the gained amount and never
        /// reduces existing Block.
        /// </summary>
        public BlockGrantResult Grant(
            int amount,
            int declaredLifetimeUnits,
            int? cap = null)
        {
            ThrowIfDisposed();
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount));
            }

            if (declaredLifetimeUnits < 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(declaredLifetimeUnits));
            }

            if (cap.HasValue && cap.Value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(cap));
            }

            int previousAmount = owner.Block;
            int previousLifetimeUnits = RemainingUnits;
            float previousProgressSeconds = UnitProgressSeconds;

            if (amount == 0 || owner.IsDead)
            {
                return CreateGrantResult(
                    amount,
                    0,
                    previousAmount,
                    previousLifetimeUnits,
                    false,
                    previousProgressSeconds);
            }

            long requestedTotal = (long)previousAmount + amount;
            if (!cap.HasValue && requestedTotal > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(amount),
                    amount,
                    "Block total cannot exceed Int32.MaxValue.");
            }

            long available = cap.HasValue
                ? Math.Max(0L, (long)cap.Value - previousAmount)
                : int.MaxValue - (long)previousAmount;
            int appliedAmount = (int)Math.Min(amount, available);
            bool hasBlockAfterGrant = previousAmount > 0 || appliedAmount > 0;
            bool lifetimeRefreshed = hasBlockAfterGrant
                && declaredLifetimeUnits >= previousLifetimeUnits;

            if (lifetimeRefreshed)
            {
                RemainingUnits = Math.Max(
                    previousLifetimeUnits,
                    declaredLifetimeUnits);
                UnitProgressSeconds = 0f;
            }

            try
            {
                if (appliedAmount > 0)
                {
                    isApplyingGrant = true;
                    owner.GainBlock(appliedAmount);
                }
            }
            catch
            {
                RemainingUnits = previousLifetimeUnits;
                UnitProgressSeconds = previousProgressSeconds;
                throw;
            }
            finally
            {
                isApplyingGrant = false;
            }

            BlockGrantResult result = CreateGrantResult(
                amount,
                appliedAmount,
                previousAmount,
                previousLifetimeUnits,
                lifetimeRefreshed,
                previousProgressSeconds);
            if (appliedAmount > 0 || lifetimeRefreshed)
            {
                OnGranted?.Invoke(result);
            }

            return result;
        }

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
            else if (!isApplyingGrant && args.Current > args.Previous)
            {
                RemainingUnits = Math.Max(RemainingUnits, 1);
                UnitProgressSeconds = 0f;
            }
        }

        private BlockGrantResult CreateGrantResult(
            int requestedAmount,
            int appliedAmount,
            int previousAmount,
            int previousLifetimeUnits,
            bool lifetimeRefreshed,
            float previousProgressSeconds)
        {
            return new BlockGrantResult(
                requestedAmount,
                appliedAmount,
                previousAmount,
                owner.Block,
                previousLifetimeUnits,
                RemainingUnits,
                lifetimeRefreshed,
                previousProgressSeconds,
                UnitProgressSeconds);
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
