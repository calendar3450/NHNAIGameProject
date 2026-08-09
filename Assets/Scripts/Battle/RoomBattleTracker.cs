using System;
using System.Collections.Generic;
using Game.Core.Runtime;
using Game.GameFlow;

namespace Game.Battle
{
    /// <summary>
    /// Tracks actual live enemies and planned, not-yet-spawned reservations for
    /// one room encounter.
    /// </summary>
    public sealed class RoomBattleTracker : IDisposable, IBattleCompletionGate
    {
        private readonly Dictionary<EnemyState, TrackedEnemy> _trackedEnemies =
            new Dictionary<EnemyState, TrackedEnemy>();
        private readonly RunEnemyScoreClass _defaultScoreClass;
        private int _aliveCount;
        private int _plannedEnemyCount;
        private bool _fired;
        private bool _disposed;

        public RoomBattleTracker(IReadOnlyList<EnemyState> enemies)
            : this(enemies, 0)
        {
        }

        public RoomBattleTracker(IReadOnlyList<EnemyState> enemies, int plannedEnemyCount)
            : this(enemies, plannedEnemyCount, RunEnemyScoreClass.Normal)
        {
        }

        public RoomBattleTracker(
            IReadOnlyList<EnemyState> enemies,
            int plannedEnemyCount,
            RunEnemyScoreClass scoreClass)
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
            _defaultScoreClass = scoreClass;
            for (int i = 0; i < enemies.Count; i++)
            {
                Register(enemies[i], scoreClass);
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

        public event Action<EnemyState, RunEnemyScoreClass> OnClassifiedEnemyDied;

        public event Action OnAllEnemiesDead;

        /// <summary>
        /// Adds one newly spawned enemy. Duplicate and dead states retain the
        /// legacy false result; null and disposed use the legacy exceptions.
        /// </summary>
        public bool Register(EnemyState enemy)
        {
            return Register(enemy, _defaultScoreClass);
        }

        public bool Register(EnemyState enemy, RunEnemyScoreClass scoreClass)
        {
            ThrowIfDisposed();

            if (enemy == null)
            {
                throw new ArgumentNullException(nameof(enemy));
            }

            if (enemy.IsDead || _trackedEnemies.ContainsKey(enemy))
            {
                return false;
            }

            Subscribe(enemy, scoreClass);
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
                if (enemy == null || enemy.IsDead || _trackedEnemies.ContainsKey(enemy) || !batch.Add(enemy))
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
                Subscribe(enemies[i], _defaultScoreClass);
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
                if (enemy == null || enemy.IsDead || !_trackedEnemies.ContainsKey(enemy) || !batch.Add(enemy))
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

        /// <summary>
        /// Publishes score identities for enemies whose health already reached zero while
        /// their deferred death notification is still pending. Terminal defeat cleanup uses
        /// this boundary without advancing reinforcement or room-completion state.
        /// </summary>
        public int FlushDefeatedEnemiesForTerminalResult()
        {
            ThrowIfDisposed();

            var defeatedEnemies = new List<EnemyState>();
            foreach (EnemyState enemy in _trackedEnemies.Keys)
            {
                if (enemy.CurrentHealth <= 0)
                {
                    defeatedEnemies.Add(enemy);
                }
            }

            for (int index = 0; index < defeatedEnemies.Count; index++)
            {
                EnemyState enemy = defeatedEnemies[index];
                if (!_trackedEnemies.TryGetValue(enemy, out TrackedEnemy tracked))
                {
                    continue;
                }

                enemy.OnDied -= tracked.Handler;
                _trackedEnemies.Remove(enemy);
                _aliveCount--;
                OnClassifiedEnemyDied?.Invoke(enemy, tracked.ScoreClass);
            }

            return defeatedEnemies.Count;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            foreach (KeyValuePair<EnemyState, TrackedEnemy> pair in _trackedEnemies)
            {
                pair.Key.OnDied -= pair.Value.Handler;
            }

            _trackedEnemies.Clear();
            _aliveCount = 0;
            _plannedEnemyCount = 0;
        }

        private void HandleEnemyDied(EnemyState enemy)
        {
            if (_disposed)
            {
                return;
            }

            if (!_trackedEnemies.TryGetValue(enemy, out TrackedEnemy tracked))
            {
                return;
            }

            enemy.OnDied -= tracked.Handler;
            _trackedEnemies.Remove(enemy);
            _aliveCount--;
            OnClassifiedEnemyDied?.Invoke(enemy, tracked.ScoreClass);
            OnEnemyDied?.Invoke();
            TryFireCompletion();
        }

        private void Subscribe(EnemyState enemy, RunEnemyScoreClass scoreClass)
        {
            _aliveCount++;
            Action handler = () => HandleEnemyDied(enemy);
            enemy.OnDied += handler;
            _trackedEnemies.Add(enemy, new TrackedEnemy(handler, scoreClass));
        }

        private void Unsubscribe(EnemyState enemy)
        {
            if (_trackedEnemies.TryGetValue(enemy, out TrackedEnemy tracked))
            {
                enemy.OnDied -= tracked.Handler;
                _trackedEnemies.Remove(enemy);
            }
        }

        private readonly struct TrackedEnemy
        {
            public TrackedEnemy(Action handler, RunEnemyScoreClass scoreClass)
            {
                Handler = handler;
                ScoreClass = scoreClass;
            }

            public Action Handler { get; }
            public RunEnemyScoreClass ScoreClass { get; }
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
