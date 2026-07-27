using Game.Infrastructure.Pooling;
using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 풀링되는 탄환 (ACT-004). kinematic Rigidbody2D + trigger CircleCollider2D 구성.
    /// 직선 이동, 수명·전투 경계 초과 시 풀로 반환. 충돌 시 히트 통지만 하고 체력은 수정하지 않는다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CircleCollider2D))]
    public sealed class Projectile : MonoBehaviour, IPoolable
    {
        [Tooltip("발사 지점 기준 최대 비행 거리. 초과 시 풀로 반환 (방이 여러 개라 절대 좌표 경계는 쓰지 않는다)")]
        [SerializeField] private float _maxTravelDistance = 60f;

        private Rigidbody2D _rigidbody;
        private ProjectilePool _ownerPool;
        private IProjectileHitSink _hitSink;
        private Vector2 _direction;
        private Vector2 _origin;
        private float _speed;
        private float _lifetimeRemaining;

        public ProjectileTeam Team { get; private set; }

        public int Damage { get; private set; }

        public string SourceId { get; private set; }

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody2D>();
            _rigidbody.bodyType = RigidbodyType2D.Kinematic;
            GetComponent<CircleCollider2D>().isTrigger = true;
        }

        public void Launch(in ProjectileLaunchData data, ProjectilePool ownerPool, IProjectileHitSink hitSink)
        {
            transform.position = data.Origin;
            _origin = data.Origin;
            _direction = data.Direction.sqrMagnitude < 1e-6f ? Vector2.right : data.Direction.normalized;
            _speed = data.Speed;
            Damage = data.Damage;
            Team = data.Team;
            SourceId = data.SourceId;
            _lifetimeRemaining = data.LifetimeSeconds;
            _ownerPool = ownerPool;
            _hitSink = hitSink;
        }

        private void FixedUpdate()
        {
            _rigidbody.MovePosition(_rigidbody.position + _direction * (_speed * Time.fixedDeltaTime));

            _lifetimeRemaining -= Time.fixedDeltaTime;
            Vector2 position = _rigidbody.position;
            if (_lifetimeRemaining <= 0f ||
                (position - _origin).sqrMagnitude > _maxTravelDistance * _maxTravelDistance)
            {
                ReturnToPool();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.TryGetComponent<CombatantBinder>(out CombatantBinder binder))
            {
                // 전투원이 아닌 대상: 솔리드 콜라이더(벽·장애물)면 탄환 소멸, 트리거(다른 탄환 등)면 통과
                if (!other.isTrigger)
                {
                    ReturnToPool();
                }

                return;
            }

            if (binder.Team == Team)
            {
                return;   // 아군 통과
            }

            // 무적(대시 등) 대상은 피격 자체가 없다 — 탄환이 소멸하지 않고 그대로 통과한다 (COMBAT_RULES 12.2).
            if (binder.State != null && binder.State.IsInvincible)
            {
                return;
            }

            _hitSink?.HandleHit(this, binder);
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
            float lifetimeSeconds)
        {
            Origin = origin;
            Direction = direction;
            Speed = speed;
            Damage = damage;
            Team = team;
            SourceId = sourceId;
            LifetimeSeconds = lifetimeSeconds;
        }

        public Vector2 Origin { get; }
        public Vector2 Direction { get; }
        public float Speed { get; }
        public int Damage { get; }
        public ProjectileTeam Team { get; }
        public string SourceId { get; }
        public float LifetimeSeconds { get; }
    }
}
