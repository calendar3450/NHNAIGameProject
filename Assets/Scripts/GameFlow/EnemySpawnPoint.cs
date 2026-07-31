using Game.Enemies;
using UnityEngine;

namespace Game.GameFlow
{
    /// <summary>
    /// 적 스폰 지점: 방 전투 시작(Room.Activate) 시 이 위치에 적 프리팹을 생성한다.
    /// 미리 배치된 적(Room._enemies)과 섞어 쓸 수 있으며, 생성된 적은
    /// 기존 적과 동일한 상태 생성·Initialize·CombatantBinder 바인딩 흐름을 그대로 거친다.
    /// </summary>
    public sealed class EnemySpawnPoint : MonoBehaviour
    {
        [Tooltip("소환할 적 프리팹 — EnemyController(+CombatantBinder) 포함 필수")]
        [SerializeField] private EnemyController _enemyPrefab;

        /// <summary>소환할 적 프리팹 — 에디터 검증용 읽기 접근.</summary>
        public EnemyController EnemyPrefab => _enemyPrefab;

        /// <summary>
        /// 이 지점의 위치·회전으로 적 프리팹을 생성해 반환한다. 프리팹 미설정 시 null.
        /// 생성물은 parent(보통 방 트랜스폼) 아래에 두고, 비활성 프리팹이어도 즉시 등장시킨다.
        /// 소환 인트로(EnemySpawnIntro — 잔해 조립 연출)를 붙여 "만들어지며" 등장하게 한다.
        /// </summary>
        public EnemyController Spawn(Transform parent)
        {
            if (_enemyPrefab == null)
            {
                Debug.LogError($"[EnemySpawnPoint] {name} 적 프리팹 미설정 — 스폰을 건너뜁니다", this);
                return null;
            }

            EnemyController spawned = Instantiate(
                _enemyPrefab, transform.position, transform.rotation, parent);
            spawned.gameObject.SetActive(true);
            spawned.gameObject.AddComponent<EnemySpawnIntro>();
            return spawned;
        }
    }
}
