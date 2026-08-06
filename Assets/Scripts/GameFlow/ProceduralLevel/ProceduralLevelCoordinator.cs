using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.ActionMode;
using Game.Battle;
using Game.Enemies;
using Game.Infrastructure.Randomness;
using Game.Rewards;
using UnityEngine;

namespace Game.GameFlow.ProceduralLevel
{
    /// <summary>
    /// Coordinates one generated floor. The floor plan owns topology and geometry;
    /// the materializer projects that geometry to both visuals and Physics2D.
    /// </summary>
    public sealed class ProceduralLevelCoordinator : MonoBehaviour
    {
        private sealed class PreparedRuntime
        {
            public Transform Root;
            public Dictionary<string, Room> CombatRooms;
            public Dictionary<string, bool> SafeChestConsumed;
            public FloorPortal Portal;
        }

        private const float CombatEntryTriggerInset = 2.25f;

        [SerializeField] private ActionBattleController _battle;
        [SerializeField] private CardDuelRunner _cardDuel;
        [SerializeField] private RewardFlowController _rewardFlow;
        [SerializeField] private ProceduralLevelMaterializer _materializer;
        [SerializeField] private ProceduralMinimapPresenter _minimapPresenter;
        [SerializeField] private ProceduralFogPresenter _fogPresenter;
        [SerializeField] private ProceduralLevelLoadingPresenter _loadingPresenter;
        [SerializeField] private NormalEnemyEncounterSettings _normalEnemyEncounterSettings;
        [SerializeField] private EnemyController[] _earlyEnemyPrefabs;
        [SerializeField] private EnemyController[] _midEnemyPrefabs;
        [SerializeField] private EnemyController[] _lateEnemyPrefabs;
        [SerializeField] private EnemyController _bossEnemyPrefab;

        private readonly Dictionary<string, Room> _combatRooms = new Dictionary<string, Room>(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> _safeChestConsumed =
            new Dictionary<string, bool>(StringComparer.Ordinal);

        private DungeonFloorPlan _plan;
        private RoomExplorationState _exploration;
        private ProceduralLevelMaterialization _materialization;
        private IRandomProvider _random;
        private Transform _runtimeRoot;
        private int _generationVersion;
        private DungeonCell? _lastPlayerCell;
        private FloorPortal _floorPortal;
        private bool _isPreparingRuntime;
        private Coroutine _activeGeneration;
        private bool _generationInProgress;
        private bool _generationOwnsInputSuppression;
        private bool _generationPreviousSuppression;
        private bool _generationPreviousAllInputSuppression;
        private float _floorStartedAtUnscaledTime;
        private bool _generationErrorVisible;
        private int? _lastFailedSeed;
        private string _lastGenerationError;
        private NormalEnemyEncounterTuning _encounterTuning;
        private IReadOnlyList<EnemyCompositionProfile> _enemyProfiles;
        private Dictionary<string, EnemyController> _enemyPrefabById;
#if UNITY_INCLUDE_TESTS
        private Action<DungeonFloorPlan> _commitValidationForTests;
#endif

        public DungeonFloorPlan CurrentPlan => _plan;
        public RoomExplorationState Exploration => _exploration;
        public int? CurrentSeed => RunProgress.CurrentDungeonSeed;
        public int GenerationVersion => _generationVersion;
        public int? LastFailedSeed => _lastFailedSeed;
        public string LastGenerationError => _lastGenerationError;

        private IEnumerator Start()
        {
            yield return null;
            yield return GenerateNewFloor();
        }

        private void Update()
        {
            if (_plan != null)
            {
                RunProgress.RecordDungeonElapsedTime(
                    Mathf.Max(0f, Time.unscaledTime - _floorStartedAtUnscaledTime));
            }

            if (_exploration == null || _battle == null || _battle.Player == null)
            {
                return;
            }

            Vector3 position = _battle.Player.transform.position;
            var currentCell = new DungeonCell(
                Mathf.FloorToInt(position.x),
                Mathf.FloorToInt(position.y));
            if (!_lastPlayerCell.HasValue || _lastPlayerCell.Value.Equals(currentCell))
            {
                _lastPlayerCell = currentCell;
                return;
            }

            if (_exploration.RevealCorridorSegment(_lastPlayerCell.Value, currentCell))
            {
                // Corridor traversal changes only the world fog. The minimap already exposes the
                // complete connection to adjacent unknown rooms, so rebuilding its texture here
                // would allocate once per newly traversed cell without changing its silhouette.
                _fogPresenter?.Refresh();
            }

            _lastPlayerCell = currentCell;
        }

        public Coroutine GenerateNewFloor(int? seedOverride = null)
        {
            if (_generationInProgress)
            {
                return _activeGeneration;
            }

            _generationInProgress = true;
            Coroutine started = StartCoroutine(GenerateNewFloorRoutine(seedOverride));
            if (_generationInProgress)
            {
                _activeGeneration = started;
            }

            return started;
        }

#if UNITY_INCLUDE_TESTS
        public void ConfigureCommitValidationForTests(Action<DungeonFloorPlan> validation) =>
            _commitValidationForTests = validation;
#endif

        private void OnDisable()
        {
            if (_plan != null)
            {
                RunProgress.RecordDungeonElapsedTime(
                    Mathf.Max(0f, Time.unscaledTime - _floorStartedAtUnscaledTime));
            }

            if (_activeGeneration != null)
            {
                StopCoroutine(_activeGeneration);
                _activeGeneration = null;
            }

            _generationInProgress = false;
            RestoreGenerationPresentation();
        }

        private IEnumerator GenerateNewFloorRoutine(int? seedOverride)
        {
            try
            {
                yield return GenerateNewFloorCore(seedOverride);
            }
            finally
            {
                if (!_generationErrorVisible)
                {
                    RestoreGenerationPresentation();
                }
                _generationInProgress = false;
                _activeGeneration = null;
            }
        }

        private IEnumerator GenerateNewFloorCore(int? seedOverride)
        {
            ResolveSceneDependencies();
            _loadingPresenter?.Show();
            AcquireGenerationInputSuppression();
            if (!TryValidateRuntimeDependencies(out string dependencyError))
            {
                Debug.LogError($"[ProceduralLevelCoordinator] {dependencyError}", this);
                PresentGenerationError(null, dependencyError);
                yield break;
            }

            _generationErrorVisible = false;

            // OnGUI needs a frame boundary between Show and the synchronous generation work.
            yield return null;

            int seed = 0;
            SessionRandomProvider candidateRandom = null;
            DungeonFloorPlan candidatePlan = null;
            ProceduralLevelMaterialization candidateMaterialization = null;
            PreparedRuntime candidateRuntime = null;
            bool committed = false;
            string failureDiagnostic = null;
            try
            {
                seed = seedOverride ?? new SessionRandomProvider().Seed;
                candidateRandom = new SessionRandomProvider(seed);
                candidatePlan = new DungeonPlanGenerator(
                    candidateRandom,
                    seed,
                    new DungeonGenerationSettings(),
                    new DungeonSafeLayoutProvider(),
                    _encounterTuning,
                    _enemyProfiles).Generate();
                candidateMaterialization = _materializer.Prepare(candidatePlan, seed);
                candidateRuntime = PrepareRuntime(
                    candidatePlan,
                    candidateMaterialization,
                    candidateRandom,
                    _generationVersion + 1);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[ProceduralLevelCoordinator] Floor preparation failed: {exception}", this);
                failureDiagnostic = exception.Message;
                _materializer.Discard(candidateMaterialization);
                DestroyRuntimeRoot(candidateRuntime?.Root);
            }

            if (candidateMaterialization != null && candidateRuntime != null)
            {
                committed = TryCommitPreparedFloor(
                    seed,
                    candidateRandom,
                    candidatePlan,
                    candidateMaterialization,
                    candidateRuntime,
                    out failureDiagnostic);
            }

            if (committed)
            {
                _generationErrorVisible = false;
                _lastFailedSeed = null;
                _lastGenerationError = null;
                RestoreGenerationPresentation();
            }
            else
            {
                PresentGenerationError(
                    seed,
                    failureDiagnostic ?? "Prepared floor could not be committed. See Console for details.");
            }
        }

        public void RetryFailedGeneration()
        {
            if (_generationInProgress || !_generationErrorVisible)
            {
                return;
            }

            int retrySeed = new SessionRandomProvider().Seed;
            if (_lastFailedSeed.HasValue && retrySeed == _lastFailedSeed.Value)
            {
                retrySeed = unchecked(retrySeed + 1);
            }

            GenerateNewFloor(retrySeed);
        }

        private void PresentGenerationError(int? failedSeed, string diagnostic)
        {
            _lastFailedSeed = failedSeed;
            _lastGenerationError = diagnostic;
            _generationErrorVisible = true;
            _loadingPresenter?.ShowError(diagnostic, RetryFailedGeneration);
        }

        private PreparedRuntime PrepareRuntime(
            DungeonFloorPlan candidatePlan,
            ProceduralLevelMaterialization candidateMaterialization,
            IRandomProvider candidateRandom,
            int candidateGenerationVersion)
        {
            DungeonFloorPlan oldPlan = _plan;
            ProceduralLevelMaterialization oldMaterialization = _materialization;
            IRandomProvider oldRandom = _random;
            Transform oldRoot = _runtimeRoot;
            FloorPortal oldPortal = _floorPortal;
            int oldVersion = _generationVersion;
            var oldRooms = new Dictionary<string, Room>(_combatRooms, StringComparer.Ordinal);
            var oldChestState = new Dictionary<string, bool>(_safeChestConsumed, StringComparer.Ordinal);
            Transform candidateRoot = null;
            try
            {
                _isPreparingRuntime = true;
                _plan = candidatePlan;
                _materialization = candidateMaterialization;
                _random = candidateRandom;
                _generationVersion = candidateGenerationVersion;
                candidateRoot = new GameObject("GeneratedRoomRuntime").transform;
                candidateRoot.SetParent(transform, false);
                candidateRoot.gameObject.SetActive(false);
                _runtimeRoot = candidateRoot;
                _combatRooms.Clear();
                _safeChestConsumed.Clear();
                foreach (DungeonRoomPlan roomPlan in candidatePlan.Rooms)
                {
                    CreateRoomRuntime(roomPlan);
                }

                CreateFloorPortal(configureRewardFlow: false);
                return new PreparedRuntime
                {
                    Root = candidateRoot,
                    CombatRooms = new Dictionary<string, Room>(_combatRooms, StringComparer.Ordinal),
                    SafeChestConsumed = new Dictionary<string, bool>(_safeChestConsumed, StringComparer.Ordinal),
                    Portal = _floorPortal,
                };
            }
            catch
            {
                DestroyRuntimeRoot(candidateRoot);
                throw;
            }
            finally
            {
                _isPreparingRuntime = false;
                _plan = oldPlan;
                _materialization = oldMaterialization;
                _random = oldRandom;
                _runtimeRoot = oldRoot;
                _floorPortal = oldPortal;
                _generationVersion = oldVersion;
                ReplaceDictionary(_combatRooms, oldRooms);
                ReplaceDictionary(_safeChestConsumed, oldChestState);
            }
        }

        private bool TryCommitPreparedFloor(
            int seed,
            SessionRandomProvider candidateRandom,
            DungeonFloorPlan candidatePlan,
            ProceduralLevelMaterialization candidateMaterialization,
            PreparedRuntime candidateRuntime,
            out string failureDiagnostic)
        {
            failureDiagnostic = null;
            DungeonFloorPlan oldPlan = _plan;
            RoomExplorationState oldExploration = _exploration;
            ProceduralLevelMaterialization oldMaterialization = _materialization;
            IRandomProvider oldRandom = _random;
            Transform oldRoot = _runtimeRoot;
            FloorPortal oldPortal = _floorPortal;
            DungeonCell? oldPlayerCell = _lastPlayerCell;
            int oldVersion = _generationVersion;
            Vector3 oldPlayerPosition = _battle.Player.transform.position;
            var oldRooms = new Dictionary<string, Room>(_combatRooms, StringComparer.Ordinal);
            var oldChestState = new Dictionary<string, bool>(_safeChestConsumed, StringComparer.Ordinal);
            ProceduralLevelMaterialization swappedOut = null;

            try
            {
                foreach (Room room in oldRooms.Values)
                {
                    _battle.UnregisterRoom(room);
                }

                if (oldRoot != null)
                {
                    oldRoot.gameObject.SetActive(false);
                }

                swappedOut = _materializer.Swap(candidateMaterialization);
#if UNITY_INCLUDE_TESTS
                _commitValidationForTests?.Invoke(candidatePlan);
#endif
                _plan = candidatePlan;
                _exploration = new RoomExplorationState(candidatePlan);
                _materialization = candidateMaterialization;
                _random = candidateRandom;
                _runtimeRoot = candidateRuntime.Root;
                _floorPortal = candidateRuntime.Portal;
                _generationVersion = oldVersion + 1;
                ReplaceDictionary(_combatRooms, candidateRuntime.CombatRooms);
                ReplaceDictionary(_safeChestConsumed, candidateRuntime.SafeChestConsumed);

                foreach (HazardPit hazard in candidateMaterialization.Hazards)
                {
                    hazard.ConfigurePlayer(_battle.Player);
                }
                foreach (Room room in _combatRooms.Values)
                {
                    _battle.RegisterRoom(room);
                }
                _floorPortal.ConfigureProcedural(_rewardFlow, _battle, _cardDuel);
                candidateRuntime.Root.gameObject.SetActive(true);

                _battle.Player.transform.position = WorldAnchor(
                    candidatePlan.Geometry.RoomById(candidatePlan.StartRoomId).CenterAnchor);
                Vector3 playerPosition = _battle.Player.transform.position;
                _lastPlayerCell = new DungeonCell(
                    Mathf.FloorToInt(playerPosition.x),
                    Mathf.FloorToInt(playerPosition.y));
                _fogPresenter.Configure(candidatePlan, _exploration, candidateMaterialization.FogTilemap);
                _minimapPresenter.Configure(candidatePlan, _exploration, _battle);
                ApplyExplorationPresentation();

            }
            catch (Exception exception)
            {
                failureDiagnostic = exception.Message;
                Debug.LogError($"[ProceduralLevelCoordinator] Floor commit failed: {exception}", this);
                foreach (Room room in candidateRuntime.CombatRooms.Values)
                {
                    _battle.UnregisterRoom(room);
                }

                _materializer.RollbackSwap(swappedOut ?? oldMaterialization, candidateMaterialization);
                DestroyRuntimeRoot(candidateRuntime.Root);
                _plan = oldPlan;
                _exploration = oldExploration;
                _materialization = oldMaterialization;
                _random = oldRandom;
                _runtimeRoot = oldRoot;
                _floorPortal = oldPortal;
                _lastPlayerCell = oldPlayerCell;
                _generationVersion = oldVersion;
                ReplaceDictionary(_combatRooms, oldRooms);
                ReplaceDictionary(_safeChestConsumed, oldChestState);
                if (oldRoot != null)
                {
                    oldRoot.gameObject.SetActive(true);
                }
                foreach (Room room in oldRooms.Values)
                {
                    _battle.RegisterRoom(room);
                }
                _battle.Player.transform.position = oldPlayerPosition;
                if (oldPlan != null && oldExploration != null && oldMaterialization != null)
                {
                    _fogPresenter.Configure(oldPlan, oldExploration, oldMaterialization.FogTilemap);
                    _minimapPresenter.Configure(oldPlan, oldExploration, _battle);
                    ApplyExplorationPresentation();
                }
                return false;
            }

            // Everything above this line is fallible and rollback-safe. From this commit point
            // onward, the methods are idempotent state releases over already validated references;
            // no old shared state is destroyed while an exception can still enter the rollback path.
            _rewardFlow.CancelPendingRewardForFloorRegeneration();
            _battle.AbortActiveRoomForFloorRegeneration();
            CancelActivePitFall();
            RunProgress.BeginDungeonGeneration(seed);
            _floorStartedAtUnscaledTime = Time.unscaledTime;
            RunProgress.RecordRoomVisit(candidatePlan.StartRoomId);
            ReleaseRuntime(oldRoot, oldRooms.Values);
            _materializer.CompleteSwap(swappedOut);
            Debug.Log(
                $"[ProceduralLevelCoordinator] Generated validated {candidatePlan.Rooms.Count}-room floor with seed {seed}.",
                this);
            return true;
        }

        private void AcquireGenerationInputSuppression()
        {
            if (_generationOwnsInputSuppression || _battle == null || _battle.Player == null)
            {
                return;
            }

            _generationPreviousSuppression = _battle.Player.SuppressCombatInput;
            _generationPreviousAllInputSuppression = _battle.Player.SuppressAllInput;
            _generationOwnsInputSuppression = true;
            _battle.Player.SuppressCombatInput = true;
            _battle.Player.SuppressAllInput = true;
        }

        private void RestoreGenerationPresentation()
        {
            if (!_generationOwnsInputSuppression)
            {
                return;
            }

            if (_battle != null && _battle.Player != null)
            {
                _battle.Player.SuppressCombatInput = _generationPreviousSuppression;
                _battle.Player.SuppressAllInput = _generationPreviousAllInputSuppression;
            }

            _loadingPresenter?.Hide();
            _generationOwnsInputSuppression = false;
            _generationErrorVisible = false;
        }

        public void NotifyCombatRoomExplored(Room room)
        {
            string roomId = FindCombatRoomId(room);
            if (roomId != null)
            {
                EnterRoom(roomId);
            }
        }

        public void NotifyCombatRoomVisited(Room room)
        {
            NotifyCombatRoomExplored(room);
        }

        private bool AuthorizeCombatRoomEntry(Room room, string roomId, int generationVersion)
        {
            if (generationVersion != _generationVersion
                || room == null
                || !_combatRooms.TryGetValue(roomId, out Room registeredRoom)
                || !ReferenceEquals(registeredRoom, room))
            {
                return false;
            }

            if (_battle == null
                || (_battle.ActiveRoom != null && !ReferenceEquals(_battle.ActiveRoom, room)))
            {
                return false;
            }

            if (!room.IsBossRoom && !room.CanPrepareInitialBatch(_battle.Player.transform, out Room.BatchPreparationFailure failure))
            {
                RecordRoomMaterializationFailure(roomId, 0, failure);
                return false;
            }

            return EnterRoom(roomId);
        }

        public void NotifyCombatRoomCleared(Room room)
        {
            string roomId = FindCombatRoomId(room);
            if (roomId == null || _exploration == null)
            {
                return;
            }

            _exploration.MarkCleared(roomId);
            ApplyExplorationPresentation();
        }

        public void EnterSafeChestRoom(string roomId, Vector3 chestPosition, int generationVersion)
        {
            if (generationVersion != _generationVersion || !EnterRoom(roomId))
            {
                return;
            }

            if (_safeChestConsumed.TryGetValue(roomId, out bool consumed) && consumed)
            {
                return;
            }

            int requestGeneration = _generationVersion;
            _rewardFlow?.RequestSafeChestReward(
                roomId,
                chestPosition,
                () => CompleteSafeChest(roomId, requestGeneration));
        }

        public void EnterPassiveRoom(string roomId, int generationVersion)
        {
            if (generationVersion == _generationVersion)
            {
                EnterRoom(roomId);
            }
        }

        private void CompleteSafeChest(string roomId, int generationVersion)
        {
            if (generationVersion != _generationVersion || !_safeChestConsumed.ContainsKey(roomId))
            {
                return;
            }

            _safeChestConsumed[roomId] = true;
            _exploration.MarkCleared(roomId);
            ApplyExplorationPresentation();
        }

        private bool EnterRoom(string roomId)
        {
            if (_exploration == null || string.IsNullOrEmpty(roomId))
            {
                return false;
            }

            string previous = _exploration.CurrentRoomId;
            if (!_exploration.TryEnter(roomId))
            {
                Debug.LogWarning($"[ProceduralLevelCoordinator] Ignored non-adjacent transition {previous}->{roomId}.", this);
                return false;
            }

            if (!string.Equals(previous, roomId, StringComparison.Ordinal))
            {
                RunProgress.RecordRoomVisit(roomId);
                if (_plan.RoomById(previous).Kind == DungeonRoomKind.SafeChest)
                {
                    _rewardFlow?.AbandonSafeChestReward(previous);
                }
                else
                {
                    _rewardFlow?.NotifyRoomTransition();
                }
            }

            ApplyExplorationPresentation();
            return true;
        }

        private void CreateRoomRuntime(DungeonRoomPlan roomPlan)
        {
            DungeonRoomGeometryPlan geometry = _plan.Geometry.RoomById(roomPlan.Id);
            ProceduralRoomMaterialization materialized = _materialization.Rooms[roomPlan.Id];
            Vector2 center = ProceduralGeometryProjection.ToWorldRect(geometry.Bounds).Center;
            var roomObject = new GameObject(roomPlan.Id);
            roomObject.transform.SetParent(_runtimeRoot, false);
            roomObject.transform.position = center;
            roomObject.AddComponent<ProceduralRoomRuntime>().Configure(
                roomPlan,
                geometry,
                materialized.EntryVolumeRects);
            Vector2 triggerSize = new Vector2(
                geometry.Bounds.Width - CombatEntryTriggerInset * 2f,
                geometry.Bounds.Height - CombatEntryTriggerInset * 2f);
            if (roomPlan.Kind == DungeonRoomKind.SafeChest)
            {
                var safeRoom = roomObject.AddComponent<ProceduralSafeChestRoom>();
                Vector3 chest = geometry.ChestAnchor.HasValue
                    ? WorldAnchor(geometry.ChestAnchor.Value)
                    : (Vector3)center;
                safeRoom.Configure(this, roomPlan.Id, chest, triggerSize, _generationVersion);
                _safeChestConsumed.Add(roomPlan.Id, false);
                return;
            }

            if (roomPlan.Kind == DungeonRoomKind.Start)
            {
                roomObject.AddComponent<ProceduralRoomEntryTrigger>().Configure(
                    this,
                    roomPlan.Id,
                    triggerSize,
                    _generationVersion);
                return;
            }

            Room room = roomObject.AddComponent<Room>();
            string roomId = roomPlan.Id;
            int roomGenerationVersion = _generationVersion;
            room.ConfigureProceduralEntryAuthorization(
                enteredRoom => AuthorizeCombatRoomEntry(enteredRoom, roomId, roomGenerationVersion));
            room.UseProceduralEntryRelays();
            CreateCombatEntryVolumes(room, roomObject.transform, center, materialized.EntryVolumeRects);
            room.ConfigureProceduralDoors(materialized.DoorBlockers.Values.ToArray());
            if (roomPlan.Kind == DungeonRoomKind.Boss)
            {
                room.ConfigureProceduralCombat(new[] { _bossEnemyPrefab }, null, true);
            }
            else
            {
                RoomEncounterPlan encounter = NormalEnemyEncounterPolicy.CreatePlan(
                    geometry.WalkableCells.Count,
                    roomPlan.EncounterBand,
                    _encounterTuning);
                ulong[] compositionSeeds = Enumerable.Range(0, encounter.WaveEnemyCounts.Count)
                    .Select(waveIndex => DeterministicSeedDeriver.DeriveCompositionSeed(
                        _plan.GenerationSeed, roomPlan.Id, waveIndex))
                    .ToArray();
                IReadOnlyList<EnemyWaveComposition> compositions = EnemyWaveCompositionPolicy.ComposeEncounter(
                    _enemyProfiles,
                    roomPlan.EncounterBand,
                    encounter.WaveEnemyCounts,
                    compositionSeeds,
                    _encounterTuning);
                room.ConfigureProceduralEncounter(
                    compositions.Select(MapWavePrefabs).ToArray(),
                    geometry,
                    _encounterTuning,
                    _plan.GenerationSeed,
                    roomPlan.Id,
                    reinforcementTriggerAliveCount: encounter.ReinforcementTriggerAliveCount);
                room.OnBatchPreparationFailed += HandleRoomBatchPreparationFailed;
            }

            room.OnCleared += NotifyCombatRoomCleared;
            if (!_isPreparingRuntime)
            {
                _battle.RegisterRoom(room);
            }
            _combatRooms.Add(roomPlan.Id, room);
        }

        private void CreateFloorPortal(bool configureRewardFlow = true)
        {
            DungeonRoomGeometryPlan boss = _plan.Geometry.RoomById(_plan.BossRoomId);
            DungeonCell anchor = boss.BossExitAnchor
                ?? throw new InvalidOperationException("Boss exit anchor is missing.");
            var portalObject = new GameObject("ProceduralFloorPortal");
            portalObject.transform.SetParent(_runtimeRoot, false);
            portalObject.transform.position = ProceduralGeometryProjection.CellCenter(anchor);
            var collider = portalObject.AddComponent<CircleCollider2D>();
            collider.radius = 1.25f;
            collider.isTrigger = true;
            var renderer = portalObject.AddComponent<SpriteRenderer>();
            renderer.sprite = _materializer.PortalSprite;
            renderer.color = new Color(0.2f, 1f, 0.82f);
            renderer.sortingOrder = 2;
            if (renderer.sprite != null)
            {
                Vector2 size = renderer.sprite.bounds.size;
                portalObject.transform.localScale = new Vector3(
                    size.x > 0f ? 2f / size.x : 1f,
                    size.y > 0f ? 2f / size.y : 1f,
                    1f);
            }

            _floorPortal = portalObject.AddComponent<FloorPortal>();
            if (configureRewardFlow)
            {
                _floorPortal.ConfigureProcedural(_rewardFlow, _battle, _cardDuel);
            }
        }

        private static void CreateCombatEntryVolumes(
            Room room,
            Transform roomRoot,
            Vector2 roomCenter,
            IReadOnlyList<DungeonCellRect> entryVolumeRects)
        {
            for (int index = 0; index < entryVolumeRects.Count; index++)
            {
                DungeonWorldRect world = ProceduralGeometryProjection.ToWorldRect(entryVolumeRects[index]);
                var triggerObject = new GameObject($"EntryVolume_{index:D2}");
                triggerObject.transform.SetParent(roomRoot, false);
                triggerObject.transform.localPosition = world.Center - roomCenter;
                triggerObject.AddComponent<ProceduralRoomEntryTrigger>().Configure(room, world.Size);
            }
        }

        private EnemyController[] MapWavePrefabs(EnemyWaveComposition wave)
        {
            var result = new EnemyController[wave.Enemies.Count];
            for (int index = 0; index < result.Length; index++)
            {
                if (!_enemyPrefabById.TryGetValue(wave.Enemies[index].Id, out result[index]))
                    throw new InvalidOperationException($"Enemy profile '{wave.Enemies[index].Id}' has no prefab mapping.");
            }
            return result;
        }

        private void HandleRoomBatchPreparationFailed(Room room, Room.BatchPreparationFailure failure)
        {
            RecordRoomMaterializationFailure(FindCombatRoomId(room), room.CommittedWaveCount, failure);
            if (failure.Stage != "compatible-spacing")
            {
                // Keep the current encounter owned and locked until the coordinator's
                // transactional floor swap reaches its successful commit point.
                GenerateNewFloor();
            }
        }

        private void RecordRoomMaterializationFailure(string roomId, int waveIndex, Room.BatchPreparationFailure failure)
        {
            _lastGenerationError = $"room-wave-materialization-failed: seed={_plan?.GenerationSeed}; room={roomId}; wave={waveIndex}; required={failure.Required}; available={failure.Available}; compatible={failure.Compatible}; stage={failure.Stage}.";
            Debug.LogError($"[ProceduralLevelCoordinator] {_lastGenerationError}", this);
        }

        private void ApplyExplorationPresentation()
        {
            _fogPresenter?.Refresh();
            _minimapPresenter?.Refresh();
        }

        private bool TryValidateRuntimeDependencies(out string error)
        {
            if (_battle == null || _battle.Player == null || _materializer == null
                || _rewardFlow == null || _cardDuel == null || _bossEnemyPrefab == null
                || _normalEnemyEncounterSettings == null)
            {
                error = "Battle, player, reward flow, boss prefab, encounter settings, or materializer is not configured.";
                return false;
            }

            if (!IsValidBand(_earlyEnemyPrefabs) || !IsValidBand(_midEnemyPrefabs)
                || !IsValidBand(_lateEnemyPrefabs))
            {
                error = "One or more procedural enemy prefab bands are empty or contain null.";
                return false;
            }

            if (!_normalEnemyEncounterSettings.TryToTuning(out _encounterTuning, out error))
                return false;

            if (!TryBuildEnemyProfiles(out _enemyProfiles, out _enemyPrefabById, out error))
                return false;

            try
            {
                _materializer.ValidateConfiguration();
            }
            catch (InvalidOperationException exception)
            {
                error = exception.Message;
                return false;
            }

            error = null;
            return true;
        }

        private static bool IsValidBand(EnemyController[] prefabs) =>
            prefabs != null && prefabs.Length > 0 && Array.TrueForAll(prefabs, prefab => prefab != null);

        private bool TryBuildEnemyProfiles(
            out IReadOnlyList<EnemyCompositionProfile> profiles,
            out Dictionary<string, EnemyController> prefabById,
            out string error)
        {
            var result = new List<EnemyCompositionProfile>();
            prefabById = new Dictionary<string, EnemyController>(StringComparer.Ordinal);
            if (!TryAppendProfiles(_earlyEnemyPrefabs, NormalEnemyEncounterBand.Early, result, prefabById, out error)
                || !TryAppendProfiles(_midEnemyPrefabs, NormalEnemyEncounterBand.Mid, result, prefabById, out error)
                || !TryAppendProfiles(_lateEnemyPrefabs, NormalEnemyEncounterBand.Late, result, prefabById, out error))
            {
                profiles = null;
                return false;
            }

            profiles = result.AsReadOnly();
            error = null;
            return true;
        }

        private static bool TryAppendProfiles(
            IReadOnlyList<EnemyController> prefabs,
            NormalEnemyEncounterBand band,
            List<EnemyCompositionProfile> profiles,
            Dictionary<string, EnemyController> prefabById,
            out string error)
        {
            for (int index = 0; index < prefabs.Count; index++)
            {
                EnemyController prefab = prefabs[index];
                EnemyData data = prefab != null ? prefab.Data : null;
                if (data == null || string.IsNullOrWhiteSpace(data.Id) || data.ActionList == null || data.ActionList.Length == 0)
                {
                    error = $"Enemy prefab band {band}[{index}] lacks stable EnemyData or ActionList.";
                    return false;
                }

                bool canFireProjectile = false;
                for (int actionIndex = 0; actionIndex < data.ActionList.Length; actionIndex++)
                {
                    EnemyActionData action = data.ActionList[actionIndex];
                    if (action == null)
                    {
                        error = $"Enemy '{data.Id}' ActionList[{actionIndex}] is null.";
                        return false;
                    }
                    canFireProjectile |= action.BulletPattern != null;
                }

                if (!prefabById.TryAdd(data.Id, prefab))
                {
                    error = $"Duplicate stable EnemyData ID '{data.Id}'.";
                    return false;
                }

                profiles.Add(new EnemyCompositionProfile(
                    data.Id,
                    band,
                    data.MovePattern == MovePatternType.Stationary,
                    canFireProjectile));
            }

            error = null;
            return true;
        }

        private string FindCombatRoomId(Room room)
        {
            foreach (KeyValuePair<string, Room> pair in _combatRooms)
            {
                if (ReferenceEquals(pair.Value, room))
                {
                    return pair.Key;
                }
            }

            return null;
        }

        private void ResolveSceneDependencies()
        {
            _battle = _battle != null ? _battle : FindAnyObjectByType<ActionBattleController>();
            _cardDuel = _cardDuel != null ? _cardDuel : FindAnyObjectByType<CardDuelRunner>();
            _rewardFlow = _rewardFlow != null ? _rewardFlow : FindAnyObjectByType<RewardFlowController>();
            _materializer = _materializer != null ? _materializer : GetComponent<ProceduralLevelMaterializer>();
            _minimapPresenter = _minimapPresenter != null
                ? _minimapPresenter
                : GetComponent<ProceduralMinimapPresenter>();
            if (_minimapPresenter == null)
            {
                _minimapPresenter = gameObject.AddComponent<ProceduralMinimapPresenter>();
            }
            _fogPresenter = _fogPresenter != null
                ? _fogPresenter
                : GetComponent<ProceduralFogPresenter>();
            if (_fogPresenter == null)
            {
                _fogPresenter = gameObject.AddComponent<ProceduralFogPresenter>();
            }
            _loadingPresenter = _loadingPresenter != null
                ? _loadingPresenter
                : GetComponent<ProceduralLevelLoadingPresenter>();
            if (_loadingPresenter == null)
            {
                _loadingPresenter = gameObject.AddComponent<ProceduralLevelLoadingPresenter>();
            }
        }

        private void ClearGeneratedFloor()
        {
            foreach (Room room in _combatRooms.Values)
            {
                if (room == null)
                {
                    continue;
                }

                room.OnCleared -= NotifyCombatRoomCleared;
                room.OnBatchPreparationFailed -= HandleRoomBatchPreparationFailed;
                _battle?.UnregisterRoom(room);
            }

            _combatRooms.Clear();
            _safeChestConsumed.Clear();
            _minimapPresenter?.Clear();
            _fogPresenter?.Clear();
            _materializer?.Clear();
            if (_runtimeRoot != null)
            {
                _runtimeRoot.gameObject.SetActive(false);
                Destroy(_runtimeRoot.gameObject);
                _runtimeRoot = null;
            }

            _materialization = null;
            _exploration = null;
            _plan = null;
            _lastPlayerCell = null;
            _floorPortal = null;
        }

        private void ReleaseRuntime(Transform root, IEnumerable<Room> rooms)
        {
            foreach (Room room in rooms)
            {
                if (room == null)
                {
                    continue;
                }

                room.OnCleared -= NotifyCombatRoomCleared;
                room.OnBatchPreparationFailed -= HandleRoomBatchPreparationFailed;
            }

            DestroyRuntimeRoot(root);
        }

        private static void DestroyRuntimeRoot(Transform root)
        {
            if (root == null)
            {
                return;
            }

            root.gameObject.SetActive(false);
            if (Application.isPlaying)
            {
                Destroy(root.gameObject);
            }
            else
            {
                DestroyImmediate(root.gameObject);
            }
        }

        private static void ReplaceDictionary<T>(
            Dictionary<string, T> target,
            IReadOnlyDictionary<string, T> source)
        {
            target.Clear();
            foreach (KeyValuePair<string, T> pair in source)
            {
                target.Add(pair.Key, pair.Value);
            }
        }

        private void CancelActivePitFall()
        {
            if (_battle != null && _battle.Player != null
                && _battle.Player.TryGetComponent(out PitFallSequence sequence))
            {
                sequence.CancelAndRestore();
            }
        }

        private static Vector3 WorldAnchor(DungeonCell cell)
        {
            Vector2 center = ProceduralGeometryProjection.CellCenter(cell);
            return new Vector3(center.x, center.y, 0f);
        }

        public static Vector2 CalculateCombatEntryTriggerSize(float roomWidth, float roomHeight)
        {
            if (roomWidth <= CombatEntryTriggerInset * 2f || roomHeight <= CombatEntryTriggerInset * 2f)
            {
                throw new ArgumentOutOfRangeException(nameof(roomWidth));
            }

            return new Vector2(
                roomWidth - CombatEntryTriggerInset * 2f,
                roomHeight - CombatEntryTriggerInset * 2f);
        }
    }
}
