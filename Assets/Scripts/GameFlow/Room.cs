using System;
using System.Collections.Generic;
using Game.ActionMode;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Pooling;
using Game.GameFlow.ProceduralLevel;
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

        private EnemyController[] _proceduralInitialEnemyPrefabs;
        private EnemyController[][] _proceduralWaves = Array.Empty<EnemyController[]>();
        private bool _proceduralCombatConfigured;
        private RunEnemyScoreClass _runEnemyScoreClass = RunEnemyScoreClass.Normal;
        private int _committedWaveCount;
        private int _reinforcementTriggerAliveCount;
        private bool _hasBeenExplored;
        [NonSerialized]
        private Func<Room, bool> _proceduralEntryAuthorization;
        private IReadOnlyCollection<DungeonCell> _walkableCells = Array.Empty<DungeonCell>();
        private IReadOnlyCollection<DungeonCell> _wallAndPitCells = Array.Empty<DungeonCell>();
        private IReadOnlyCollection<DungeonCell> _doorCells = Array.Empty<DungeonCell>();
        private IReadOnlyCollection<DungeonCell> _interactionCells = Array.Empty<DungeonCell>();
        private NormalEnemyEncounterTuning _encounterTuning;
        private long _dungeonSeed;
        private string _stableRoomId;
        private int _proceduralSpawnSequence;
        private Vector2[] _proceduralInitialSpawnAnchors = Array.Empty<Vector2>();
        private Vector2[] _proceduralReinforcementSpawnAnchors = Array.Empty<Vector2>();
#if UNITY_INCLUDE_TESTS
        private Func<EnemyController, Vector3, Transform, EnemyController> _instantiateForTests;
        private Action<EnemyController, EnemyState, Transform, ProjectilePool, IProjectileHitSink, float> _initializeForTests;
#endif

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

        public RunEnemyScoreClass RunEnemyScoreClass => _isBossRoom
            ? RunEnemyScoreClass.Boss
            : _runEnemyScoreClass;

        public bool IsCleared { get; private set; }

        public bool IsActivated { get; private set; }

        public bool HasPlannedReinforcements =>
            _proceduralWaves != null
            && _proceduralWaves.Length > Math.Max(1, _committedWaveCount);

        public int PlannedWaveCount => _proceduralWaves?.Length ?? 0;
        public int CommittedWaveCount => _committedWaveCount;
        public int ReinforcementTriggerAliveCount => _reinforcementTriggerAliveCount;
        public int PlannedReinforcementEnemyCount
        {
            get
            {
                int count = 0;
                for (int waveIndex = 1; _proceduralWaves != null && waveIndex < _proceduralWaves.Length; waveIndex++)
                {
                    count += _proceduralWaves[waveIndex]?.Length ?? 0;
                }

                return count;
            }
        }

        public float PendingPlacementRetrySeconds =>
            _encounterTuning?.PendingPlacementRetrySeconds ?? 0.25f;

        public sealed class PreparedEnemyBatch
        {
            internal PreparedEnemyBatch(Room owner, int waveIndex, List<EnemyController> enemies, List<EnemyState> states)
            {
                Owner = owner;
                WaveIndex = waveIndex;
                Enemies = enemies.AsReadOnly();
                States = states.AsReadOnly();
                MutableEnemies = enemies;
                IsPending = true;
            }

            internal List<EnemyController> MutableEnemies { get; }
            internal Room Owner { get; }
            public int WaveIndex { get; }
            public IReadOnlyList<EnemyController> Enemies { get; }
            public IReadOnlyList<EnemyState> States { get; }
            public bool IsPending { get; internal set; }
        }

        public readonly struct BatchPreparationFailure
        {
            public BatchPreparationFailure(string stage, int required, int available, int compatible)
            {
                Stage = stage;
                Required = required;
                Available = available;
                Compatible = compatible;
            }

            public string Stage { get; }
            public int Required { get; }
            public int Available { get; }
            public int Compatible { get; }
        }

        public event Action<Room> OnPlayerExplored;

        public event Action<Room> OnPlayerVisited;

        public event Action<Room, BatchPreparationFailure> OnBatchPreparationFailed;

        public void NotifyBatchCommitFailure(int requiredEnemyCount)
        {
            var failure = new BatchPreparationFailure(
                "registry-or-commit",
                Math.Max(0, requiredEnemyCount),
                0,
                0);
            OnBatchPreparationFailed?.Invoke(this, failure);
        }

        /// <summary>
        /// Configures a combat room created by the procedural floor coordinator.
        /// The coordinator supplies existing enemy prefabs; this room remains the
        /// sole owner of their runtime spawn and initialization lifecycle.
        /// </summary>
        public void ConfigureProceduralCombat(
            EnemyController[] initialEnemyPrefabs,
            EnemyController[] reinforcementEnemyPrefabs,
            bool isBossRoom,
            RunEnemyScoreClass runEnemyScoreClass = RunEnemyScoreClass.Normal)
        {
            if (initialEnemyPrefabs == null || initialEnemyPrefabs.Length == 0)
            {
                throw new ArgumentException(
                    "A procedural combat room requires at least one initial enemy prefab.",
                    nameof(initialEnemyPrefabs));
            }

            _proceduralInitialEnemyPrefabs = (EnemyController[])initialEnemyPrefabs.Clone();
            _proceduralWaves = reinforcementEnemyPrefabs != null && reinforcementEnemyPrefabs.Length > 0
                ? new[] { _proceduralInitialEnemyPrefabs, (EnemyController[])reinforcementEnemyPrefabs.Clone() }
                : new[] { _proceduralInitialEnemyPrefabs };
            _proceduralCombatConfigured = true;
            _committedWaveCount = 0;
            _reinforcementTriggerAliveCount = _proceduralInitialEnemyPrefabs.Length / 2;
            _proceduralSpawnSequence = 0;
            _isBossRoom = isBossRoom;
            _runEnemyScoreClass = isBossRoom ? RunEnemyScoreClass.Boss : runEnemyScoreClass;
            IsCleared = false;
            IsActivated = false;
            SetDoorsActive(false);
        }

        public void ConfigureProceduralEncounter(
            IReadOnlyList<EnemyController[]> orderedWaves,
            DungeonRoomGeometryPlan geometry,
            NormalEnemyEncounterTuning tuning,
            long dungeonSeed,
            string stableRoomId,
            bool isBossRoom = false,
            int reinforcementTriggerAliveCount = -1,
            RunEnemyScoreClass runEnemyScoreClass = RunEnemyScoreClass.Normal)
        {
            if (orderedWaves == null || orderedWaves.Count == 0) throw new ArgumentException("At least one wave is required.", nameof(orderedWaves));
            if (geometry == null) throw new ArgumentNullException(nameof(geometry));
            if (string.IsNullOrWhiteSpace(stableRoomId)) throw new ArgumentException("A stable room ID is required.", nameof(stableRoomId));

            _proceduralWaves = new EnemyController[orderedWaves.Count][];
            for (int index = 0; index < orderedWaves.Count; index++)
            {
                if (orderedWaves[index] == null || orderedWaves[index].Length == 0)
                    throw new ArgumentException($"Wave {index} is empty.", nameof(orderedWaves));
                _proceduralWaves[index] = (EnemyController[])orderedWaves[index].Clone();
            }

            _proceduralInitialEnemyPrefabs = _proceduralWaves[0];
            _reinforcementTriggerAliveCount = reinforcementTriggerAliveCount >= 0
                ? reinforcementTriggerAliveCount
                : _proceduralInitialEnemyPrefabs.Length / 2;
            if (_reinforcementTriggerAliveCount > _proceduralInitialEnemyPrefabs.Length)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(reinforcementTriggerAliveCount),
                    "The reinforcement trigger cannot exceed the initial wave size.");
            }
            _walkableCells = geometry.WalkableCells;
            _wallAndPitCells = geometry.StaticWallAndPitCells;
            _doorCells = geometry.DoorEntranceCells;
            _interactionCells = geometry.InteractionCells;
            _encounterTuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            _dungeonSeed = dungeonSeed;
            _stableRoomId = stableRoomId;
            _proceduralCombatConfigured = true;
            _committedWaveCount = 0;
            _isBossRoom = isBossRoom;
            _runEnemyScoreClass = isBossRoom ? RunEnemyScoreClass.Boss : runEnemyScoreClass;
            IsCleared = false;
            IsActivated = false;
            _activeEnemies = null;
            SetDoorsActive(false);
        }

        /// <summary>
        /// Supplies the physical blockers created with a runtime room shell. Door
        /// locking remains controlled only by this room's combat lifecycle.
        /// </summary>
        public void ConfigureProceduralDoors(GameObject[] doors)
        {
            _doors = doors ?? Array.Empty<GameObject>();
            SetDoorsActive(false);
        }

        internal void ConfigureProceduralEntryAuthorization(Func<Room, bool> authorizeEntry)
        {
            _proceduralEntryAuthorization = authorizeEntry;
        }

        public void ConfigureProceduralSpawnAnchors(
            Vector2[] initialSpawnAnchors,
            Vector2[] reinforcementSpawnAnchors)
        {
            // Compatibility seam only. Normal procedural enemies use geometry placement.
            _proceduralInitialSpawnAnchors = initialSpawnAnchors != null
                ? (Vector2[])initialSpawnAnchors.Clone()
                : Array.Empty<Vector2>();
            _proceduralReinforcementSpawnAnchors = reinforcementSpawnAnchors != null
                ? (Vector2[])reinforcementSpawnAnchors.Clone()
                : Array.Empty<Vector2>();
        }

#if UNITY_INCLUDE_TESTS
        public void ConfigureBatchFactoriesForTests(
            Func<EnemyController, Vector3, Transform, EnemyController> instantiate,
            Action<EnemyController, EnemyState, Transform, ProjectilePool, IProjectileHitSink, float> initialize)
        {
            _instantiateForTests = instantiate;
            _initializeForTests = initialize;
        }
#endif

        /// <summary>
        /// Sets the entry trigger to the generated room shell, so crossing any
        /// unlocked cardinal doorway counts as entering this combat room.
        /// </summary>
        public void ConfigureProceduralBounds(Vector2 size)
        {
            if (size.x <= 0f || size.y <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(size));
            }

            BoxCollider2D trigger = GetComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = size;
        }

        public void UseProceduralEntryRelays()
        {
            GetComponent<BoxCollider2D>().enabled = false;
        }

        /// <summary>미클리어 방에 플레이어가 진입했을 때 1회 발생.</summary>
        public event Action<Room> OnPlayerEntered;

        /// <summary>방이 클리어 처리될 때 발생 — 층 포탈(FloorPortal) 등 진행 요소가 구독한다.</summary>
        public event Action<Room> OnCleared;

        private void Awake()
        {
            GetComponent<BoxCollider2D>().isTrigger = true;

            // 스폰 지점이 있는 방은 Awake 시점에 _enemies가 비어 있어도 클리어 상태가 아니다.
            if (!_proceduralCombatConfigured
                && (_enemies == null || _enemies.Length == 0)
                && (_spawnPoints == null || _spawnPoints.Length == 0))
            {
                IsCleared = true;
            }

            SetDoorsActive(false);   // 시작 상태: 문 열림

            // 환경 데코(프랍·먼지·횃불, 표현 전용)를 런타임 부착한다 — 씬 배선 불필요
            RoomDecorVisual.Attach(this);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            NotifyProceduralEntry(other);
        }

        internal void NotifyProceduralEntry(Collider2D other)
        {
            // State가 null이면 아직 바인딩 전 — 방 안에 서 있는 이동형 적(Rigidbody2D 보유)이
            // 시작 시 자기 방 트리거를 발동시키는 오입장을 막는다. 플레이어는 Start에서 바인딩된다.
            if (!other.TryGetComponent<CombatantBinder>(out CombatantBinder binder) ||
                binder.State == null ||
                binder.State.IsDead ||
                binder.Team != ProjectileTeam.Player)
            {
                return;
            }

            if (_proceduralCombatConfigured
                && (_proceduralEntryAuthorization == null || !_proceduralEntryAuthorization(this)))
            {
                return;
            }

            if (!_hasBeenExplored)
            {
                _hasBeenExplored = true;
                OnPlayerExplored?.Invoke(this);
            }

            OnPlayerVisited?.Invoke(this);

            if (IsCleared || IsActivated)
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
            if (_proceduralCombatConfigured && _encounterTuning != null)
            {
                if (!PrepareInitialBatch(playerTransform, enemyProjectilePool, hitSink, out PreparedEnemyBatch batch, out BatchPreparationFailure failure))
                {
                    throw new InvalidOperationException($"room-wave-materialization-failed: room={_stableRoomId}; wave=0; stage={failure.Stage}; required={failure.Required}; available={failure.Available}; compatible={failure.Compatible}.");
                }

                CommitActivation(batch);
                return batch.States;
            }

            ValidateLegacyContent();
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

            if (_proceduralCombatConfigured)
            {
                _committedWaveCount = 1;
            }
            return states;
        }

        /// <summary>
        /// 전투 참가 적 목록을 확정한다: 미리 배치된 적 + 스폰 지점에서 소환한 적.
        /// 확정 이후 Enemies는 이 목록을 반환하므로 대상 선택이 소환된 적도 포함한다.
        /// </summary>
        /// <summary>
        /// Spawns the single planned reinforcement wave for this active room.
        /// </summary>
        public IReadOnlyList<EnemyState> ActivateReinforcements(
            Transform playerTransform,
            ProjectilePool enemyProjectilePool,
            IProjectileHitSink hitSink)
        {
            if (!IsActivated || !HasPlannedReinforcements)
            {
                return Array.Empty<EnemyState>();
            }

            if (_encounterTuning == null)
            {
                EnemyController[] prefabs = _proceduralWaves[_committedWaveCount];
                var states = new List<EnemyState>(prefabs.Length);
                for (int index = 0; index < prefabs.Length; index++)
                {
                    EnemyController spawned = SpawnProceduralEnemy(prefabs[index], reinforcement: true);
                    _activeEnemies.Add(spawned);
                    states.Add(InitializeEnemy(
                        spawned,
                        _activeEnemies.Count - 1,
                        playerTransform,
                        enemyProjectilePool,
                        hitSink));
                }

                _committedWaveCount++;
                return states;
            }

            if (!PrepareReinforcementBatch(_committedWaveCount, playerTransform, enemyProjectilePool, hitSink, out PreparedEnemyBatch batch, out _))
                return Array.Empty<EnemyState>();
            CommitReinforcement(batch);
            return batch.States;
        }

        public bool PrepareInitialBatch(
            Transform playerTransform,
            ProjectilePool enemyProjectilePool,
            IProjectileHitSink hitSink,
            out PreparedEnemyBatch batch,
            out BatchPreparationFailure failure) =>
            PrepareWaveBatch(0, playerTransform, enemyProjectilePool, hitSink, out batch, out failure);

        public bool CanPrepareInitialBatch(Transform playerTransform, out BatchPreparationFailure failure)
        {
            if (!_proceduralCombatConfigured || _encounterTuning == null || _proceduralWaves.Length == 0)
            {
                failure = new BatchPreparationFailure("configuration", 0, 0, 0);
                return false;
            }

            EnemyController[] prefabs = _proceduralWaves[0];
            if (!TryPreflight(prefabs, out string contentStage))
            {
                failure = new BatchPreparationFailure(contentStage, prefabs.Length, 0, 0);
                return false;
            }

            DungeonCell? playerCell = playerTransform != null
                ? new DungeonCell(Mathf.FloorToInt(playerTransform.position.x), Mathf.FloorToInt(playerTransform.position.y))
                : (DungeonCell?)null;
            if (!EnemySpawnPlacementPolicy.TryPlaceWave(
                    _walkableCells, _wallAndPitCells, _doorCells, _interactionCells,
                    playerCell, Array.Empty<DungeonCell>(), prefabs.Length, _dungeonSeed,
                    _stableRoomId, 0, _encounterTuning, out _, out EnemySpawnPlacementFailure placementFailure))
            {
                failure = new BatchPreparationFailure(placementFailure.Stage, placementFailure.RequestedCount, placementFailure.ValidCandidateCount, placementFailure.CompatiblePlacementCount);
                return false;
            }

            failure = default;
            return true;
        }

        public bool PrepareReinforcementBatch(
            int waveIndex,
            Transform playerTransform,
            ProjectilePool enemyProjectilePool,
            IProjectileHitSink hitSink,
            out PreparedEnemyBatch batch,
            out BatchPreparationFailure failure) =>
            PrepareWaveBatch(waveIndex, playerTransform, enemyProjectilePool, hitSink, out batch, out failure);

        public void CommitActivation(PreparedEnemyBatch batch)
        {
            ValidatePendingBatch(batch, expectedWaveIndex: 0);
            _activeEnemies = new List<EnemyController>(batch.MutableEnemies);
            _committedWaveCount = 1;
            IsActivated = true;
            SetDoorsActive(true);
            batch.IsPending = false;
        }

        public void CommitReinforcement(PreparedEnemyBatch batch)
        {
            ValidatePendingBatch(batch, _committedWaveCount);
            if (!IsActivated) throw new InvalidOperationException("The room must be active before reinforcement commit.");
            _activeEnemies.AddRange(batch.MutableEnemies);
            _committedWaveCount++;
            batch.IsPending = false;
        }

        public void Rollback(PreparedEnemyBatch batch)
        {
            if (batch == null || !batch.IsPending) return;
            if (!ReferenceEquals(batch.Owner, this)) throw new InvalidOperationException("The enemy batch belongs to a different room.");
            DestroySpawned(batch.MutableEnemies);
            batch.IsPending = false;
        }

        private bool PrepareWaveBatch(
            int waveIndex,
            Transform playerTransform,
            ProjectilePool enemyProjectilePool,
            IProjectileHitSink hitSink,
            out PreparedEnemyBatch batch,
            out BatchPreparationFailure failure)
        {
            batch = null;
            if (!_proceduralCombatConfigured || _encounterTuning == null || waveIndex < 0 || waveIndex >= _proceduralWaves.Length)
            {
                failure = new BatchPreparationFailure("configuration", 0, 0, 0);
                OnBatchPreparationFailed?.Invoke(this, failure);
                return false;
            }

            EnemyController[] prefabs = _proceduralWaves[waveIndex];
            if (!TryPreflight(prefabs, out string contentStage))
            {
                failure = new BatchPreparationFailure(contentStage, prefabs.Length, 0, 0);
                OnBatchPreparationFailed?.Invoke(this, failure);
                return false;
            }

            DungeonCell? playerCell = playerTransform != null
                ? new DungeonCell(Mathf.FloorToInt(playerTransform.position.x), Mathf.FloorToInt(playerTransform.position.y))
                : (DungeonCell?)null;
            var occupied = new List<DungeonCell>();
            if (_activeEnemies != null)
            {
                foreach (EnemyController enemy in _activeEnemies)
                {
                    if (enemy != null && enemy.State != null && !enemy.State.IsDead)
                        occupied.Add(new DungeonCell(Mathf.FloorToInt(enemy.transform.position.x), Mathf.FloorToInt(enemy.transform.position.y)));
                }
            }

            if (!EnemySpawnPlacementPolicy.TryPlaceWave(
                    _walkableCells, _wallAndPitCells, _doorCells, _interactionCells,
                    playerCell, occupied, prefabs.Length, _dungeonSeed, _stableRoomId,
                    waveIndex, _encounterTuning, out IReadOnlyList<DungeonCell> placements,
                    out EnemySpawnPlacementFailure placementFailure))
            {
                failure = new BatchPreparationFailure(placementFailure.Stage, placementFailure.RequestedCount, placementFailure.ValidCandidateCount, placementFailure.CompatiblePlacementCount);
                OnBatchPreparationFailed?.Invoke(this, failure);
                return false;
            }

            var spawned = new List<EnemyController>(prefabs.Length);
            var states = new List<EnemyState>(prefabs.Length);
            try
            {
                for (int index = 0; index < prefabs.Length; index++)
                {
                    Vector3 position = ProceduralGeometryProjection.CellCenter(placements[index]);
                    EnemyController enemy = InstantiateEnemy(prefabs[index], position);
                    spawned.Add(enemy);
                    EnemyData data = enemy.Data;
                    string enemyId = $"{name}:{data.Id}#w{waveIndex}:{index}";
                    var state = new EnemyState(enemyId, data.Id, RunProgress.ScaleEnemyHealth(data.MaxHealth));
                    InitializePreparedEnemy(enemy, state, playerTransform, enemyProjectilePool, hitSink);
                    states.Add(state);
                    if (enemy.TryGetComponent(out CombatantBinder binder)) binder.Bind(enemyId, state, ProjectileTeam.Enemy);
                }
            }
            catch (Exception)
            {
                DestroySpawned(spawned);
                failure = new BatchPreparationFailure("instantiate-or-initialize", prefabs.Length, placements.Count, spawned.Count);
                OnBatchPreparationFailed?.Invoke(this, failure);
                return false;
            }

            batch = new PreparedEnemyBatch(this, waveIndex, spawned, states);
            failure = default;
            return true;
        }

        private List<EnemyController> BuildCombatants()
        {
            int preplacedCount = _enemies != null ? _enemies.Length : 0;
            int spawnPointCount = _spawnPoints != null ? _spawnPoints.Length : 0;
            int proceduralInitialCount = _proceduralInitialEnemyPrefabs != null
                ? _proceduralInitialEnemyPrefabs.Length
                : 0;
            _activeEnemies = new List<EnemyController>(
                preplacedCount + spawnPointCount + proceduralInitialCount);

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

            if (_proceduralCombatConfigured)
            {
                for (int i = 0; i < _proceduralInitialEnemyPrefabs.Length; i++)
                {
                    EnemyController spawned = SpawnProceduralEnemy(
                        _proceduralInitialEnemyPrefabs[i],
                        reinforcement: false);
                    if (spawned != null)
                    {
                        _activeEnemies.Add(spawned);
                    }
                }
            }

            return _activeEnemies;
        }

        private void ValidateLegacyContent()
        {
            if (_enemies != null)
            {
                for (int index = 0; index < _enemies.Length; index++)
                {
                    if (_enemies[index] == null || _enemies[index].Data == null)
                        throw new InvalidOperationException($"Room content preflight failed at preplaced enemy {index}.");
                }
            }

            if (_spawnPoints != null)
            {
                for (int index = 0; index < _spawnPoints.Length; index++)
                {
                    if (_spawnPoints[index] == null || _spawnPoints[index].EnemyPrefab == null)
                        throw new InvalidOperationException($"Room content preflight failed at spawn point {index}.");
                }
            }

            if (_proceduralInitialEnemyPrefabs != null)
            {
                for (int index = 0; index < _proceduralInitialEnemyPrefabs.Length; index++)
                {
                    if (_proceduralInitialEnemyPrefabs[index] == null || _proceduralInitialEnemyPrefabs[index].Data == null)
                        throw new InvalidOperationException($"Room content preflight failed at procedural enemy {index}.");
                }
            }
        }

        /// <summary>방을 클리어 처리하고 문을 연다. 클리어된 방은 다시 잠기지 않는다.</summary>
        private EnemyController SpawnProceduralEnemy(EnemyController prefab, bool reinforcement)
        {
            if (prefab == null)
            {
                Debug.LogError($"[Room] {name} has a null procedural enemy prefab.", this);
                return null;
            }

            int spawnIndex = _proceduralSpawnSequence++;
            Vector2[] anchors = reinforcement
                ? _proceduralReinforcementSpawnAnchors
                : _proceduralInitialSpawnAnchors;
            Vector2 localOffset = anchors.Length > 0
                ? anchors[spawnIndex % anchors.Length]
                : GetProceduralSpawnOffset(spawnIndex);
            Vector3 worldPosition = transform.TransformPoint(localOffset);
            EnemyController spawned = Instantiate(prefab, worldPosition, Quaternion.identity, transform);
            spawned.gameObject.SetActive(true);
            spawned.gameObject.AddComponent<EnemySpawnIntro>();
            return spawned;
        }

        private EnemyState InitializeEnemy(
            EnemyController enemy,
            int enemyIndex,
            Transform playerTransform,
            ProjectilePool enemyProjectilePool,
            IProjectileHitSink hitSink)
        {
            EnemyData data = enemy.Data;
            string enemyId = $"{name}:{data.Id}#{enemyIndex}";
            var state = new EnemyState(
                enemyId,
                data.Id,
                RunProgress.ScaleEnemyHealth(data.MaxHealth));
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

            return state;
        }

        private static Vector2 GetProceduralSpawnOffset(int spawnIndex)
        {
            Vector2[] offsets =
            {
                new Vector2(-3f, 1.5f),
                new Vector2(3f, 1.5f),
                new Vector2(-2.5f, -1.75f),
                new Vector2(2.5f, -1.75f),
                Vector2.zero
            };
            return offsets[spawnIndex % offsets.Length];
        }

        private bool TryPreflight(IReadOnlyList<EnemyController> prefabs, out string stage)
        {
            for (int index = 0; index < prefabs.Count; index++)
            {
                EnemyController prefab = prefabs[index];
                if (prefab == null)
                {
                    stage = $"content-prefab-null[{index}]";
                    return false;
                }

                EnemyData data = prefab.Data;
                if (data == null || string.IsNullOrWhiteSpace(data.Id))
                {
                    stage = $"content-enemy-data[{index}]";
                    return false;
                }

                if (data.ActionList == null || data.ActionList.Length == 0)
                {
                    stage = $"content-action-list[{data.Id}]";
                    return false;
                }

                for (int actionIndex = 0; actionIndex < data.ActionList.Length; actionIndex++)
                {
                    if (data.ActionList[actionIndex] == null)
                    {
                        stage = $"content-action-null[{data.Id}:{actionIndex}]";
                        return false;
                    }
                }

                Collider2D[] colliders = prefab.GetComponentsInChildren<Collider2D>(true);
                if (colliders.Length == 0)
                {
                    stage = $"content-collider-missing[{data.Id}]";
                    return false;
                }

                float radius = 0f;
                for (int colliderIndex = 0; colliderIndex < colliders.Length; colliderIndex++)
                {
                    radius = Mathf.Max(radius, GetColliderRadius(colliders[colliderIndex]));
                }

                if (radius > _encounterTuning.MaximumEnemyRadius + 0.0001f)
                {
                    stage = $"content-collider-radius[{data.Id}:{radius:0.###}]";
                    return false;
                }
            }

            stage = null;
            return true;
        }

        private static float GetColliderRadius(Collider2D collider)
        {
            Vector3 scale = collider.transform.lossyScale;
            float scaleX = Mathf.Abs(scale.x);
            float scaleY = Mathf.Abs(scale.y);
            if (collider is CircleCollider2D circle)
                return circle.radius * Mathf.Max(scaleX, scaleY);
            if (collider is BoxCollider2D box)
                return Mathf.Max(box.size.x * scaleX, box.size.y * scaleY) * 0.5f;
            if (collider is CapsuleCollider2D capsule)
                return Mathf.Max(capsule.size.x * scaleX, capsule.size.y * scaleY) * 0.5f;

            Bounds bounds = collider.bounds;
            return Mathf.Max(bounds.extents.x, bounds.extents.y);
        }

        private EnemyController InstantiateEnemy(EnemyController prefab, Vector3 position)
        {
#if UNITY_INCLUDE_TESTS
            EnemyController spawned = _instantiateForTests != null
                ? _instantiateForTests(prefab, position, transform)
                : Instantiate(prefab, position, Quaternion.identity, transform);
#else
            EnemyController spawned = Instantiate(prefab, position, Quaternion.identity, transform);
#endif
            if (spawned == null) throw new InvalidOperationException("Enemy factory returned null.");
            spawned.gameObject.SetActive(true);
            if (spawned.GetComponent<EnemySpawnIntro>() == null) spawned.gameObject.AddComponent<EnemySpawnIntro>();
            return spawned;
        }

        private void InitializePreparedEnemy(
            EnemyController enemy,
            EnemyState state,
            Transform playerTransform,
            ProjectilePool enemyProjectilePool,
            IProjectileHitSink hitSink)
        {
#if UNITY_INCLUDE_TESTS
            if (_initializeForTests != null)
            {
                _initializeForTests(enemy, state, playerTransform, enemyProjectilePool, hitSink, RunProgress.EnemyDamageMultiplier);
                return;
            }
#endif
            enemy.Initialize(state, playerTransform, enemyProjectilePool, hitSink, RunProgress.EnemyDamageMultiplier);
        }

        private static void DestroySpawned(IReadOnlyList<EnemyController> enemies)
        {
            for (int index = enemies.Count - 1; index >= 0; index--)
            {
                if (enemies[index] == null) continue;
                enemies[index].gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(enemies[index].gameObject);
                else DestroyImmediate(enemies[index].gameObject);
            }
        }

        private void ValidatePendingBatch(PreparedEnemyBatch batch, int expectedWaveIndex)
        {
            if (batch == null) throw new ArgumentNullException(nameof(batch));
            if (!ReferenceEquals(batch.Owner, this)) throw new InvalidOperationException("The enemy batch belongs to a different room.");
            if (!batch.IsPending) throw new InvalidOperationException("The enemy batch is no longer pending.");
            if (batch.WaveIndex != expectedWaveIndex)
                throw new InvalidOperationException($"Expected wave {expectedWaveIndex}, received {batch.WaveIndex}.");
        }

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
