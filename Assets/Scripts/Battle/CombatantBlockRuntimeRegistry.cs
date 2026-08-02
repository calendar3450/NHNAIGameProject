using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;

namespace Game.Battle
{
    /// <summary>
    /// Owns one shared Block runtime per combatant for the lifetime of a battle.
    /// Card sessions borrow these runtimes and never dispose them.
    /// </summary>
    public sealed class CombatantBlockRuntimeRegistry : IDisposable
    {
        private readonly BattleContext _context;
        private readonly Dictionary<CombatantState, BlockRuntime> _runtimes =
            new Dictionary<CombatantState, BlockRuntime>();
        private bool _isDisposed;

        public CombatantBlockRuntimeRegistry(BattleContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));

            // Action time advances for the whole battle, including combatants that
            // have not entered card mode yet. Seed every owner so pre-existing or
            // action-granted Block cannot escape its shared lifetime timer.
            GetOrCreate(_context.PlayerState);
            for (int index = 0; index < _context.EnemyStates.Count; index++)
            {
                GetOrCreate(_context.EnemyStates[index]);
            }
        }

        public BattleContext Context => _context;

        public int Count => _runtimes.Count;

        public bool IsDisposed => _isDisposed;

        public BlockRuntime GetOrCreate(CombatantState owner)
        {
            ThrowIfDisposed();
            if (owner == null)
            {
                throw new ArgumentNullException(nameof(owner));
            }

            if (!BelongsToBattle(owner))
            {
                throw new ArgumentException(
                    "The Block owner does not belong to this battle.",
                    nameof(owner));
            }

            if (_runtimes.TryGetValue(owner, out BlockRuntime runtime))
            {
                return runtime;
            }

            runtime = new BlockRuntime(
                owner,
                CardTurnController.DefaultPlayerBlockDurationTurns);
            _runtimes.Add(owner, runtime);
            return runtime;
        }

        public bool TryGet(
            CombatantState owner,
            out BlockRuntime runtime)
        {
            ThrowIfDisposed();
            if (owner == null)
            {
                runtime = null;
                return false;
            }

            return _runtimes.TryGetValue(owner, out runtime);
        }

        public void AdvanceActionTime(
            float deltaSeconds,
            StatusTimingConfig timingConfig)
        {
            ThrowIfDisposed();
            foreach (BlockRuntime runtime in _runtimes.Values)
            {
                runtime.AdvanceActionTime(deltaSeconds, timingConfig);
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            foreach (BlockRuntime runtime in _runtimes.Values)
            {
                runtime.Dispose();
            }

            _runtimes.Clear();
            _isDisposed = true;
        }

        private bool BelongsToBattle(CombatantState owner)
        {
            if (ReferenceEquals(owner, _context.PlayerState))
            {
                return true;
            }

            for (int index = 0; index < _context.EnemyStates.Count; index++)
            {
                if (ReferenceEquals(owner, _context.EnemyStates[index]))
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
                throw new ObjectDisposedException(
                    nameof(CombatantBlockRuntimeRegistry));
            }
        }
    }
}
