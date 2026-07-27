using System;
using System.Collections.Generic;
using Game.ActionMode;
using Game.Battle;
using Game.Core.Runtime;
using Game.Infrastructure.Pooling;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// M2 enemy runtime. Burst timing, bullet directions, and movement are
    /// delegated to pure C# policies selected from EnemyData.
    /// </summary>
    public sealed class EnemyController : MonoBehaviour
    {
        [SerializeField] private EnemyData _data;

        [Tooltip("탄환 발사 위치. 비우면 자기 위치 사용")]
        [SerializeField] private Transform _firePoint;

        [Min(0.1f)]
        [SerializeField] private float _projectileLifetimeSeconds = 5f;

        private readonly List<Vector2> _shotDirections = new List<Vector2>();

        private EnemySimulationClock _simulationClock;
        private IMovePolicy _movePolicy;
        private IBulletPattern _bulletPattern;
        private Rigidbody2D _body;
        private Transform _playerTransform;
        private ProjectilePool _projectilePool;
        private IProjectileHitSink _hitSink;
        private EnemyActionData _currentAction;

        public EnemyData Data => _data;

        public EnemyState State { get; private set; }

        /// <summary>탄환이 실제로 발사될 때마다 통지한다 — 표현 레이어(발사 연출)용.</summary>
        public event Action ProjectileFired;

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
            _bulletPattern = BulletPatternFactory.Create(pattern);

            _movePolicy = MovePolicyFactory.Create(_data, transform.position);
            if (_movePolicy != null && !TryGetComponent(out _body))
            {
                Debug.LogError(
                    $"[EnemyController] {name} 이동 패턴({_data.MovePattern})이지만 Rigidbody2D가 없습니다 — 고정 포탑으로 동작",
                    this);
                _movePolicy = null;
            }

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

        private void FixedUpdate()
        {
            if (_movePolicy == null || _body == null)
            {
                return;
            }

            if (State == null
                || State.IsDead
                || _playerTransform == null
                || IsSimulationSuppressed
                || IsTerminalSimulationLatched())
            {
                _body.linearVelocity = Vector2.zero;
                return;
            }

            _movePolicy.Tick(Time.fixedDeltaTime);
            Vector2 direction =
                _movePolicy.GetMoveDirection(_body.position, _playerTransform.position);
            _body.linearVelocity = direction * _data.MoveSpeed;
        }

        private void FireAtPlayer()
        {
            if (_projectilePool == null || _bulletPattern == null)
            {
                return;
            }

            Vector2 origin = _firePoint != null
                ? (Vector2)_firePoint.position
                : (Vector2)transform.position;
            Vector2 toPlayer =
                AimMath.GetAimDirection(origin, _playerTransform.position);
            float speed = _currentAction.BulletPattern != null
                ? _currentAction.BulletPattern.ProjectileSpeed
                : 6f;
            if (StatusEffects.HasSlow(State))
            {
                speed *= StatusEffects.SlowMultiplier;
            }

            _shotDirections.Clear();
            _bulletPattern.GetShotDirections(toPlayer, _shotDirections);

            bool launched = false;
            for (int i = 0; i < _shotDirections.Count; i++)
            {
                Projectile projectile = _projectilePool.Get();
                if (projectile == null)
                {
                    break;   // 풀 고갈 — 남은 탄환은 포기
                }

                projectile.Launch(
                    new ProjectileLaunchData(
                        origin,
                        _shotDirections[i],
                        speed,
                        _currentAction.DamagePerHit,
                        ProjectileTeam.Enemy,
                        State.EnemyId,
                        _projectileLifetimeSeconds,
                        hitIndex: i),
                    _projectilePool,
                    _hitSink);
                launched = true;
            }

            if (launched)
            {
                ProjectileFired?.Invoke();
            }
        }

        /// <summary>
        /// Pauses firing and movement without disabling the component or
        /// resetting schedule/policy progress. The lease is idempotent.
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
            if (_body != null)
            {
                _body.linearVelocity = Vector2.zero;
            }

            // 사망 연출은 M9 — M2에서는 즉시 비활성화
            gameObject.SetActive(false);
        }
    }
}
