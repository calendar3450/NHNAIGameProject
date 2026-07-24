using System;
using Game.ActionMode;
using Game.Battle;
using Game.Core.Runtime;
using Game.Infrastructure.Pooling;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// M2 최소 적 (ACT-005/007): 고정 포탑형, 플레이어를 향해 조준탄을 발사한다.
    /// 발사 타이밍 판단은 BurstFireSchedule(순수 C#)이 담당한다.
    /// 행동은 ActionList[0] 고정 — 선택 로직과 패턴 다양화는 M8(EnemyPatternController)에서.
    /// </summary>
    public sealed class EnemyController : MonoBehaviour
    {
        [SerializeField] private EnemyData _data;

        [Tooltip("탄환 발사 위치. 비우면 자기 위치 사용")]
        [SerializeField] private Transform _firePoint;

        [Min(0.1f)]
        [SerializeField] private float _projectileLifetimeSeconds = 5f;

        private EnemySimulationClock _simulationClock;
        private Transform _playerTransform;
        private ProjectilePool _projectilePool;
        private IProjectileHitSink _hitSink;
        private EnemyActionData _currentAction;

        public EnemyData Data => _data;

        public EnemyState State { get; private set; }

        public bool IsSimulationSuppressed =>
            _simulationClock != null && _simulationClock.IsSuppressed;

        public int SimulationSuppressionCount =>
            _simulationClock != null ? _simulationClock.SuppressionCount : 0;

        /// <summary>ActionBattleController가 전투 시작 시 호출한다.</summary>
        public void Initialize(
            EnemyState state,
            Transform playerTransform,
            ProjectilePool projectilePool,
            IProjectileHitSink hitSink)
        {
            State = state;
            _playerTransform = playerTransform;
            _projectilePool = projectilePool;
            _hitSink = hitSink;

            if (_data == null || _data.ActionList == null || _data.ActionList.Length == 0)
            {
                Debug.LogError($"[EnemyController] {name} EnemyData 또는 ActionList 미설정", this);
                enabled = false;
                return;
            }

            _currentAction = _data.ActionList[0];
            State.CurrentActionId = _currentAction.Id;
            BulletPatternData pattern = _currentAction.BulletPattern;
            float actionInterval = pattern != null ? pattern.ActionIntervalSeconds : 2f;
            float intraShotInterval = pattern != null ? pattern.IntraShotIntervalSeconds : 0.15f;
            _simulationClock = new EnemySimulationClock(
                new BurstFireSchedule(
                    actionInterval,
                    _currentAction.HitCount,
                    intraShotInterval));

            State.OnDied += HandleDied;
        }

        private void OnDestroy()
        {
            if (State != null)
            {
                State.OnDied -= HandleDied;
            }
        }

        private void Update()
        {
            if (State == null
                || State.IsDead
                || _simulationClock == null
                || _playerTransform == null
                || IsTerminalSimulationLatched())
            {
                return;
            }

            int shots = _simulationClock.Tick(Time.deltaTime);
            for (int i = 0; i < shots; i++)
            {
                FireAtPlayer();
            }
        }

        private void FireAtPlayer()
        {
            if (_projectilePool == null)
            {
                return;
            }

            Projectile projectile = _projectilePool.Get();
            if (projectile == null)
            {
                return;
            }

            Vector2 origin = _firePoint != null ? (Vector2)_firePoint.position : (Vector2)transform.position;
            Vector2 direction = AimMath.GetAimDirection(origin, _playerTransform.position);
            float speed = _currentAction.BulletPattern != null ? _currentAction.BulletPattern.ProjectileSpeed : 6f;

            projectile.Launch(
                new ProjectileLaunchData(
                    origin, direction, speed, _currentAction.DamagePerHit,
                    ProjectileTeam.Enemy, State.EnemyId, _projectileLifetimeSeconds),
                _projectilePool, _hitSink);
        }

        /// <summary>
        /// Pauses this enemy without disabling its component or resetting its
        /// schedule. Disposing the returned lease is idempotent.
        /// </summary>
        public IDisposable AcquireSimulationSuppression()
        {
            if (_simulationClock == null)
            {
                throw new InvalidOperationException(
                    "EnemyController must be initialized before simulation can be suppressed.");
            }

            return _simulationClock.AcquireSuppression();
        }

        private bool IsTerminalSimulationLatched()
        {
            return _hitSink is ActionBattleController battle
                && battle.IsTerminalSimulationLatched;
        }

        private void HandleDied()
        {
            // 사망 연출은 M9 — M2에서는 즉시 비활성화
            gameObject.SetActive(false);
        }
    }
}
