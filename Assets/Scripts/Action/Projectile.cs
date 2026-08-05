using System;
using System.Collections.Generic;
using Game.Infrastructure.Pooling;
using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 풀링되는 탄환 (ACT-004). kinematic Rigidbody2D + trigger CircleCollider2D 구성.
    /// 직선 이동, 수명·전투 경계 초과 시 풀로 반환. 충돌 시 히트 통지만 하고 체력은 수정하지 않는다.
    /// 무적(대시 i-frame) 대상은 피격 판정 없이 관통한다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CircleCollider2D))]
    public sealed class Projectile : MonoBehaviour, IPoolable
    {
        [Tooltip("발사 지점 기준 최대 비행 거리. 초과 시 풀로 반환 (방이 여러 개라 절대 좌표 경계는 쓰지 않는다)")]
        [SerializeField] private float _maxTravelDistance = 60f;

        // 폭발 판정용 공유 버퍼 — 한 프레임에 한 폭발만 순회하므로 재사용해도 안전
        private static readonly Collider2D[] ExplosionOverlapBuffer = new Collider2D[32];

        private Rigidbody2D _rigidbody;
        private ProjectilePool _ownerPool;
        private IProjectileHitSink _hitSink;
        private Vector2 _direction;
        private Vector2 _origin;
        private float _speed;
        private float _lifetimeRemaining;
        private float _startSpeedMultiplier = 1f;
        private float _accelerationSecondsToFull;
        private float _ageSeconds;
        private Transform _homingTarget;
        private float _homingTurnRateDegreesPerSecond;
        private float _homingTimeRemaining;
        private float _detonationDistance;
        private float _explosionRadius;
        private bool _exploded;
        private int _pierceRemaining;

        // 관통 탄환이 이미 타격한 대상 — 대상이 탄환 위에서 재진입해도 같은 탄환에 두 번 맞지 않는다
        private readonly List<CombatantBinder> _piercedTargets = new List<CombatantBinder>(4);

        public ProjectileTeam Team { get; private set; }

        public int Damage { get; private set; }

        public string SourceId { get; private set; }

        /// <summary>같은 행동에서 생성된 다단 타격의 안정적인 순번.</summary>
        public int HitIndex { get; private set; }

        /// <summary>명중 시 대상에게 적용할 둔화 턴 수 — 0이면 없음 (둔화 몹 전용).</summary>
        public int SlowTurnsOnHit { get; private set; }

        /// <summary>
        /// 자폭 지점까지의 비행 진행률(0~1). 자폭이 없는 탄환은 -1 —
        /// 포물선 높이 연출(ProjectileFlipbookVisual)이 읽는 표현 전용 값이다.
        /// </summary>
        public float ArcProgress01 =>
            _detonationDistance > 0f
                ? Mathf.Clamp01(
                    ((Vector2)transform.position - _origin).magnitude / _detonationDistance)
                : -1f;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody2D>();
            _rigidbody.bodyType = RigidbodyType2D.Kinematic;
            GetComponent<CircleCollider2D>().isTrigger = true;
        }

        public void Launch(in ProjectileLaunchData data, ProjectilePool ownerPool, IProjectileHitSink hitSink)
        {
            // Rigidbody2D.position 대입은 다음 물리 스텝까지 Transform을 옮기지 않는다.
            // 풀 재사용 탄환은 직전에 소멸한 위치(벽 등)에 Transform이 남아 있어,
            // Transform을 같이 옮기지 않으면 발사 후 첫 물리 스텝 전까지
            // 이전 소멸 지점에 스프라이트가 그려지는 잔상 깜빡임이 생긴다.
            transform.position = data.Origin;
            _rigidbody.position = data.Origin;
            _origin = data.Origin;
            _direction = data.Direction.sqrMagnitude < 1e-6f ? Vector2.right : data.Direction.normalized;
            _speed = data.Speed;
            Damage = data.Damage;
            Team = data.Team;
            SourceId = data.SourceId;
            HitIndex = data.HitIndex;
            _lifetimeRemaining = data.LifetimeSeconds;
            _startSpeedMultiplier = data.StartSpeedMultiplier;
            _accelerationSecondsToFull = data.AccelerationSecondsToFull;
            _ageSeconds = 0f;
            SlowTurnsOnHit = data.SlowTurnsOnHit;
            _homingTarget = data.HomingTarget;
            _homingTurnRateDegreesPerSecond = data.HomingTurnRateDegreesPerSecond;
            // 유도 지속 시간 0은 '수명 내내 유도'를 뜻한다 (보스 유도탄 기본값과의 하위 호환).
            _homingTimeRemaining = _homingTarget != null && _homingTurnRateDegreesPerSecond > 0f
                ? (data.HomingDurationSeconds > 0f ? data.HomingDurationSeconds : float.PositiveInfinity)
                : 0f;
            _detonationDistance = data.DetonationDistance;
            _explosionRadius = data.ExplosionRadius;
            _exploded = false;
            _pierceRemaining = data.PierceCount;
            _piercedTargets.Clear();
            _ownerPool = ownerPool;
            _hitSink = hitSink;
        }

        private void FixedUpdate()
        {
            if (_homingTimeRemaining > 0f)
            {
                if (_homingTarget == null || !_homingTarget.gameObject.activeInHierarchy)
                {
                    // 대상이 사라지면 남은 시간과 무관하게 직선 비행으로 전환한다.
                    _homingTarget = null;
                    _homingTimeRemaining = 0f;
                }
                else
                {
                    Vector2 desired = AimMath.GetAimDirection(_rigidbody.position, _homingTarget.position);
                    _direction = ProjectileMotionMath.RotateTowardsDegrees(
                        _direction,
                        desired,
                        _homingTurnRateDegreesPerSecond * Time.fixedDeltaTime);
                    _homingTimeRemaining -= Time.fixedDeltaTime;
                }
            }

            float currentSpeed = ProjectileMotionMath.GetRampedSpeed(
                _speed,
                _startSpeedMultiplier,
                _accelerationSecondsToFull,
                _ageSeconds);
            _rigidbody.MovePosition(_rigidbody.position + _direction * (currentSpeed * Time.fixedDeltaTime));

            _ageSeconds += Time.fixedDeltaTime;
            _lifetimeRemaining -= Time.fixedDeltaTime;
            Vector2 position = _rigidbody.position;

            // 유탄: 자폭 거리에 도달하면 그 자리에서 폭발한다
            if (_detonationDistance > 0f
                && (position - _origin).sqrMagnitude >= _detonationDistance * _detonationDistance)
            {
                Explode();
                return;
            }

            if (_lifetimeRemaining <= 0f ||
                (position - _origin).sqrMagnitude > _maxTravelDistance * _maxTravelDistance)
            {
                if (IsExplosive)
                {
                    Explode();
                }
                else
                {
                    ReturnToPool();
                }
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.TryGetComponent<CombatantBinder>(out CombatantBinder binder))
            {
                // 전투원이 아닌 대상: 솔리드 콜라이더(벽·장애물)면 탄환 소멸, 트리거(다른 탄환 등)면 통과
                if (!other.isTrigger)
                {
                    if (IsExplosive)
                    {
                        Explode();   // 유탄은 벽에 맞아도 그 자리에서 터진다
                    }
                    else
                    {
                        ReturnToPool();
                    }
                }

                return;
            }

            if (binder.Team == Team)
            {
                return;   // 아군 통과
            }

            // 대시 무적(i-frame) 중에는 탄환이 관통한다 — 소멸시키면 몸으로 받아
            // 탄막을 공짜로 지울 수 있고, 피해 없이 사라지는 것이 버그처럼 보인다.
            // 무적이 끝난 뒤에도 같은 탄환이 위협으로 남는다 (COMBAT_RULES 12.2).
            if (binder.State != null && binder.State.IsInvincible)
            {
                return;
            }

            if (IsExplosive)
            {
                Explode(binder);   // 직격 대상은 확정 히트 후 나머지에 광역 판정
                return;
            }

            if (_piercedTargets.Contains(binder))
            {
                return;   // 이미 관통하며 타격한 대상 — 같은 탄환에 중복 피격 금지
            }

            _hitSink?.HandleHit(this, binder);

            if (_pierceRemaining > 0)
            {
                _pierceRemaining--;
                _piercedTargets.Add(binder);
                return;   // 관통 — 소멸하지 않고 계속 비행한다 (저격총)
            }

            ReturnToPool();
        }

        private bool IsExplosive => _explosionRadius > 0f;

        /// <summary>
        /// 현재 위치에서 폭발한다: 직격 대상이 있으면 오버랩 판정과 무관하게 먼저 확정
        /// 히트를 통지하고, 반경 내 나머지 적군 전원에게 히트를 통지한다(무적 제외).
        /// 폭발 연출을 재생한 뒤 풀로 돌아간다. 재진입 방지로 정확히 1회만 터진다.
        /// </summary>
        private void Explode(CombatantBinder directTarget = null)
        {
            if (_exploded)
            {
                return;
            }

            _exploded = true;
            Vector2 center = _rigidbody.position;

            if (directTarget != null)
            {
                _hitSink?.HandleHit(this, directTarget);
            }

            var filter = new ContactFilter2D();
            filter.NoFilter();
            int count = Physics2D.OverlapCircle(center, _explosionRadius, filter, ExplosionOverlapBuffer);
            for (int i = 0; i < count; i++)
            {
                if (!ExplosionOverlapBuffer[i].TryGetComponent(out CombatantBinder binder)
                    || binder == directTarget
                    || binder.Team == Team
                    || (binder.State != null && binder.State.IsInvincible))
                {
                    continue;
                }

                _hitSink?.HandleHit(this, binder);
            }

            if (TryGetComponent(out ProjectileFlipbookVisual visual))
            {
                visual.PlayExplosionBurst(center);
            }

            ReturnToPool();
        }

        public void OnSpawned()
        {
            // 상태는 Launch에서 설정된다.
        }

        public void OnDespawned()
        {
            _hitSink = null;
            _speed = 0f;
            _lifetimeRemaining = 0f;
            HitIndex = 0;
            SlowTurnsOnHit = 0;
            _startSpeedMultiplier = 1f;
            _accelerationSecondsToFull = 0f;
            _ageSeconds = 0f;
            _homingTarget = null;   // 풀 재사용 시 이전 대상 Transform 참조가 남지 않도록 반드시 비운다
            _homingTurnRateDegreesPerSecond = 0f;
            _homingTimeRemaining = 0f;
            _detonationDistance = 0f;
            _explosionRadius = 0f;
            _exploded = false;
            _pierceRemaining = 0;
            _piercedTargets.Clear();   // 풀 재사용 시 이전 대상 참조가 남지 않도록 비운다
        }

        private void ReturnToPool()
        {
            if (_ownerPool != null)
            {
                _ownerPool.Release(this);
            }
            else
            {
                gameObject.SetActive(false);   // 풀 없이 단독 사용된 경우 (테스트 등)
            }
        }
    }

    /// <summary>탄환 발사 파라미터. struct로 GC 할당을 피한다.</summary>
    public readonly struct ProjectileLaunchData
    {
        public ProjectileLaunchData(
            Vector2 origin,
            Vector2 direction,
            float speed,
            int damage,
            ProjectileTeam team,
            string sourceId,
            float lifetimeSeconds,
            int hitIndex = 0,
            float startSpeedMultiplier = 1f,
            float accelerationSecondsToFull = 0f,
            Transform homingTarget = null,
            float homingTurnRateDegreesPerSecond = 0f,
            float homingDurationSeconds = 0f,
            int slowTurnsOnHit = 0,
            float detonationDistance = 0f,
            float explosionRadius = 0f,
            int pierceCount = 0)
        {
            if (hitIndex < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(hitIndex),
                    hitIndex,
                    "타격 인덱스는 음수일 수 없습니다.");
            }

            if (pierceCount < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(pierceCount),
                    pierceCount,
                    "관통 수는 음수일 수 없습니다.");
            }

            Origin = origin;
            Direction = direction;
            Speed = speed;
            Damage = damage;
            Team = team;
            SourceId = sourceId;
            LifetimeSeconds = lifetimeSeconds;
            HitIndex = hitIndex;
            StartSpeedMultiplier = startSpeedMultiplier;
            AccelerationSecondsToFull = accelerationSecondsToFull;
            HomingTarget = homingTarget;
            HomingTurnRateDegreesPerSecond = homingTurnRateDegreesPerSecond;
            HomingDurationSeconds = homingDurationSeconds;
            SlowTurnsOnHit = slowTurnsOnHit;
            DetonationDistance = detonationDistance;
            ExplosionRadius = explosionRadius;
            PierceCount = pierceCount;
        }

        public Vector2 Origin { get; }
        public Vector2 Direction { get; }
        public float Speed { get; }
        public int Damage { get; }
        public ProjectileTeam Team { get; }
        public string SourceId { get; }
        public float LifetimeSeconds { get; }
        public int HitIndex { get; }

        /// <summary>발사 직후 시작 속도 배율 — 1이면 가속 없음.</summary>
        public float StartSpeedMultiplier { get; }

        /// <summary>최고 속도 도달 시간 초 — 0이면 가속 없음.</summary>
        public float AccelerationSecondsToFull { get; }

        /// <summary>유도 대상 — null이면 유도 없음.</summary>
        public Transform HomingTarget { get; }

        /// <summary>유도 회전 속도 (도/초) — 0이면 유도 없음.</summary>
        public float HomingTurnRateDegreesPerSecond { get; }

        /// <summary>유도 지속 시간 초 — 0이면 수명 내내 유도.</summary>
        public float HomingDurationSeconds { get; }

        /// <summary>명중 시 대상에게 적용할 둔화 턴 수 — 0이면 없음.</summary>
        public int SlowTurnsOnHit { get; }

        /// <summary>이 거리만큼 비행하면 자폭 (유탄). 0이면 자폭 없음.</summary>
        public float DetonationDistance { get; }

        /// <summary>폭발 반경 — 0이면 단일 대상 탄환 (기존 동작).</summary>
        public float ExplosionRadius { get; }

        /// <summary>첫 명중 후 추가로 관통할 수 있는 적 수 — 0이면 첫 명중에 소멸.</summary>
        public int PierceCount { get; }
    }
}
