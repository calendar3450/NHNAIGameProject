using System;
using System.Collections.Generic;
using Game.Core.Runtime;

namespace Game.Battle
{
    /// <summary>
    /// 방 전투의 승리 감지 (순수 C#): 방에 배정된 모든 적이 사망하면 이벤트를 1회 발행한다.
    /// 생성 시점에 이미 전부 사망 상태면 이벤트는 발행하지 않고 AllDead만 true다 — 호출자가 직접 확인한다.
    /// </summary>
    public sealed class RoomBattleTracker : IDisposable
    {
        private readonly List<(EnemyState State, Action Handler)> _subscriptions = new List<(EnemyState, Action)>();
        private int _aliveCount;
        private bool _fired;
        private bool _disposed;

        public RoomBattleTracker(IReadOnlyList<EnemyState> enemies)
        {
            if (enemies == null || enemies.Count == 0)
            {
                throw new ArgumentException("추적할 적이 최소 한 명 필요합니다.", nameof(enemies));
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyState enemy = enemies[i];
                if (enemy.IsDead)
                {
                    continue;   // 이미 사망한 적은 생존 수에 포함하지 않는다
                }

                _aliveCount++;
                Action handler = HandleEnemyDied;
                enemy.OnDied += handler;
                _subscriptions.Add((enemy, handler));
            }
        }

        public bool AllDead => _aliveCount == 0;

        /// <summary>마지막 생존 적이 사망하는 순간 정확히 1회 발행된다.</summary>
        public event Action OnAllEnemiesDead;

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
        }

        private void HandleEnemyDied()
        {
            if (_disposed)
            {
                return;
            }

            _aliveCount--;
            if (_aliveCount == 0 && !_fired)
            {
                _fired = true;
                OnAllEnemiesDead?.Invoke();
            }
        }
    }
}
