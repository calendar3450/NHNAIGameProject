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
        private const float CombatEntryTriggerInset = 2.25f;

        [SerializeField] private ActionBattleController _battle;
        [SerializeField] private CardDuelRunner _cardDuel;
        [SerializeField] private RewardFlowController _rewardFlow;
        [SerializeField] private ProceduralLevelMaterializer _materializer;
        [SerializeField] private ProceduralMinimapPresenter _minimapPresenter;
        [SerializeField] private ProceduralFogPresenter _fogPresenter;
        [SerializeField] private ProceduralLevelLoadingPresenter _loadingPresenter;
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

        public DungeonFloorPlan CurrentPlan => _plan;
        public RoomExplorationState Exploration => _exploration;
        public int? CurrentSeed => RunProgress.CurrentDungeonSeed;
        public int GenerationVersion => _generationVersion;

        private IEnumerator Start()
        {
            yield return null;
            yield return GenerateNewFloor();
        }

        private void Update()
        {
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
                ApplyExplorationPresentation();
            }

            _lastPlayerCell = currentCell;
        }

        public Coroutine GenerateNewFloor(int? seedOverride = null) =>
            StartCoroutine(GenerateNewFloorRoutine(seedOverride));

        private IEnumerator GenerateNewFloorRoutine(int? seedOverride)
        {
            ResolveSceneDependencies();
            if (!TryValidateRuntimeDependencies(out string dependencyError))
            {
                Debug.LogError($"[ProceduralLevelCoordinator] {dependencyError}", this);
                yield break;
            }

            _loadingPresenter.Show();
            bool previousSuppression = _battle.Player.SuppressCombatInput;
            _battle.Player.SuppressCombatInput = true;

            // OnGUI needs a frame boundary between Show and the synchronous generation work.
            yield return null;

            int seed = 0;
            SessionRandomProvider candidateRandom = null;
            DungeonFloorPlan candidatePlan = null;
            ProceduralLevelMaterialization candidateMaterialization = null;
            bool committed = false;
            try
            {
                seed = seedOverride ?? new SessionRandomProvider().Seed;
                candidateRandom = new SessionRandomProvider(seed);
                candidatePlan = new DungeonPlanGenerator(candidateRandom, seed).Generate();
                candidateMaterialization = _materializer.Prepare(candidatePlan, seed);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[ProceduralLevelCoordinator] Floor preparation failed: {exception}", this);
                _materializer.Discard(candidateMaterialization);
            }
            if (candidateMaterialization != null)
            {
                try
                {
                    RunProgress.BeginDungeonGeneration(seed);
                    _generationVersion++;
                    _rewardFlow?.CancelPendingRewardForFloorRegeneration();
                    _battle.AbortActiveRoomForFloorRegeneration();
                    CancelActivePitFall();
                    ClearGeneratedFloor();

                    _random = candidateRandom;
                    _plan = candidatePlan;
                    _exploration = new RoomExplorationState(_plan);
                    RunProgress.RecordRoomVisit(_plan.StartRoomId);
                    _materializer.Commit(candidateMaterialization);
                    _materialization = candidateMaterialization;
                    foreach (HazardPit hazard in _materialization.Hazards)
                    {
                        hazard.ConfigurePlayer(_battle.Player);
                    }
                    _runtimeRoot = new GameObject("GeneratedRoomRuntime").transform;
                    _runtimeRoot.SetParent(transform, false);

                    _combatRooms.Clear();
                    _safeChestConsumed.Clear();
                    foreach (DungeonRoomPlan roomPlan in _plan.Rooms)
                    {
                        CreateRoomRuntime(roomPlan);
                    }
                    CreateFloorPortal();

                    _battle.Player.transform.position = WorldAnchor(
                        _plan.Geometry.RoomById(_plan.StartRoomId).CenterAnchor);
                    Vector3 playerPosition = _battle.Player.transform.position;
                    _lastPlayerCell = new DungeonCell(
                        Mathf.FloorToInt(playerPosition.x),
                        Mathf.FloorToInt(playerPosition.y));
                    _fogPresenter.Configure(_plan, _exploration, _materialization.FogTilemap);
                    _minimapPresenter.Configure(_plan, _exploration, _battle);
                    ApplyExplorationPresentation();
                    committed = true;
                    Debug.Log(
                        $"[ProceduralLevelCoordinator] Generated validated {_plan.Rooms.Count}-room floor with seed {seed}.",
                        this);
                }
                catch (Exception exception)
                {
                    Debug.LogError($"[ProceduralLevelCoordinator] Floor commit failed: {exception}", this);
                    if (ReferenceEquals(_materialization, candidateMaterialization))
                    {
                        ClearGeneratedFloor();
                    }
                    else
                    {
                        _materializer.Discard(candidateMaterialization);
                    }
                }
            }

            _battle.Player.SuppressCombatInput = committed ? false : previousSuppression;
            _loadingPresenter.Hide();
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
            room.UseProceduralEntryRelays();
            CreateCombatEntryVolumes(room, roomObject.transform, center, materialized.EntryVolumeRects);
            room.ConfigureProceduralDoors(materialized.DoorBlockers.Values.ToArray());
            room.ConfigureProceduralSpawnAnchors(
                ToLocalAnchors(geometry.InitialSpawnAnchors, center),
                ToLocalAnchors(geometry.ReinforcementSpawnAnchors, center));
            if (roomPlan.Kind == DungeonRoomKind.Boss)
            {
                room.ConfigureProceduralCombat(new[] { _bossEnemyPrefab }, null, true);
            }
            else
            {
                RoomEncounterPlan encounter = NormalEnemyEncounterPolicy.CreatePlan(
                    _plan.GetShortestGraphDistance(_plan.StartRoomId, roomPlan.Id),
                    roomPlan.EncounterBand);
                room.ConfigureProceduralCombat(
                    BuildInitialEnemies(encounter),
                    BuildReinforcements(encounter),
                    false);
            }

            room.OnPlayerExplored += NotifyCombatRoomExplored;
            room.OnPlayerVisited += NotifyCombatRoomVisited;
            room.OnCleared += NotifyCombatRoomCleared;
            _battle.RegisterRoom(room);
            _combatRooms.Add(roomPlan.Id, room);
        }

        private void CreateFloorPortal()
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
            _floorPortal.ConfigureProcedural(_rewardFlow, _battle, _cardDuel);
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

        private EnemyController[] BuildInitialEnemies(RoomEncounterPlan encounter)
        {
            var result = new List<EnemyController>();
            for (int index = 0; index < encounter.InitialWeakEnemyCount; index++)
            {
                result.Add(PickPrefab(_earlyEnemyPrefabs));
            }

            if (encounter.EliteBand == NormalEnemyEncounterBand.Mid)
            {
                result.Add(PickPrefab(_midEnemyPrefabs));
            }
            else if (encounter.EliteBand == NormalEnemyEncounterBand.Late)
            {
                result.Add(PickPrefab(_lateEnemyPrefabs));
            }

            return result.ToArray();
        }

        private EnemyController[] BuildReinforcements(RoomEncounterPlan encounter)
        {
            var result = new EnemyController[encounter.ReinforcementWeakEnemyCount];
            for (int index = 0; index < result.Length; index++)
            {
                result[index] = PickPrefab(_earlyEnemyPrefabs);
            }

            return result;
        }

        private EnemyController PickPrefab(EnemyController[] prefabs)
        {
            if (prefabs == null || prefabs.Length == 0)
            {
                throw new InvalidOperationException("Procedural enemy prefab band is empty.");
            }

            EnemyController prefab = prefabs[_random.Range(0, prefabs.Length)];
            return prefab != null
                ? prefab
                : throw new InvalidOperationException("Procedural enemy prefab band contains null.");
        }

        private void ApplyExplorationPresentation()
        {
            _fogPresenter?.Refresh();
            _minimapPresenter?.Refresh();
        }

        private bool TryValidateRuntimeDependencies(out string error)
        {
            if (_battle == null || _battle.Player == null || _materializer == null
                || _rewardFlow == null || _cardDuel == null || _bossEnemyPrefab == null)
            {
                error = "Battle, player, reward flow, boss prefab, or materializer is not configured.";
                return false;
            }

            if (!IsValidBand(_earlyEnemyPrefabs) || !IsValidBand(_midEnemyPrefabs)
                || !IsValidBand(_lateEnemyPrefabs))
            {
                error = "One or more procedural enemy prefab bands are empty or contain null.";
                return false;
            }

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

                room.OnPlayerExplored -= NotifyCombatRoomExplored;
                room.OnPlayerVisited -= NotifyCombatRoomVisited;
                room.OnCleared -= NotifyCombatRoomCleared;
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

        private static Vector2[] ToLocalAnchors(IEnumerable<DungeonCell> anchors, Vector2 roomCenter)
        {
            return anchors.Select(anchor => ProceduralGeometryProjection.CellCenter(anchor) - roomCenter).ToArray();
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
