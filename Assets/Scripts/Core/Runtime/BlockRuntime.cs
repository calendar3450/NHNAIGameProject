using System;
using Game.Core.Events;

namespace Game.Core.Runtime
{
    /// <summary>
    /// Tracks the remaining shared duration units for one combatant's block pool.
    /// Each new block gain refreshes the complete pool to the configured duration.
    /// </summary>
    public sealed class BlockRuntime : IDisposable
    {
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
        /// Advances one completed card-turn duration unit.
        /// </summary>
        public void AdvanceUnit()
        {
            ThrowIfDisposed();
            if (owner.Block == 0)
            {
                RemainingUnits = 0;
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
            }
            else if (args.Current > args.Previous)
            {
                RemainingUnits = DurationUnits;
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
