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

        /// <summary>조준 대상 플레이어 트랜스폼 (Initialize 전에는 null) — 레이저 조준선 같은 표현 레이어용.</summary>
        public Transform PlayerTransform => _playerTransform;

        /// <summary>탄환이 실제로 발사될 때마다 통지한다 — 표현 레이어(발사 연출)용.</summary>
        public event Action ProjectileFired;

        public bool IsSimulationSuppressed =>
            _simulationClock != null && _simulationClock.IsSuppressed;

        /// <summary>
        /// 다음 발사까지 남은 시간 초 — 레이저 조준선 같은 표현 레이어용.
        /// 미초기화·억제·사망 상태면 무한대를 반환한다.
        /// </summary>
        public float TimeUntilNextShot =>
            _simulationClock == null || State == null || State.IsDead
                ? float.PositiveInfinity
                : _simulationClock.TimeUntilNextShot;

        /// <summary>현재 액션의 행동(연발 시작) 간격 초 — 패턴 미설정 시 기본 2초.</summary>
        public float CurrentActionIntervalSeconds =>
            _currentAction != null && _currentAction.BulletPattern != null
                ? _currentAction.BulletPattern.ActionIntervalSeconds
                : 2f;

        public int SimulationSuppressionCount =>
            _simulationClock != null ? _simulationClock.SuppressionCount : 0;

        /// <summary>현재 순환 중인 액션의 ActionList 인덱스 (Initialize 전에는 0).</summary>
        public int CurrentActionIndex => _actionIndex;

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

            // 머리 위 체력바(표현 전용)를 자식으로 생성·바인딩한다 — 프리팹 수정 불필요
            EnemyHealthBarView.Attach(this);

            // 피격·사망 게임필 리액션(표현 전용)도 같은 방식으로 런타임 부착한다
            EnemyHitReaction.Attach(this);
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
            // 방어 의도 서포트 액션(결계 승려): 탄환 대신 아군에게 방어도를 부여하고
            // 발사 연출·버스트 진행은 일반 발사와 동일하게 처리한다.
            if (TryResolveSupportBlockAction())
            {
                ProjectileFired?.Invoke();
                return CountBurstShot();
            }

            if (_projectilePool == null || _bulletPattern == null)
            {
                return false;
            }

            Vector2 origin = _firePoint != null
                ? (Vector2)_firePoint.position
                : (Vector2)transform.position;
            Vector2 toPlayer =
                AimMath.GetAimDirection(origin, _playerTransform.position);
            BulletPatternData patternData = _currentAction.BulletPattern;
            float baseSpeed = patternData != null
                ? patternData.ProjectileSpeed
                : 6f;
            EnemyProjectileSnapshot launchSnapshot =
                EnemyProjectileSnapshotPolicy.Create(
                    _scaledDamagePerHit,
                    baseSpeed,
                    StatusEffects.HasSlow(State));

            float lifetimeSeconds = patternData != null && patternData.ProjectileLifetimeSecondsOverride > 0f
                ? patternData.ProjectileLifetimeSecondsOverride
                : _projectileLifetimeSeconds;
            float startSpeedMultiplier = patternData != null ? patternData.StartSpeedMultiplier : 1f;
            float accelerationSecondsToFull = patternData != null ? patternData.AccelerationSecondsToFull : 0f;
            float homingTurnRate = patternData != null ? patternData.HomingTurnRateDegreesPerSecond : 0f;
            float homingDuration = patternData != null ? patternData.HomingDurationSeconds : 0f;
            Transform homingTarget = homingTurnRate > 0f ? _playerTransform : null;
            // null이면 ProjectileFlipbookVisual이 프리팹의 공통 기본 스타일로 폴백한다
            ProjectileVisualStyle visualStyle = patternData != null && patternData.VisualOverride != null
                ? patternData.VisualOverride.Style
                : null;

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
                        lifetimeSeconds,
                        hitIndex: i,
                        startSpeedMultiplier: startSpeedMultiplier,
                        accelerationSecondsToFull: accelerationSecondsToFull,
                        homingTarget: homingTarget,
                        homingTurnRateDegreesPerSecond: homingTurnRate,
                        homingDurationSeconds: homingDuration,
                        slowTurnsOnHit: _currentAction.SlowTurnsOnHit),
                    _projectilePool,
                    _hitSink);

                if (projectile.TryGetComponent(out ProjectileFlipbookVisual flipbook))
                {
                    flipbook.Apply(visualStyle, _shotDirections[i]);
                }

                launched = true;
            }

            if (launched)
            {
                ProjectileFired?.Invoke();
            }

            return CountBurstShot();
        }

        /// <summary>
        /// 현재 액션이 방어 의도 서포트 액션(BlockAmount > 0, 공격 없음)이면
        /// 전투 컨텍스트의 자신을 제외한 살아있는 아군 전원에게 방어도를 부여하고 true를 반환한다.
        /// </summary>
        private bool TryResolveSupportBlockAction()
        {
            if (_currentAction == null
                || _currentAction.IntentType != IntentType.Defend
                || _currentAction.BlockAmount <= 0)
            {
                return false;
            }

            if (_hitSink is ActionBattleController battle && battle.Context != null)
            {
                AllyBlockSupport.GrantBlockToAllies(
                    battle.Context.EnemyStates,
                    State.EnemyId,
                    _currentAction.BlockAmount);
            }

            return true;
        }

        /// <summary>
        /// 스케줄이 소비한 발사 1회를 버스트 진행으로 센다 (풀 고갈 여부와 무관).
        /// 이 발사로 버스트가 끝나 다음 액션으로 전환됐으면 true를 반환한다.
        /// </summary>
        private bool CountBurstShot()
        {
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
        /// 봉인기 같은 특수 기믹이 특정 액션으로 강제 전환할 때 사용하는 최소 훅.
        /// 새 액션의 행동 간격 대기부터 다시 시작하며(스케줄 리셋), 자연 순환(AdvanceAction)은
        /// 그대로 유지된다 — 강제를 지속하려면 호출자가 CurrentActionIndex를 보고 재호출한다.
        /// 미초기화·범위 밖·이미 해당 액션이면 아무것도 하지 않고 false를 반환한다.
        /// </summary>
        public bool TryForceActionByIndex(int index)
        {
            if (_simulationClock == null
                || _actions == null
                || index < 0
                || index >= _actions.Length
                || index == _actionIndex)
            {
                return false;
            }

            _actionSchedules[index].Reset();
            _simulationClock.ReplaceSchedule(_actionSchedules[index]);
            ApplyAction(index);
            return true;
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
