using System;
using System.Collections.Generic;
using Game.Core.Runtime;

namespace Game.Battle
{
    /// <summary>
    /// Tracks actual live enemies and planned, not-yet-spawned reservations for
    /// one room encounter.
    /// </summary>
    public sealed class RoomBattleTracker : IDisposable, IBattleCompletionGate
    {
        private readonly List<(EnemyState State, Action Handler)> _subscriptions = new List<(EnemyState, Action)>();
        private readonly HashSet<EnemyState> _trackedEnemies = new HashSet<EnemyState>();
        private int _aliveCount;
        private int _plannedEnemyCount;
        private bool _fired;
        private bool _disposed;

        public RoomBattleTracker(IReadOnlyList<EnemyState> enemies)
            : this(enemies, 0)
        {
        }

        public RoomBattleTracker(IReadOnlyList<EnemyState> enemies, int plannedEnemyCount)
        {
            if (enemies == null || enemies.Count == 0)
            {
                throw new ArgumentException("A room battle needs at least one enemy.", nameof(enemies));
            }

            if (plannedEnemyCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(plannedEnemyCount));
            }

            _plannedEnemyCount = plannedEnemyCount;
            for (int i = 0; i < enemies.Count; i++)
            {
                Register(enemies[i]);
            }
        }

        public int AliveEnemyCount => _aliveCount;

        public int PlannedEnemyCount => _plannedEnemyCount;

        public bool IsComplete => !_disposed && _aliveCount == 0 && _plannedEnemyCount == 0;

        public bool AllDead => IsComplete;

        /// <summary>
        /// Raised after a tracked enemy dies but before the completion decision.
        /// </summary>
        public event Action OnEnemyDied;

        public event Action OnAllEnemiesDead;

        /// <summary>
        /// Adds one newly spawned enemy. Duplicate and dead states retain the
        /// legacy false result; null and disposed use the legacy exceptions.
        /// </summary>
        public bool Register(EnemyState enemy)
        {
            ThrowIfDisposed();

            if (enemy == null)
            {
                throw new ArgumentNullException(nameof(enemy));
            }

            if (enemy.IsDead || !_trackedEnemies.Add(enemy))
            {
                return false;
            }

            Subscribe(enemy);
            return true;
        }

        public bool CanRegisterBatch(IReadOnlyList<EnemyState> enemies)
        {
            ThrowIfDisposed();

            if (enemies == null || enemies.Count == 0)
            {
                return false;
            }

            var batch = new HashSet<EnemyState>();
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyState enemy = enemies[i];
                if (enemy == null || enemy.IsDead || _trackedEnemies.Contains(enemy) || !batch.Add(enemy))
                {
                    return false;
                }
            }

            return true;
        }

        public bool TryRegisterBatch(IReadOnlyList<EnemyState> enemies)
        {
            if (!CanRegisterBatch(enemies))
            {
                return false;
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                _trackedEnemies.Add(enemies[i]);
                Subscribe(enemies[i]);
            }

            return true;
        }

        public bool CanUnregisterBatch(IReadOnlyList<EnemyState> enemies)
        {
            ThrowIfDisposed();

            if (enemies == null || enemies.Count == 0)
            {
                return false;
            }

            var batch = new HashSet<EnemyState>();
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyState enemy = enemies[i];
                if (enemy == null || enemy.IsDead || !_trackedEnemies.Contains(enemy) || !batch.Add(enemy))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Removes a still-live batch for registration rollback. It intentionally
        /// does not publish completion because the encounter commit never occurred.
        /// </summary>
        public bool TryUnregisterBatch(IReadOnlyList<EnemyState> enemies)
        {
            if (!CanUnregisterBatch(enemies))
            {
                return false;
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                Unsubscribe(enemies[i]);
                _trackedEnemies.Remove(enemies[i]);
                _aliveCount--;
            }

            return true;
        }

        public void ReservePlannedEnemies(int count)
        {
            ThrowIfDisposed();

            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            if (_fired)
            {
                throw new InvalidOperationException("A completed room battle cannot be reopened.");
            }

            checked
            {
                _plannedEnemyCount += count;
            }
        }

        /// <summary>
        /// Consumes reservations only after the corresponding spawn batch has
        /// committed to both shared registries.
        /// </summary>
        public void ConsumePlannedEnemies(int count)
        {
            ThrowIfDisposed();

            if (count <= 0 || count > _plannedEnemyCount)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            _plannedEnemyCount -= count;
            TryFireCompletion();
        }

        public bool CancelPlannedEnemies()
        {
            ThrowIfDisposed();

            if (_plannedEnemyCount == 0)
            {
                return false;
            }

            _plannedEnemyCount = 0;
            TryFireCompletion();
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
            _aliveCount = 0;
            _plannedEnemyCount = 0;
        }

        private void HandleEnemyDied()
        {
            if (_disposed)
            {
                return;
            }

            _aliveCount--;
            OnEnemyDied?.Invoke();
            TryFireCompletion();
        }

        private void Subscribe(EnemyState enemy)
        {
            _aliveCount++;
            Action handler = HandleEnemyDied;
            enemy.OnDied += handler;
            _subscriptions.Add((enemy, handler));
        }

        private void Unsubscribe(EnemyState enemy)
        {
            for (int i = 0; i < _subscriptions.Count; i++)
            {
                if (!ReferenceEquals(_subscriptions[i].State, enemy))
                {
                    continue;
                }

                enemy.OnDied -= _subscriptions[i].Handler;
                _subscriptions.RemoveAt(i);
                return;
            }
        }

        private void TryFireCompletion()
        {
            if (!IsComplete || _fired)
            {
                return;
            }

            _fired = true;
            OnAllEnemiesDead?.Invoke();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(RoomBattleTracker));
            }
        }
    }
}
