using System;
using System.Collections.Generic;
using Game.Core.Runtime;

namespace Game.Battle
{
    /// <summary>
    /// Tracks the live enemies in one room. Reinforcements can join the same
    /// tracker while the battle is active, so completion cannot occur before
    /// every planned wave has been defeated.
    /// </summary>
    public sealed class RoomBattleTracker : IDisposable
    {
        private readonly List<(EnemyState State, Action Handler)> _subscriptions = new List<(EnemyState, Action)>();
        private readonly HashSet<EnemyState> _trackedEnemies = new HashSet<EnemyState>();
        private int _aliveCount;
        private bool _fired;
        private bool _disposed;

        public RoomBattleTracker(IReadOnlyList<EnemyState> enemies)
        {
            if (enemies == null || enemies.Count == 0)
            {
                throw new ArgumentException("A room battle needs at least one enemy.", nameof(enemies));
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                Register(enemies[i]);
            }
        }

        public bool AllDead => _aliveCount == 0;

        /// <summary>
        /// Raised after a tracked enemy dies but before the all-dead decision.
        /// A subscriber may register a planned reinforcement from this callback.
        /// </summary>
        public event Action OnEnemyDied;

        public event Action OnAllEnemiesDead;

        /// <summary>
        /// Adds a newly spawned enemy to the active room. Duplicate states are
        /// ignored so repeated spawn callbacks cannot delay completion.
        /// </summary>
        public bool Register(EnemyState enemy)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(RoomBattleTracker));
            }

            if (enemy == null)
            {
                throw new ArgumentNullException(nameof(enemy));
            }

            if (enemy.IsDead || !_trackedEnemies.Add(enemy))
            {
                return false;
            }

            _aliveCount++;
            Action handler = HandleEnemyDied;
            enemy.OnDied += handler;
            _subscriptions.Add((enemy, handler));
            return true;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            for (int i = 0; i < _subscriptions.Count; i++)
            {
                _subscriptions[i].State.OnDied -= _subscriptions[i].Handler;
            }

            _subscriptions.Clear();
            _trackedEnemies.Clear();
        }

        private void HandleEnemyDied()
        {
            if (_disposed)
            {
                return;
            }

            _aliveCount--;
            OnEnemyDied?.Invoke();
            if (_aliveCount == 0 && !_fired)
            {
                _fired = true;
                OnAllEnemiesDead?.Invoke();
            }
        }
    }
}
