using System;
using System.Collections.Generic;
using Game.ActionMode;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Pooling;
using UnityEngine;

namespace Game.GameFlow
{
    /// <summary>
    /// 전투 방 (COMBAT_RULES 3.1): 클리어하지 않은 방에 들어가면 문이 닫히고,
    /// 방의 모든 적을 섬멸해야 문이 열린다. 적도 스폰 지점도 없는 방은 시작부터 클리어 상태다.
    /// 적은 씬에 미리 배치(_enemies)하거나 스폰 지점(_spawnPoints)에서 방 활성화 시 소환하며,
    /// 두 방식을 한 방에 섞어 쓸 수 있다.
    /// 입장 감지는 이 오브젝트의 BoxCollider2D 트리거가 담당한다 (방 내부보다 약간 작게).
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class Room : MonoBehaviour
    {
        [Tooltip("씬에 미리 배치된 적 (스폰 지점과 혼용 가능)")]
        [SerializeField] private EnemyController[] _enemies;

        [Tooltip("방 활성화(문 폐쇄) 시 적을 소환하는 스폰 지점")]
        [SerializeField] private EnemySpawnPoint[] _spawnPoints;

        [Tooltip("방이 잠길 때 활성화되는 문 오브젝트(솔리드 콜라이더 포함)")]
        [SerializeField] private GameObject[] _doors;

        [Tooltip("보스 방 여부 — 클리어 시 보스 보상 테이블(CONTENT_DATA 9.2)을 사용한다")]
        [SerializeField] private bool _isBossRoom;

        // Activate 시점에 확정되는 전투 참가 적 목록 (미리 배치 + 스폰). 확정 전에는 null.
        private List<EnemyController> _activeEnemies;

        /// <summary>
        /// 방 소속 적 컨트롤러 목록 — 대상 선택(BattleModeController)이 후보 수집에 사용한다.
        /// Activate 이후에는 스폰 지점에서 소환된 적까지 포함하며,
        /// 그 전(에디터 검증 포함)에는 미리 배치된 적만 반환한다.
        /// </summary>
        public IReadOnlyList<EnemyController> Enemies =>
            _activeEnemies != null
                ? _activeEnemies
                : (IReadOnlyList<EnemyController>)(_enemies ?? Array.Empty<EnemyController>());

        /// <summary>보스 방 여부 — 보상 흐름이 보스 테이블 선택에 사용한다 (CONTENT_DATA 9.2).</summary>
        public bool IsBossRoom => _isBossRoom;

        public bool IsCleared { get; private set; }

        public bool IsActivated { get; private set; }

        /// <summary>미클리어 방에 플레이어가 진입했을 때 1회 발생.</summary>
        public event Action<Room> OnPlayerEntered;

        /// <summary>방이 클리어 처리될 때 발생 — 층 포탈(FloorPortal) 등 진행 요소가 구독한다.</summary>
        public event Action<Room> OnCleared;

        private void Awake()
        {
            GetComponent<BoxCollider2D>().isTrigger = true;

            // 스폰 지점이 있는 방은 Awake 시점에 _enemies가 비어 있어도 클리어 상태가 아니다.
            if ((_enemies == null || _enemies.Length == 0)
                && (_spawnPoints == null || _spawnPoints.Length == 0))
            {
                IsCleared = true;
            }

            SetDoorsActive(false);   // 시작 상태: 문 열림
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (IsCleared || IsActivated)
            {
                return;
            }

            // State가 null이면 아직 바인딩 전 — 방 안에 서 있는 이동형 적(Rigidbody2D 보유)이
            // 시작 시 자기 방 트리거를 발동시키는 오입장을 막는다. 플레이어는 Start에서 바인딩된다.
            if (!other.TryGetComponent<CombatantBinder>(out CombatantBinder binder) ||
                binder.State == null ||
                binder.Team != ProjectileTeam.Player)
            {
                return;
            }

            OnPlayerEntered?.Invoke(this);
        }

        /// <summary>
        /// 방 전투를 시작한다: 문을 닫고, 스폰 지점의 적을 소환한 뒤,
        /// 소속 적(미리 배치 + 소환) 전체의 상태를 생성·바인딩해 반환한다.
        /// ActionBattleController가 반환된 상태로 BattleContext를 구성한다.
        /// </summary>
        public IReadOnlyList<EnemyState> Activate(
            Transform playerTransform,
            ProjectilePool enemyProjectilePool,
            IProjectileHitSink hitSink)
        {
            IsActivated = true;
            SetDoorsActive(true);

            List<EnemyController> combatants = BuildCombatants();
            var states = new List<EnemyState>(combatants.Count);
            for (int i = 0; i < combatants.Count; i++)
            {
                EnemyController enemy = combatants[i];
                EnemyData data = enemy.Data;
                string enemyId = $"{name}:{data.Id}#{i}";   // 방·인스턴스별 고유 ID
                // Preserve the content definition ID for shared card/action views
                // while applying the current floor's combat scaling.
                var state = new EnemyState(
                    enemyId,
                    data.Id,
                    RunProgress.ScaleEnemyHealth(data.MaxHealth));
                states.Add(state);
                enemy.Initialize(
                    state,
                    playerTransform,
                    enemyProjectilePool,
                    hitSink,
                    RunProgress.EnemyDamageMultiplier);

                if (enemy.TryGetComponent<CombatantBinder>(out CombatantBinder binder))
                {
                    binder.Bind(enemyId, state, ProjectileTeam.Enemy);
                }
            }

            return states;
        }

        /// <summary>
        /// 전투 참가 적 목록을 확정한다: 미리 배치된 적 + 스폰 지점에서 소환한 적.
        /// 확정 이후 Enemies는 이 목록을 반환하므로 대상 선택이 소환된 적도 포함한다.
        /// </summary>
        private List<EnemyController> BuildCombatants()
        {
            int preplacedCount = _enemies != null ? _enemies.Length : 0;
            int spawnPointCount = _spawnPoints != null ? _spawnPoints.Length : 0;
            _activeEnemies = new List<EnemyController>(preplacedCount + spawnPointCount);

            for (int i = 0; i < preplacedCount; i++)
            {
                if (_enemies[i] != null)
                {
                    _activeEnemies.Add(_enemies[i]);
                }
            }

            for (int i = 0; i < spawnPointCount; i++)
            {
                if (_spawnPoints[i] == null)
                {
                    continue;
                }

                EnemyController spawned = _spawnPoints[i].Spawn(transform);
                if (spawned != null)
                {
                    _activeEnemies.Add(spawned);
                }
            }

            return _activeEnemies;
        }

        /// <summary>방을 클리어 처리하고 문을 연다. 클리어된 방은 다시 잠기지 않는다.</summary>
        public void MarkCleared()
        {
            IsCleared = true;
            SetDoorsActive(false);
            OnCleared?.Invoke(this);
        }

        private void SetDoorsActive(bool active)
        {
            if (_doors == null)
            {
                return;
            }

            for (int i = 0; i < _doors.Length; i++)
            {
                if (_doors[i] != null)
                {
                    _doors[i].SetActive(active);
                }
            }
        }
    }
}
