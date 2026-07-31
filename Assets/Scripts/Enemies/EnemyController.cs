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
        private int _scaledDamagePerHit;

        // 다중 액션 순환: 액션별 패턴·스케줄을 미리 만들어 두고 버스트가 끝날 때마다 다음으로 전환한다.
        // 패턴 인스턴스를 재사용하므로 상태형 패턴(Spiral/Cross)의 회전각이 순환 사이에도 이어진다.
        private EnemyActionData[] _actions;
        private IBulletPattern[] _actionPatterns;
        private BurstFireSchedule[] _actionSchedules;
        private int[] _actionShotsPerBurst;
        private int _actionIndex;
        private int _shotsFiredInBurst;
        private float _damageMultiplier = 1f;

        public EnemyData Data => _data;

        /// <summary>
        /// 현재 순환 중인 액션 (Initialize 전에는 null).
        /// 카드 모드 진입 시 이 액션을 세션 의도로 사용해, 액션 모드에서 쏘던
        /// 탄막과 카드 모드 의도가 같은 행동을 가리키게 한다.
        /// </summary>
        public EnemyActionData CurrentAction => _currentAction;

        public EnemyState State { get; private set; }

        /// <summary>탄환이 실제로 발사될 때마다 통지한다 — 표현 레이어(발사 연출)용.</summary>
        public event Action ProjectileFired;

        public bool IsSimulationSuppressed =>
            _simulationClock != null && _simulationClock.IsSuppressed;

        public int SimulationSuppressionCount =>
            _simulationClock != null ? _simulationClock.SuppressionCount : 0;

        /// <summary>방 전투 시작 시 호출한다 (Room.Activate). damageMultiplier는 층별 난이도 배율.</summary>
        public void Initialize(
            EnemyState state,
            Transform playerTransform,
            ProjectilePool projectilePool,
            IProjectileHitSink hitSink,
            float damageMultiplier = 1f)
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

            _damageMultiplier = damageMultiplier;
            _actions = _data.ActionList;
            _actionPatterns = new IBulletPattern[_actions.Length];
            _actionSchedules = new BurstFireSchedule[_actions.Length];
            _actionShotsPerBurst = new int[_actions.Length];
            for (int i = 0; i < _actions.Length; i++)
            {
                BulletPatternData pattern = _actions[i].BulletPattern;
                float actionInterval = pattern != null ? pattern.ActionIntervalSeconds : 2f;
                float intraShotInterval = pattern != null ? pattern.IntraShotIntervalSeconds : 0.15f;
                // 연발 수는 패턴 오버라이드 우선 — 카드 모드 타수(HitCount)와 분리해 조절한다
                int shotsPerBurst = pattern != null && pattern.ShotsPerBurstOverride > 0
                    ? pattern.ShotsPerBurstOverride
                    : _actions[i].HitCount;
                _actionPatterns[i] = BulletPatternFactory.Create(pattern);
                _actionShotsPerBurst[i] = shotsPerBurst;
                _actionSchedules[i] = new BurstFireSchedule(
                    actionInterval,
                    shotsPerBurst,
                    intraShotInterval);
            }

            _simulationClock = new EnemySimulationClock(_actionSchedules[0]);
            ApplyAction(0);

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
                // 액션이 전환되면 남은 발사분은 버린다 — 새 액션의 스케줄이 타이밍을 이어받는다.
                if (FireAtPlayer())
                {
                    break;
                }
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

        /// <summary>탄환을 발사하고, 이 발사로 버스트가 끝나 다음 액션으로 전환됐으면 true를 반환한다.</summary>
        private bool FireAtPlayer()
        {
            if (_projectilePool == null || _bulletPattern == null)
            {
                return false;
            }

            Vector2 origin = _firePoint != null
                ? (Vector2)_firePoint.position
                : (Vector2)transform.position;
            Vector2 toPlayer =
                AimMath.GetAimDirection(origin, _playerTransform.position);
            float baseSpeed = _currentAction.BulletPattern != null
                ? _currentAction.BulletPattern.ProjectileSpeed
                : 6f;
            EnemyProjectileSnapshot launchSnapshot =
                EnemyProjectileSnapshotPolicy.Create(
                    _scaledDamagePerHit,
                    baseSpeed,
                    StatusEffects.HasSlow(State));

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
                        launchSnapshot.Speed,
                        launchSnapshot.Damage,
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

            // 스케줄이 소비한 발사이므로 풀 고갈 여부와 무관하게 버스트 진행으로 센다.
            _shotsFiredInBurst++;
            if (_actions.Length > 1 && _shotsFiredInBurst >= _actionShotsPerBurst[_actionIndex])
            {
                AdvanceAction();
                return true;
            }

            return false;
        }

        /// <summary>버스트가 끝난 뒤 다음 액션으로 순환한다 — 새 액션의 행동 간격 대기부터 시작한다.</summary>
        private void AdvanceAction()
        {
            int next = (_actionIndex + 1) % _actions.Length;
            _actionSchedules[next].Reset();
            _simulationClock.ReplaceSchedule(_actionSchedules[next]);
            ApplyAction(next);
        }

        private void ApplyAction(int index)
        {
            _actionIndex = index;
            _currentAction = _actions[index];
            _bulletPattern = _actionPatterns[index];
            _shotsFiredInBurst = 0;
            _scaledDamagePerHit = Mathf.Max(0, Mathf.RoundToInt(_currentAction.DamagePerHit * _damageMultiplier));
            State.CurrentActionId = _currentAction.Id;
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
