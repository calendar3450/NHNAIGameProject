using System.Collections.Generic;
using Game.ActionMode;
using Game.Core.Runtime;
using Game.Infrastructure.Pooling;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// M2 최소 적 (ACT-005/007): 플레이어를 향해 탄을 발사한다.
    /// 발사 타이밍은 BurstFireSchedule, 탄 방향은 IBulletPattern, 이동 방향은 IMovePolicy가 담당한다
    /// (전부 순수 C# — 구현체 선택은 MovePolicyFactory/BulletPatternFactory가 데이터로 결정).
    /// 행동은 ActionList[0] 고정 — 선택 로직 다양화는 M8(EnemyPatternController)에서.
    /// </summary>
    public sealed class EnemyController : MonoBehaviour
    {
        [SerializeField] private EnemyData _data;

        [Tooltip("탄환 발사 위치. 비우면 자기 위치 사용")]
        [SerializeField] private Transform _firePoint;

        [Min(0.1f)]
        [SerializeField] private float _projectileLifetimeSeconds = 5f;

        private readonly List<Vector2> _shotDirections = new List<Vector2>();

        private BurstFireSchedule _schedule;
        private IMovePolicy _movePolicy;
        private IBulletPattern _bulletPattern;
        private Rigidbody2D _body;
        private Transform _playerTransform;
        private ProjectilePool _projectilePool;
        private IProjectileHitSink _hitSink;
        private EnemyActionData _currentAction;

        public EnemyData Data => _data;

        public EnemyState State { get; private set; }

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
            _schedule = new BurstFireSchedule(actionInterval, _currentAction.HitCount, intraShotInterval);
            _bulletPattern = BulletPatternFactory.Create(pattern);

            _movePolicy = MovePolicyFactory.Create(_data, transform.position);
            if (_movePolicy != null && !TryGetComponent(out _body))
            {
                Debug.LogError($"[EnemyController] {name} 이동 패턴({_data.MovePattern})이지만 Rigidbody2D가 없습니다 — 고정 포탑으로 동작", this);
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
            if (State == null || State.IsDead || _schedule == null || _playerTransform == null)
            {
                return;
            }

            int shots = _schedule.Tick(Time.deltaTime);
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

            if (State == null || State.IsDead || _playerTransform == null)
            {
                _body.linearVelocity = Vector2.zero;
                return;
            }

            _movePolicy.Tick(Time.fixedDeltaTime);
            Vector2 direction = _movePolicy.GetMoveDirection(_body.position, _playerTransform.position);
            _body.linearVelocity = direction * _data.MoveSpeed;
        }

        private void FireAtPlayer()
        {
            if (_projectilePool == null)
            {
                return;
            }

            Vector2 origin = _firePoint != null ? (Vector2)_firePoint.position : (Vector2)transform.position;
            Vector2 toPlayer = AimMath.GetAimDirection(origin, _playerTransform.position);
            float speed = _currentAction.BulletPattern != null ? _currentAction.BulletPattern.ProjectileSpeed : 6f;

            _shotDirections.Clear();
            _bulletPattern.GetShotDirections(toPlayer, _shotDirections);

            for (int i = 0; i < _shotDirections.Count; i++)
            {
                Projectile projectile = _projectilePool.Get();
                if (projectile == null)
                {
                    return;   // 풀 고갈 — 남은 탄은 포기
                }

                projectile.Launch(
                    new ProjectileLaunchData(
                        origin, _shotDirections[i], speed, _currentAction.DamagePerHit,
                        ProjectileTeam.Enemy, State.EnemyId, _projectileLifetimeSeconds),
                    _projectilePool, _hitSink);
            }
        }

        private void HandleDied()
        {
            // 사망 연출은 M9 — M2에서는 즉시 비활성화
            gameObject.SetActive(false);
        }
    }
}
