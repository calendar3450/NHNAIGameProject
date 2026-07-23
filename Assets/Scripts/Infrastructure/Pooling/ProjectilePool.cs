using System.Collections.Generic;
using Game.ActionMode;
using UnityEngine;

namespace Game.Infrastructure.Pooling
{
    /// <summary>
    /// 탄환 오브젝트 풀 (TECH_ARCHITECTURE 17절, ACT-004).
    /// 발사 경로에서 Instantiate/Destroy를 호출하지 않기 위해 사전 생성 후 재사용한다.
    /// 초기 크기를 넘겨 확장되면 경고를 남기고 횟수를 기록한다 — 테스트가 ExpansionCount==0을 단언한다.
    /// </summary>
    public sealed class ProjectilePool : MonoBehaviour
    {
        [SerializeField] private Projectile _prefab;

        [Tooltip("사전 생성 수량. 플레이어 탄환 50, 적 탄환 150 권장 (TECH 17.2)")]
        [SerializeField] private int _initialSize = 50;

        [SerializeField] private int _maxSize = 300;

        private readonly Stack<Projectile> _inactive = new Stack<Projectile>();
        private readonly HashSet<Projectile> _active = new HashSet<Projectile>();
        private bool _prewarmed;

        public int CreatedCount { get; private set; }

        public int ActiveCount => _active.Count;

        public int ExpansionCount { get; private set; }

        private void Awake()
        {
            if (_prefab != null)
            {
                Prewarm();
            }
        }

        /// <summary>런타임(테스트·코드 조립)에서 풀을 구성한다. Inspector 설정 대신 사용할 수 있다.</summary>
        public void Configure(Projectile prefab, int initialSize, int maxSize)
        {
            _prefab = prefab;
            _initialSize = Mathf.Max(0, initialSize);
            _maxSize = Mathf.Max(_initialSize, maxSize);
            Prewarm();
        }

        public void Prewarm()
        {
            if (_prewarmed)
            {
                return;
            }

            _prewarmed = true;
            for (int i = 0; i < _initialSize; i++)
            {
                _inactive.Push(CreateInstance());
            }
        }

        /// <summary>탄환을 꺼낸다. 최대 크기에 도달했으면 null을 반환하고 오류를 남긴다.</summary>
        public Projectile Get()
        {
            Projectile projectile;
            if (_inactive.Count > 0)
            {
                projectile = _inactive.Pop();
            }
            else if (CreatedCount < _maxSize)
            {
                ExpansionCount++;
                Debug.LogWarning($"[ProjectilePool] {name} 풀 확장 ({ExpansionCount}회) — 초기 크기 {_initialSize} 재검토 필요", this);
                projectile = CreateInstance();
            }
            else
            {
                Debug.LogError($"[ProjectilePool] {name} 풀 고갈 (max {_maxSize})", this);
                return null;
            }

            _active.Add(projectile);
            projectile.gameObject.SetActive(true);
            projectile.OnSpawned();
            return projectile;
        }

        public void Release(Projectile projectile)
        {
            if (projectile == null || !_active.Remove(projectile))
            {
                return;   // 중복 반환 무시
            }

            projectile.OnDespawned();
            projectile.gameObject.SetActive(false);
            _inactive.Push(projectile);
        }

        /// <summary>활성 탄환 전부 반환 — 전투 종료 시 사용 (TECH 17.2 반환 조건).</summary>
        public void ReleaseAll()
        {
            var snapshot = new List<Projectile>(_active);
            for (int i = 0; i < snapshot.Count; i++)
            {
                Release(snapshot[i]);
            }
        }

        private Projectile CreateInstance()
        {
            Projectile instance = Instantiate(_prefab, transform);
            instance.gameObject.SetActive(false);
            CreatedCount++;
            return instance;
        }
    }
}
