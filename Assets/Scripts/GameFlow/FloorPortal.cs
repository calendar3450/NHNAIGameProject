using Game.ActionMode;
using Game.Battle;
using Game.Core.Runtime;
using Game.Rewards;
using Game.Weapons;
using UnityEngine;

namespace Game.GameFlow
{
    [RequireComponent(typeof(CircleCollider2D), typeof(SpriteRenderer))]
    public sealed class FloorPortal : MonoBehaviour
    {
        [SerializeField] private Room _bossRoom;
        [SerializeField] private CardDuelRunner _cardDuel;
        [SerializeField] private ActionBattleController _battle;

        [Tooltip("포탈 진입 시 로드할 다음 씬 이름 — 비우면 현재 씬을 재로드한다 (같은 씬에서 다음 층)")]
        [SerializeField] private string _nextSceneName;

        [Tooltip("다음 씬이 빌드 설정에 없을 때 에디터에서 대체 로드할 씬 경로")]
        [SerializeField] private string _nextScenePath;

        private CircleCollider2D _trigger;
        private SpriteRenderer _sprite;
        private RewardFlowController _proceduralRewardFlow;
        private bool _isOpen;
        private bool _isTransitioning;
#if UNITY_EDITOR
        private bool _editorValidationMode;
#endif

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            _trigger = GetComponent<CircleCollider2D>();
            _sprite = GetComponent<SpriteRenderer>();
            _trigger.isTrigger = true;
            SetOpen(false);
            if (_bossRoom != null)
            {
                SetOpen(_bossRoom.IsCleared);
                _bossRoom.OnCleared += HandleBossRoomCleared;
            }
        }

        private void Start()
        {
#if UNITY_EDITOR
            if (_editorValidationMode)
            {
                return;
            }
#endif
            if (_bossRoom == null && _proceduralRewardFlow == null)
            {
                Debug.LogError("[FloorPortal] Boss room or procedural reward flow is not configured.", this);
                enabled = false;
            }
        }

        public void ConfigureProcedural(
            RewardFlowController rewardFlow,
            ActionBattleController battle,
            CardDuelRunner cardDuel)
        {
            if (rewardFlow == null)
            {
                throw new System.ArgumentNullException(nameof(rewardFlow));
            }

            DetachSources();
            _bossRoom = null;
            _proceduralRewardFlow = rewardFlow;
            _battle = battle;
            _cardDuel = cardDuel;
            _proceduralRewardFlow.OnBossRewardCompleted += HandleBossRewardCompleted;
            _isTransitioning = false;
            enabled = true;
            SetOpen(false);
        }

        private void OnDestroy() => DetachSources();

        private void DetachSources()
        {
            if (_bossRoom != null)
            {
                _bossRoom.OnCleared -= HandleBossRoomCleared;
            }

            if (_proceduralRewardFlow != null)
            {
                _proceduralRewardFlow.OnBossRewardCompleted -= HandleBossRewardCompleted;
                _proceduralRewardFlow = null;
            }
        }

        private void HandleBossRoomCleared(Room room)
        {
            SetOpen(true);
            Debug.Log($"[FloorPortal] {room.name} cleared — floor {RunProgress.CurrentFloor} portal opened.");
        }

        private void HandleBossRewardCompleted()
        {
            SetOpen(true);
            Debug.Log($"[FloorPortal] Boss reward completed — floor {RunProgress.CurrentFloor} portal opened.");
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!_isOpen || _isTransitioning)
            {
                return;
            }

            if (!other.TryGetComponent(out CombatantBinder binder)
                || binder.State == null
                || binder.Team != ProjectileTeam.Player)
            {
                return;
            }

            _isTransitioning = true;
            WeaponInventorySnapshot weapons = _battle != null
                ? _battle.WeaponInventory.CreateSnapshot()
                : null;
            WeaponRuntime equippedRuntime = _battle != null && _battle.Player != null
                ? _battle.Player.Weapon
                : null;
            long runGeneration = RunProgress.CurrentRunGeneration;
            int completedFloor = RunProgress.CurrentFloor;
            int carriedPlayerHealth = RunProgress.CalculateCarriedHealthAfterFloorClear(
                completedFloor,
                binder.State.CurrentHealth,
                binder.State.MaxHealth);
            if (!RunProgress.TryCompleteCurrentFloor(
                runGeneration,
                completedFloor,
                _cardDuel != null && _cardDuel.PlayerDeck != null
                    ? _cardDuel.PlayerDeck.Cards
                    : null,
                carriedPlayerHealth,
                weapons?.RegisteredWeaponIds,
                weapons?.EquippedWeaponId,
                equippedRuntime?.CurrentMagazineAmmo,
                equippedRuntime?.CurrentReserveAmmo,
                _cardDuel != null ? _cardDuel.SelectedDeckProfileId : null))
            {
                _isTransitioning = false;
                Debug.LogError(
                    $"[FloorPortal] Floor {completedFloor} transition was rejected for run {runGeneration}.",
                    this);
                return;
            }

            Debug.Log($"[FloorPortal] Floor {completedFloor} completed — advancing to floor {RunProgress.CurrentFloor}.");
            if (FloorTransitionPresenter.Instance != null
                && FloorTransitionPresenter.Instance.TryBeginPortalTransition(ReloadNextScene))
            {
                return;
            }

            ReloadNextScene();
        }

#if UNITY_EDITOR
        public void ConfigureForEditorValidation()
        {
            _editorValidationMode = true;
            enabled = true;
            SetOpen(false);
        }

        public void OpenForEditorValidation()
        {
            if (!_editorValidationMode)
            {
                throw new System.InvalidOperationException("Editor validation mode is not configured.");
            }

            SetOpen(true);
        }
#endif

        private void ReloadNextScene()
        {
            if (string.IsNullOrEmpty(_nextSceneName))
            {
                SceneReloader.ReloadActiveScene();
            }
            else
            {
                SceneReloader.LoadScene(_nextSceneName, _nextScenePath);
            }
        }

        private void SetOpen(bool open)
        {
            _isOpen = open;
            if (_trigger != null)
            {
                _trigger.enabled = open;
            }

            if (_sprite != null)
            {
                _sprite.enabled = open;
            }
        }
    }
}
