using System;
using System.Collections.Generic;
using Game.ActionMode;
using Game.Core.Runtime;
using Game.GameFlow;
using Game.Infrastructure.Pooling;
using Game.UI;
using Game.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Battle
{
    /// <summary>
    /// 방 기반 액션 전투 조립자: 플레이어 상태는 방 사이에 유지되고 (COMBAT_RULES 3),
    /// 미클리어 방 입장 시 그 방의 적들로 BattleContext를 구성해 전투를 시작한다.
    /// <see cref="IProjectileHitSink"/> 구현이 이 씬에서 DamageRequest를 만드는 유일한 지점이다 (TECH 14.2).
    /// 전투 상태 머신·모드 전환은 M4에서 확장한다. 방 클리어 시 <see cref="OnRoomCleared"/>를
    /// 발행하며, 보상 선택 흐름(M7)은 RewardFlowController가 이를 구독해 담당한다.
    /// </summary>
    public sealed class ActionBattleController : MonoBehaviour, IProjectileHitSink
    {
        [SerializeField] private PlayerActionController _player;
        [SerializeField] private Room[] _rooms;
        [SerializeField] private WeaponData _weaponData;

        [Tooltip("장착 가능한 전체 무기 데이터 — 보상 지급과 디버그 스왑이 ID로 조회한다")]
        [SerializeField] private WeaponData[] _weaponCatalog;

        [SerializeField] private ProjectilePool _playerProjectilePool;
        [SerializeField] private ProjectilePool _enemyProjectilePool;
        [SerializeField] private ActionHudPresenter _hud;

        private readonly DamageResolver _damageResolver = new DamageResolver();
        private readonly WeaponInventory _weaponInventory = new WeaponInventory();
        private readonly HashSet<Room> _registeredRooms = new HashSet<Room>();
        private PlayerState _playerState;
        private Room _activeRoom;
        private RoomBattleTracker _tracker;
        private RoomReinforcementStateMachine _reinforcementState;
        private bool _reinforcementSpawned;
        private bool _usesPreparedBatches;
        private float _reinforcementRetryElapsed;
        private Vector2Int _lastReinforcementPlayerCell;
        private bool _hasReinforcementPlayerCell;
        private SoldierAimVisual _soldierAimVisual;
        private bool _defeatAnnounced;
        private WeaponRuntime _watchedWeapon;
        private bool _handgunFallbackPending;

        /// <summary>현재 진행 중인 방 전투의 공유 상태. 전투 중이 아니면 마지막 전투의 것이 남는다.</summary>
        public BattleContext Context { get; private set; }

        public int PendingReinforcementReservationCount =>
            _tracker?.PlannedEnemyCount ?? 0;

        public RoomReinforcementState ReinforcementState =>
            _reinforcementState?.State ?? RoomReinforcementState.Exhausted;

        /// <summary>전투가 진행 중인 방. 전투 중이 아니면 null.</summary>
        public Room ActiveRoom => _activeRoom;

        /// <summary>마지막으로 클리어된 방 — OnRoomCleared 발행 직전에 갱신된다 (보스 보상 분기용).</summary>
        public Room LastClearedRoom { get; private set; }

        /// <summary>플레이어 액션 컨트롤러 — 보상 흐름이 전투 사이 입력 잠금을 해제할 때 사용한다 (M7).</summary>
        public PlayerActionController Player => _player;

        /// <summary>
        /// 현재 장착 무기 ID의 단일 권위. 카드 모드 조립자는 이 인스턴스를 공유한다.
        /// </summary>
        public WeaponInventory WeaponInventory => _weaponInventory;

        /// <summary>
        /// 전투 전체가 공유하는 피해 해결자. 카드 모드도 같은 인스턴스를 사용한다.
        /// </summary>
        public DamageResolver DamageResolver => _damageResolver;

        /// <summary>방 클리어(적 전멸) 시 발행 — 보상 흐름(M7)이 구독한다. 인자는 클리어된 전투의 컨텍스트.</summary>
        public event Action<BattleContext> OnRoomCleared;

        /// <summary>플레이어 사망(패배 확정) 시 정확히 한 번 발행 — 게임 오버 흐름이 구독한다.</summary>
        public event Action OnDefeated;

        /// <summary>
        /// Raised from the single accepted action-time path after status progression.
        /// Battle-owned duration services subscribe instead of running a second Update clock.
        /// </summary>
        internal event Action<float, StatusTimingConfig> OnActionTimeAdvanced;

        /// <summary>
        /// Once set, action simulation remains stopped for the rest of this battle.
        /// </summary>
        public bool IsTerminalSimulationLatched { get; private set; }

        private void Start()
        {
            // 에셋 외부 편집 등으로 _weaponData 참조만 끊긴 경우, 카탈로그의 첫 무기로 복구한다
            if (_weaponData == null && _weaponCatalog != null)
            {
                for (int i = 0; i < _weaponCatalog.Length; i++)
                {
                    if (_weaponCatalog[i] != null)
                    {
                        _weaponData = _weaponCatalog[i];
                        Debug.LogWarning(
                            $"[ActionBattleController] _weaponData 미설정 — 카탈로그의 "
                            + $"'{_weaponData.DisplayName}'({_weaponData.Id})로 대체합니다",
                            this);
                        break;
                    }
                }
            }

            // 어떤 참조가 비었는지 정확히 알려줘야 인스펙터에서 바로 고칠 수 있다
            var missingReferences = new List<string>();
            if (_player == null)
            {
                missingReferences.Add("Player (_player)");
            }

            if (_weaponData == null)
            {
                missingReferences.Add("WeaponData (_weaponData)");
            }

            if (missingReferences.Count > 0)
            {
                Debug.LogError(
                    $"[ActionBattleController] 필수 참조 미설정: {string.Join(", ", missingReferences)}"
                    + $" — '{gameObject.name}' 인스펙터에서 연결해 주세요",
                    this);
                enabled = false;
                return;
            }

            // 층 이월 체력이 있으면 그 체력으로 시작한다 (없으면 최대 체력 — GameFlow.RunProgress)
            _playerState = new PlayerState(currentHealth: RunProgress.ConsumeCarriedPlayerHealth());
            if (!_weaponInventory.TryRegisterAndEquip(_weaponData.Id))
            {
                Debug.LogError(
                    $"[ActionBattleController] WeaponData ID를 등록하거나 장착할 수 없습니다: '{_weaponData.Id}'",
                    this);
                enabled = false;
                return;
            }

            // 층 이월 무기 복원 (RunProgress): 등록 목록을 이어받고, 이월 장착 무기가
            // 카탈로그에 있으면 그 무기와 남은 탄약으로 시작한다.
            WeaponData equippedData = _weaponData;
            IReadOnlyList<string> carriedWeaponIds = RunProgress.ConsumeCarriedWeaponIds();
            string carriedEquippedId = RunProgress.ConsumeCarriedEquippedWeaponId();
            int? carriedMagazineAmmo = RunProgress.ConsumeCarriedMagazineAmmo();
            int? carriedReserveAmmo = RunProgress.ConsumeCarriedReserveAmmo();
            if (carriedWeaponIds != null)
            {
                for (int i = 0; i < carriedWeaponIds.Count; i++)
                {
                    _weaponInventory.TryRegister(carriedWeaponIds[i]);
                }
            }

            if (!string.IsNullOrEmpty(carriedEquippedId)
                && !string.Equals(carriedEquippedId, _weaponData.Id, StringComparison.Ordinal))
            {
                WeaponData carriedData = FindWeaponData(carriedEquippedId);
                if (carriedData != null && _weaponInventory.TryEquip(carriedEquippedId))
                {
                    equippedData = carriedData;
                    Debug.Log($"[ActionBattleController] 이월 무기 복원: {carriedData.DisplayName} ({carriedEquippedId})");
                }
                else
                {
                    Debug.LogWarning(
                        $"[ActionBattleController] 이월 무기 '{carriedEquippedId}' 복원 실패 — 기본 무기로 시작합니다",
                        this);
                }
            }

            // 이월 탄약은 그 탄약을 만든 무기로 복원됐을 때만 적용한다 (복원 실패 시 폐기)
            bool ammoBelongsToEquipped = carriedMagazineAmmo.HasValue
                && carriedReserveAmmo.HasValue
                && string.Equals(equippedData.Id, carriedEquippedId, StringComparison.Ordinal);
            var weapon = ammoBelongsToEquipped
                ? new WeaponRuntime(
                    equippedData.ToStats(), carriedMagazineAmmo.Value, carriedReserveAmmo.Value)
                : new WeaponRuntime(equippedData.ToStats());
            WatchAmmoDepletion(weapon);
            _playerState.OnDied += HandlePlayerDied;

            _player.Initialize(_playerState, weapon, _playerProjectilePool, this);
            _soldierAimVisual =
                _player.GetComponentInChildren<SoldierAimVisual>(includeInactive: true);
            _soldierAimVisual?.TryApplyDebugWeapon(equippedData.Id);
            ApplyProjectileVisualFor(equippedData);
            if (_player.TryGetComponent<CombatantBinder>(out CombatantBinder playerBinder))
            {
                playerBinder.Bind("player", _playerState, ProjectileTeam.Player);
            }

            // 피격 게임필 리액션(표현 전용)을 런타임 부착한다 — 씬 수동 배선 불필요
            PlayerHitReaction.Attach(_player, _playerState);

            // FPS식 저격 스코프 크로스헤어 — 액션 모드에서 OS 커서를 대체한다
            CrosshairCursorVisual.Attach(this, _player, () => Context);

            if (_hud != null)
            {
                _hud.SetAmmoProfile(equippedData.Id);
                _hud.Bind(_playerState, weapon);
            }

            for (int i = 0; _rooms != null && i < _rooms.Length; i++)
            {
                RegisterRoom(_rooms[i]);
            }
        }

        private void OnDestroy()
        {
            if (_watchedWeapon != null)
            {
                _watchedWeapon.OnAmmoChanged -= HandleWatchedAmmoChanged;
                _watchedWeapon = null;
            }

            if (_playerState != null)
            {
                _playerState.OnDied -= HandlePlayerDied;
            }

            foreach (Room room in _registeredRooms)
            {
                if (room != null)
                {
                    room.OnPlayerEntered -= HandleRoomEntered;
                }
            }

            _registeredRooms.Clear();

            ReleaseEncounterTracking();
        }

        /// <summary>
        /// Registers a room created after this component's serialized scene setup.
        /// The same room is subscribed at most once.
        /// </summary>
        public bool RegisterRoom(Room room)
        {
            if (room == null || !_registeredRooms.Add(room))
            {
                return false;
            }

            room.OnPlayerEntered += HandleRoomEntered;
            return true;
        }

        /// <summary>Stops receiving entry events from a generated room being removed.</summary>
        public bool UnregisterRoom(Room room)
        {
            if (room == null || !_registeredRooms.Remove(room))
            {
                return false;
            }

            room.OnPlayerEntered -= HandleRoomEntered;
            return true;
        }

        /// <summary>
        /// Discards the active generated-room battle before its runtime objects
        /// are destroyed for a new floor. This is not a victory and cannot issue
        /// a reward event.
        /// </summary>
        public void AbortActiveRoomForFloorRegeneration()
        {
            ReleaseEncounterTracking();

            _activeRoom = null;
            _reinforcementSpawned = false;
            _usesPreparedBatches = false;
            Context = null;
            LastClearedRoom = null;
            IsTerminalSimulationLatched = false;
            _playerProjectilePool?.ReleaseAll();
            _enemyProjectilePool?.ReleaseAll();
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            HandleDebugWeaponHotkeys();
#endif
            ProcessHandgunFallback();

            // Unscaled time lets the timing policy decide whether a game pause advances
            // status durations instead of making that choice implicitly through timeScale.
            AdvanceActionSimulation(
                Time.unscaledDeltaTime,
                Mathf.Approximately(Time.timeScale, 0f));
            UpdatePendingReinforcementRetry(
                Time.unscaledDeltaTime,
                Mathf.Approximately(Time.timeScale, 0f));
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>
        /// Temporary card-mode verification shortcut. It changes only the authoritative
        /// equipped ID; action WeaponRuntime stats, ammunition, and firing remain unchanged.
        /// </summary>
        private void HandleDebugWeaponHotkeys()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null
                || (Context != null
                    && Context.CurrentBattleMode != BattleMode.ActionMode))
            {
                return;
            }

            string weaponId = null;
            if (keyboard.digit1Key.wasPressedThisFrame)
            {
                weaponId = StandardWeaponIds.Sniper;
            }
            else if (keyboard.digit2Key.wasPressedThisFrame)
            {
                weaponId = StandardWeaponIds.Rifle;
            }
            else if (keyboard.digit3Key.wasPressedThisFrame)
            {
                weaponId = StandardWeaponIds.Flamethrower;
            }
            else if (keyboard.digit4Key.wasPressedThisFrame)
            {
                weaponId = StandardWeaponIds.Shotgun;
            }
            else if (keyboard.digit5Key.wasPressedThisFrame)
            {
                weaponId = StandardWeaponIds.GrenadeLauncher;
            }

            if (weaponId == null)
            {
                return;
            }

            // 카탈로그에 데이터가 있으면 액션 실체(WeaponRuntime·HUD)까지 교체하고,
            // 없으면 기존처럼 장착 ID·비주얼만 바꾼다 (카드 모드 검증용).
            WeaponData catalogData = FindWeaponData(weaponId);
            if (catalogData != null)
            {
                TryEquipWeapon(catalogData);
                return;
            }

            if (!_weaponInventory.TryRegisterAndEquip(weaponId))
            {
                Debug.LogError(
                    $"[ActionBattleController] Debug weapon equip failed: {weaponId}",
                    this);
                return;
            }

            Debug.Log(
                $"[ActionBattleController] Debug card weapon equipped: {weaponId}",
                this);
            _soldierAimVisual?.TryApplyDebugWeapon(weaponId);
        }
#endif

        /// <summary>
        /// Advances the shared action clock and unit-based status durations from an
        /// injected delta so tests do not need to wait for wall-clock time.
        /// </summary>
        private void AdvanceActionSimulation(float deltaSeconds, bool isGamePaused)
        {
            BattleContext context = Context;
            if (context == null
                || IsTerminalSimulationLatched
                || context.BattleResult != BattleResult.None
                || context.PlayerState.IsDead
                || context.CurrentBattleMode != BattleMode.ActionMode)
            {
                return;
            }

            StatusTimingConfig timingConfig = context.StatusTimingConfig;
            if (isGamePaused && timingConfig.PauseDuringGamePause)
            {
                return;
            }

            StatusEffects.AdvanceActionTime(
                context.PlayerState,
                deltaSeconds,
                timingConfig,
                _damageResolver);
            if (IsTerminalSimulationLatched || context.PlayerState.IsDead)
            {
                return;
            }

            for (int index = 0; index < context.EnemyStates.Count; index++)
            {
                EnemyState enemy = context.EnemyStates[index];
                if (!enemy.IsDead)
                {
                    StatusEffects.AdvanceActionTime(
                        enemy,
                        deltaSeconds,
                        timingConfig,
                        _damageResolver);
                    if (IsTerminalSimulationLatched)
                    {
                        return;
                    }
                }
            }

            OnActionTimeAdvanced?.Invoke(deltaSeconds, timingConfig);

            // The card-entry clock follows the same mode, terminal, and pause gate.
            context.ActionModeElapsedTime += deltaSeconds;
        }

        public void HandleHit(Projectile projectile, CombatantBinder target)
        {
            if (IsTerminalSimulationLatched || target.State == null)
            {
                return;
            }

            // 발사 시 Slow 스냅샷으로 0이 된 탄환도 유효한 Attack 시도다.
            // DamageRequest의 양수 base 계약은 유지하면서 동일한 floor 결과를
            // 재현해 피격 반응과 피드백을 한 번 발행한다.
            bool hasZeroDamageSnapshot = projectile.Damage == 0;
            var request = new DamageRequest(
                projectile.SourceId,
                target.CombatantId,
                hasZeroDamageSnapshot ? 1 : projectile.Damage,
                hitIndex: projectile.HitIndex,
                attackerDamageMultiplier: hasZeroDamageSnapshot
                    ? StatusEffects.SlowMultiplier
                    : 1f);
            _damageResolver.Resolve(
                request,
                target.State,
                FindProjectileSourceState(projectile));

            // 둔화 몹 탄환: 피해 해결 후 생존한 대상에게 둔화를 적용한다 (방어도로 막혀도 명중은 명중).
            if (projectile.SlowTurnsOnHit > 0 && !target.State.IsDead)
            {
                StatusEffects.ApplySlow(
                    target.State,
                    projectile.SlowTurnsOnHit,
                    projectile.SourceId);
            }
            // 승리 감지는 RoomBattleTracker, 패배 감지는 PlayerState.OnDied가 담당한다.
        }

        private CombatantState FindProjectileSourceState(Projectile projectile)
        {
            if (projectile.Team == ProjectileTeam.Player)
            {
                return _playerState;
            }

            if (Context == null)
            {
                return null;
            }

            for (int index = 0; index < Context.EnemyStates.Count; index++)
            {
                EnemyState enemy = Context.EnemyStates[index];
                if (enemy.EnemyId == projectile.SourceId)
                {
                    return enemy;
                }
            }

            return null;
        }

        private void HandleRoomEntered(Room room)
        {
            if (_activeRoom != null || _playerState.IsDead)
            {
                return;
            }

            IsTerminalSimulationLatched = false;
            _activeRoom = room;
            if (TryStartPreparedEncounter(room))
            {
                return;
            }

            StartLegacyEncounter(room);
            Debug.Log($"[ActionBattleController] {room.name} 전투 시작 — 문 폐쇄");
        }

        private void HandleTrackedEnemyDied()
        {
            if (_activeRoom == null || _tracker == null)
            {
                return;
            }

            if (!_usesPreparedBatches)
            {
                HandleLegacyReinforcement();
                return;
            }

            bool isActionMode = Context != null
                && Context.CurrentBattleMode == BattleMode.ActionMode;
            bool becameEligible = _reinforcementState != null
                && _reinforcementState.HandleEnemyDeath(
                    _tracker.AliveEnemyCount,
                    isActionMode);
            if (isActionMode && (becameEligible
                || _reinforcementState.State == RoomReinforcementState.PendingPlacement))
            {
                TrySpawnPendingReinforcement();
            }
        }

        private void HandleClassifiedEnemyDied(EnemyState enemy, RunEnemyScoreClass scoreClass)
        {
            RunProgress.TryRecordEnemyKill(
                RunProgress.CurrentRunGeneration,
                RunProgress.CurrentFloor,
                enemy,
                scoreClass);
        }

        private void HandleLegacyReinforcement()
        {
            if (_reinforcementSpawned)
            {
                return;
            }

            IReadOnlyList<EnemyState> reinforcements = _activeRoom.ActivateReinforcements(
                _player.transform,
                _enemyProjectilePool,
                this);
            if (reinforcements.Count == 0)
            {
                return;
            }

            _reinforcementSpawned = true;
            for (int i = 0; i < reinforcements.Count; i++)
            {
                Context.RegisterEnemy(reinforcements[i]);
                _tracker.Register(reinforcements[i]);
            }
        }

        /// <summary>
        /// Called after card cleanup has fully restored ActionMode. Duplicate
        /// notifications can expose at most one pending wave.
        /// </summary>
        public void NotifyActionModeResumed()
        {
            if (!_usesPreparedBatches
                || _reinforcementState == null
                || Context == null
                || Context.CurrentBattleMode != BattleMode.ActionMode)
            {
                return;
            }

            if (_reinforcementState.HandleActionModeResumed()
                || _reinforcementState.State == RoomReinforcementState.PendingPlacement)
            {
                TrySpawnPendingReinforcement();
            }
        }

        private bool TryStartPreparedEncounter(Room room)
        {
            if (room.PlannedWaveCount == 0)
            {
                return false;
            }

            if (!room.PrepareInitialBatch(
                    _player.transform,
                    _enemyProjectilePool,
                    this,
                    out Room.PreparedEnemyBatch batch,
                    out Room.BatchPreparationFailure failure))
            {
                // ConfigureProceduralCombat is the legacy compatibility path and
                // intentionally has no geometry/tuning batch configuration.
                if (failure.Stage == "configuration")
                {
                    return false;
                }

                Debug.LogError(FormatBatchFailure(room, 0, failure), room);
                _activeRoom = null;
                return true;
            }

            RoomBattleTracker tracker = null;
            BattleContext context = null;
            try
            {
                if (!IsValidInitialBatch(batch.States))
                {
                    throw new InvalidOperationException(
                        "The prepared initial enemy batch failed shared registry preflight.");
                }

                int plannedReinforcementWaves = Math.Max(0, room.PlannedWaveCount - 1);
                tracker = new RoomBattleTracker(
                    batch.States,
                    room.PlannedReinforcementEnemyCount,
                    room.RunEnemyScoreClass);
                context = new BattleContext(_playerState, batch.States);
                context.AttachBattleCompletionGate(tracker);
                room.CommitActivation(batch);

                Context = context;
                _tracker = tracker;
                _usesPreparedBatches = true;
                _reinforcementSpawned = false;
                _reinforcementState = new RoomReinforcementStateMachine(
                    plannedReinforcementWaves,
                    room.ReinforcementTriggerAliveCount);
                InitializeEncounterRuntime();
                Debug.Log($"[ActionBattleController] {room.name} 전투 시작 — 문 폐쇄");
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, room);
                context?.DetachBattleCompletionGate(tracker);
                tracker?.Dispose();
                room.Rollback(batch);
                Context = null;
                _activeRoom = null;
                _usesPreparedBatches = false;
                _reinforcementState = null;
                return true;
            }
        }

        private void StartLegacyEncounter(Room room)
        {
            IReadOnlyList<EnemyState> enemyStates = room.Activate(
                _player.transform,
                _enemyProjectilePool,
                this);
            Context = new BattleContext(_playerState, enemyStates);
            _tracker = new RoomBattleTracker(enemyStates, 0, room.RunEnemyScoreClass);
            _usesPreparedBatches = false;
            _reinforcementState = null;
            _reinforcementSpawned = false;
            InitializeEncounterRuntime();
        }

        private void InitializeEncounterRuntime()
        {
            Context.CurrentBattleMode = BattleMode.ActionMode;
            Context.GrantCardModeCooldownBypass();
            _tracker.OnEnemyDied += HandleTrackedEnemyDied;
            _tracker.OnClassifiedEnemyDied += HandleClassifiedEnemyDied;
            _tracker.OnAllEnemiesDead += HandleRoomCleared;
            _reinforcementRetryElapsed = 0f;
            CaptureReinforcementPlayerCell();
        }

        private void TrySpawnPendingReinforcement()
        {
            if (_reinforcementState == null
                || _activeRoom == null
                || _tracker == null
                || Context == null
                || Context.CurrentBattleMode != BattleMode.ActionMode)
            {
                return;
            }

            bool attemptStarted = _reinforcementState.BeginSpawnAttempt()
                || _reinforcementState.RetryPlacement();
            if (!attemptStarted)
            {
                return;
            }

            int waveIndex = _activeRoom.CommittedWaveCount;
            if (!_activeRoom.PrepareReinforcementBatch(
                    waveIndex,
                    _player.transform,
                    _enemyProjectilePool,
                    this,
                    out Room.PreparedEnemyBatch batch,
                    out Room.BatchPreparationFailure failure))
            {
                bool retryable = failure.Stage == "compatible-spacing";
                _reinforcementState.CompleteSpawnAttempt(
                    retryable
                        ? ReinforcementSpawnOutcome.PlacementUnavailable
                        : ReinforcementSpawnOutcome.FatalFailure);
                if (!retryable)
                {
                    Debug.LogError(FormatBatchFailure(_activeRoom, waveIndex, failure), _activeRoom);
                }
                ResetReinforcementRetryClock();
                return;
            }

            bool trackerRegistered = false;
            bool contextRegistered = false;
            try
            {
                if (!_tracker.CanRegisterBatch(batch.States)
                    || !Context.CanRegisterEnemies(batch.States))
                {
                    throw new InvalidOperationException(
                        "The reinforcement batch failed shared registry preflight.");
                }

                trackerRegistered = _tracker.TryRegisterBatch(batch.States);
                if (!trackerRegistered)
                {
                    throw new InvalidOperationException(
                        "The tracker rejected a preflighted reinforcement batch.");
                }

                contextRegistered = Context.TryRegisterEnemies(batch.States);
                if (!contextRegistered)
                {
                    throw new InvalidOperationException(
                        "The battle context rejected a preflighted reinforcement batch.");
                }

                _activeRoom.CommitReinforcement(batch);
                _tracker.ConsumePlannedEnemies(batch.States.Count);
                _reinforcementState.CompleteSpawnAttempt(
                    ReinforcementSpawnOutcome.Committed);
                ResetReinforcementRetryClock();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, _activeRoom);
                if (contextRegistered)
                {
                    Context.TryUnregisterEnemies(batch.States);
                }
                if (trackerRegistered)
                {
                    _tracker.TryUnregisterBatch(batch.States);
                }
                _activeRoom.Rollback(batch);
                _reinforcementState.CompleteSpawnAttempt(
                    ReinforcementSpawnOutcome.FatalFailure);
                _activeRoom.NotifyBatchCommitFailure(batch.States.Count);
            }
        }

        private void UpdatePendingReinforcementRetry(float deltaSeconds, bool isPaused)
        {
            if (isPaused
                || !_usesPreparedBatches
                || _reinforcementState == null
                || _reinforcementState.State != RoomReinforcementState.PendingPlacement
                || Context == null
                || Context.CurrentBattleMode != BattleMode.ActionMode)
            {
                return;
            }

            Vector2Int currentCell = CurrentPlayerCell();
            if (!_hasReinforcementPlayerCell || currentCell != _lastReinforcementPlayerCell)
            {
                _lastReinforcementPlayerCell = currentCell;
                _hasReinforcementPlayerCell = true;
                _reinforcementRetryElapsed = 0f;
                TrySpawnPendingReinforcement();
                return;
            }

            _reinforcementRetryElapsed += Mathf.Max(0f, deltaSeconds);
            if (_reinforcementRetryElapsed < _activeRoom.PendingPlacementRetrySeconds)
            {
                return;
            }

            _reinforcementRetryElapsed = 0f;
            TrySpawnPendingReinforcement();
        }

        private void ResetReinforcementRetryClock()
        {
            _reinforcementRetryElapsed = 0f;
            CaptureReinforcementPlayerCell();
        }

        private void CaptureReinforcementPlayerCell()
        {
            if (_player == null)
            {
                _hasReinforcementPlayerCell = false;
                return;
            }

            _lastReinforcementPlayerCell = CurrentPlayerCell();
            _hasReinforcementPlayerCell = true;
        }

        private Vector2Int CurrentPlayerCell()
        {
            Vector3 position = _player.transform.position;
            return new Vector2Int(
                Mathf.FloorToInt(position.x),
                Mathf.FloorToInt(position.y));
        }

        private static bool IsValidInitialBatch(IReadOnlyList<EnemyState> states)
        {
            if (states == null || states.Count == 0)
            {
                return false;
            }

            var unique = new HashSet<EnemyState>();
            for (int index = 0; index < states.Count; index++)
            {
                EnemyState state = states[index];
                if (state == null || state.IsDead || !unique.Add(state))
                {
                    return false;
                }
            }

            return true;
        }

        private static string FormatBatchFailure(
            Room room,
            int waveIndex,
            Room.BatchPreparationFailure failure) =>
            $"room-wave-materialization-failed: room={room.name}; wave={waveIndex}; "
            + $"stage={failure.Stage}; required={failure.Required}; "
            + $"available={failure.Available}; compatible={failure.Compatible}.";

        private void HandleRoomCleared()
        {
            Context?.EvaluateBattleResult();
            LatchTerminalSimulation(releaseProjectiles: false);
            ReleaseEncounterTracking();

            // 클리어 시 활성 탄환은 즉시 회수하지 않는다 — 수명·비행 거리·벽 충돌로 자연 소멸시켜
            // 마지막 적 처치 순간 탄막이 뚝 끊기는 어색함을 없앤다 (일괄 회수는 패배 시에만).
            Room cleared = _activeRoom;
            _activeRoom = null;
            LastClearedRoom = cleared;
            cleared.MarkCleared();

            Debug.Log($"[ActionBattleController] {cleared.name} 클리어 — 문 개방");
            OnRoomCleared?.Invoke(Context);
        }

        /// <summary>
        /// Atomically stops action simulation and optionally clears live projectiles.
        /// Repeated calls are harmless.
        /// </summary>
        public void LatchTerminalSimulation(bool releaseProjectiles = true)
        {
            if (IsTerminalSimulationLatched)
            {
                return;
            }

            IsTerminalSimulationLatched = true;
            if (Context != null)
            {
                Context.CurrentBattleMode = BattleMode.BattleResolving;
            }

            if (releaseProjectiles)
            {
                _playerProjectilePool?.ReleaseAll();
                _enemyProjectilePool?.ReleaseAll();
            }
        }

        /// <summary>
        /// 무기를 등록·장착하고 액션 전투 실체(WeaponRuntime·HUD·비주얼)까지 교체한다
        /// (총기 보상 — CONTENT_DATA 9.2). 새 무기는 가득 찬 탄창으로 시작한다.
        /// </summary>
        public bool TryEquipWeapon(WeaponData data)
        {
            if (data == null || _player == null)
            {
                return false;
            }

            if (!_weaponInventory.TryRegisterAndEquip(data.Id))
            {
                Debug.LogError($"[ActionBattleController] 무기 장착 실패: '{data.Id}'", this);
                return false;
            }

            var runtime = new WeaponRuntime(data.ToStats());
            WatchAmmoDepletion(runtime);
            _player.ReplaceWeapon(runtime);
            if (_hud != null)
            {
                _hud.SetAmmoProfile(data.Id);
                _hud.Bind(_playerState, runtime);
            }

            _soldierAimVisual?.TryApplyDebugWeapon(data.Id);
            ApplyProjectileVisualFor(data);
            Debug.Log($"[ActionBattleController] 무기 장착: {data.DisplayName} ({data.Id})");
            return true;
        }

        /// <summary>
        /// 장착 무기의 탄약 전량 소진(탄창+예비 0)을 감시한다. 소진 시 즉시 교체하지 않고
        /// 플래그만 세운다 — TryFire 이벤트 중 무기를 바꾸면 마지막 탄이 새 무기 수치로 나간다.
        /// </summary>
        private void WatchAmmoDepletion(WeaponRuntime weapon)
        {
            if (_watchedWeapon != null)
            {
                _watchedWeapon.OnAmmoChanged -= HandleWatchedAmmoChanged;
            }

            _watchedWeapon = weapon;
            if (weapon == null)
            {
                return;
            }

            weapon.OnAmmoChanged += HandleWatchedAmmoChanged;

            // 층 이월 복원 등으로 이미 빈 상태로 시작할 수 있다
            if (weapon.CurrentMagazineAmmo == 0 && weapon.CurrentReserveAmmo == 0)
            {
                _handgunFallbackPending = true;
            }
        }

        private void HandleWatchedAmmoChanged(AmmoChangedEventArgs args)
        {
            if (args.MagazineAmmo == 0 && args.ReserveAmmo == 0)
            {
                _handgunFallbackPending = true;
            }
        }

        /// <summary>
        /// 탄약을 다 쓴 무기를 기본 권총(weapon.handgun)으로 강제 전환한다.
        /// 액션 모드가 아니면 플래그를 유지해 액션 복귀 시점에 처리한다.
        /// </summary>
        private void ProcessHandgunFallback()
        {
            if (!_handgunFallbackPending
                || IsTerminalSimulationLatched
                || (Context != null && Context.CurrentBattleMode != BattleMode.ActionMode))
            {
                return;
            }

            WeaponData handgun = FindWeaponData(StandardWeaponIds.Handgun);
            if (handgun == null)
            {
                _handgunFallbackPending = false;
                Debug.LogWarning(
                    "[ActionBattleController] 탄약 소진 폴백 실패 — 카탈로그에 권총"
                    + $"({StandardWeaponIds.Handgun})이 없습니다", this);
                return;
            }

            // 권총 자신이 소진된 경우에도 같은 경로로 재장착되어 만충(탄창 12 + 예비 999)으로
            // 돌아온다 — 권총은 사실상 무한 최후 수단이다.
            bool isHandgunRefill = string.Equals(
                _weaponInventory.EquippedWeaponId,
                StandardWeaponIds.Handgun,
                StringComparison.Ordinal);
            _handgunFallbackPending = false;
            Debug.Log(isHandgunRefill
                ? "[ActionBattleController] 권총 탄약 소진 — 999발로 재충전합니다"
                : "[ActionBattleController] 탄약 전량 소진 — 기본 권총으로 전환합니다");
            TryEquipWeapon(handgun);
        }

        /// <summary>무기 데이터에 정의된 투사체 외형 적용 — 프레임이 비어 있으면 기본 탄환 외형.</summary>
        private void ApplyProjectileVisualFor(WeaponData data)
        {
            _player.SetProjectileVisualStyle(data != null ? data.ProjectileVisual : null);
        }

        /// <summary>카탈로그에서 ID로 무기 데이터를 찾는다. 없으면 null.</summary>
        public WeaponData FindWeaponData(string weaponId)
        {
            if (_weaponCatalog == null || string.IsNullOrEmpty(weaponId))
            {
                return null;
            }

            for (int i = 0; i < _weaponCatalog.Length; i++)
            {
                if (_weaponCatalog[i] != null
                    && string.Equals(_weaponCatalog[i].Id, weaponId, StringComparison.Ordinal))
                {
                    return _weaponCatalog[i];
                }
            }

            return null;
        }

        private void HandlePlayerDied()
        {
            if (_defeatAnnounced)
            {
                return;
            }

            _defeatAnnounced = true;
            Context?.EvaluateBattleResult();
            _tracker?.FlushDefeatedEnemiesForTerminalResult();
            LatchTerminalSimulation();
            ReleaseEncounterTracking();

            Debug.Log("[ActionBattleController] 게임 오버 (Defeat)");
            OnDefeated?.Invoke();
        }

        private void ReleaseEncounterTracking()
        {
            _reinforcementState?.Cancel();
            _reinforcementState = null;
            _usesPreparedBatches = false;
            _reinforcementRetryElapsed = 0f;
            _hasReinforcementPlayerCell = false;

            if (_tracker == null)
            {
                return;
            }

            _tracker.OnEnemyDied -= HandleTrackedEnemyDied;
            _tracker.OnClassifiedEnemyDied -= HandleClassifiedEnemyDied;
            _tracker.OnAllEnemiesDead -= HandleRoomCleared;
            Context?.DetachBattleCompletionGate(_tracker);
            _tracker.Dispose();
            _tracker = null;
        }
    }
}
