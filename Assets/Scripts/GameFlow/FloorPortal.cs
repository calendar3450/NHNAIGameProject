using Game.ActionMode;
using Game.Battle;
using Game.Core.Runtime;
using Game.Weapons;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.GameFlow
{
    /// <summary>
    /// 다음 층 이동 포탈 (GAME_STATE_FLOW 22: FloorCompleted → NextFloor → RoomEntering).
    /// 지정한 보스 방이 클리어되면 열리고, 플레이어가 밟으면 보유 덱을 RunProgress에 실어
    /// 씬을 다시 로드해 다음 층을 시작한다. 열리기 전에는 보이지 않고 밟을 수도 없다.
    /// </summary>
    [RequireComponent(typeof(CircleCollider2D), typeof(SpriteRenderer))]
    public sealed class FloorPortal : MonoBehaviour
    {
        [Tooltip("이 방이 클리어되면 포탈이 열린다 (층 보스 방)")]
        [SerializeField] private Room _bossRoom;

        [Tooltip("보유 덱을 다음 층으로 실어 보낼 때 조회한다")]
        [SerializeField] private CardDuelRunner _cardDuel;

        [Tooltip("무기 인벤토리(등록·장착)를 다음 층으로 실어 보낼 때 조회한다")]
        [SerializeField] private ActionBattleController _battle;

        private CircleCollider2D _trigger;
        private SpriteRenderer _sprite;
        private bool _isOpen;
        private bool _isTransitioning;

        private void Awake()
        {
            _trigger = GetComponent<CircleCollider2D>();
            _sprite = GetComponent<SpriteRenderer>();
            _trigger.isTrigger = true;

            if (_bossRoom == null)
            {
                Debug.LogError("[FloorPortal] 보스 방 참조 미설정 — 씬 셋업 메뉴를 다시 실행하세요", this);
                enabled = false;
                return;
            }

            SetOpen(_bossRoom.IsCleared);
            _bossRoom.OnCleared += HandleBossRoomCleared;
        }

        private void OnDestroy()
        {
            if (_bossRoom != null)
            {
                _bossRoom.OnCleared -= HandleBossRoomCleared;
            }
        }

        private void HandleBossRoomCleared(Room room)
        {
            SetOpen(true);
            Debug.Log($"[FloorPortal] {room.name} 클리어 — {RunProgress.CurrentFloor}층 포탈 개방");
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!_isOpen || _isTransitioning)
            {
                return;
            }

            // Room 입장 감지와 동일한 플레이어 판별 (바인딩 전 오입장 방지 포함)
            if (!other.TryGetComponent<CombatantBinder>(out CombatantBinder binder) ||
                binder.State == null ||
                binder.Team != ProjectileTeam.Player)
            {
                return;
            }

            _isTransitioning = true;
            int nextFloor = RunProgress.CurrentFloor + 1;
            WeaponInventorySnapshot weapons = _battle != null
                ? _battle.WeaponInventory.CreateSnapshot()
                : null;
            if (weapons == null)
            {
                Debug.LogWarning("[FloorPortal] ActionBattleController 참조 미설정 — 무기 이월 없이 이동합니다", this);
            }

            // 장착 무기의 남은 탄약도 함께 실어 보낸다 (없으면 다음 층은 가득 찬 탄창)
            WeaponRuntime equippedRuntime = _battle != null && _battle.Player != null
                ? _battle.Player.Weapon
                : null;

            RunProgress.AdvanceFloor(
                _cardDuel != null && _cardDuel.PlayerDeck != null
                    ? _cardDuel.PlayerDeck.Cards
                    : null,
                binder.State.CurrentHealth,
                weapons?.RegisteredWeaponIds,
                weapons?.EquippedWeaponId,
                equippedRuntime?.CurrentMagazineAmmo,
                equippedRuntime?.CurrentReserveAmmo);
            Debug.Log($"[FloorPortal] {nextFloor - 1}층 완료 — {nextFloor}층으로 이동 " +
                $"(보유 덱·체력 {binder.State.CurrentHealth}·무기 {weapons?.EquippedWeaponId ?? "기본"} 유지)");
            LoadNextFloorScene();
        }

        private void SetOpen(bool open)
        {
            _isOpen = open;
            _trigger.enabled = open;
            _sprite.enabled = open;
        }

        private void LoadNextFloorScene()
        {
            Scene active = SceneManager.GetActiveScene();
            if (Application.CanStreamedLevelBeLoaded(active.name))
            {
                SceneManager.LoadScene(active.name);
                return;
            }

#if UNITY_EDITOR
            // 개발 씬은 빌드 설정에 없어도 플레이 중 재로드할 수 있게 한다 (에디터 전용 경로)
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                active.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Debug.LogError($"[FloorPortal] '{active.name}' 씬이 빌드 설정에 없어 다음 층을 로드할 수 없습니다", this);
#endif
        }
    }
}
