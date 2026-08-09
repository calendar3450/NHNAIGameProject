using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Game.Battle;
using Game.ActionMode;
using Game.Core.Runtime;
using Game.Enemies;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using Game.Infrastructure;
using Game.UI;
using Game.UI.Cards;
using Game.Weapons;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;

namespace Game.Tests.PlayMode
{
    public sealed class ProceduralLevelScenePlayModeTests
    {
        private const string ScenePath = "Assets/Scenes/Development/Dev_ProceduralLevel.unity";
        private const string GameScenePath = "Assets/Scenes/Game.unity";

        [UnityTearDown]
        public IEnumerator RestoreGlobalStateAndUnloadScene()
        {
            Time.timeScale = 1f;
            RunProgress.ResetRun();

            foreach (string scenePath in new[] { ScenePath, GameScenePath })
            {
                Scene proceduralScene = SceneManager.GetSceneByPath(scenePath);
                if (proceduralScene.IsValid() && proceduralScene.isLoaded)
                {
                    Scene cleanupScene = SceneManager.CreateScene("ProceduralLevelTestCleanup");
                    SceneManager.SetActiveScene(cleanupScene);
                    AsyncOperation unload = SceneManager.UnloadSceneAsync(proceduralScene);
                    if (unload != null)
                    {
                        yield return unload;
                    }
                }
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator DedicatedScene_GeneratesOneValidatedFloorWithoutLegacyRooms()
        {
            Scene scene = EditorSceneManager.LoadSceneInPlayMode(
                ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            Assert.That(scene.IsValid(), Is.True);

            ProceduralLevelCoordinator coordinator = null;
            for (int frame = 0; frame < 120; frame++)
            {
                coordinator = Object.FindObjectsByType<ProceduralLevelCoordinator>(
                        FindObjectsInactive.Exclude)
                    .FirstOrDefault(candidate => candidate.gameObject.scene == scene);
                if (coordinator != null && scene.isLoaded && coordinator.CurrentPlan != null)
                {
                    break;
                }

                yield return null;
            }

            Assert.That(coordinator, Is.Not.Null);
            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            Coroutine generation = coordinator.GenerateNewFloor(42);
            Assert.That(Object.FindAnyObjectByType<ProceduralLevelLoadingPresenter>().IsVisible, Is.True);
            Assert.That(battle.Player.SuppressCombatInput, Is.True);
            yield return generation;
            yield return null;

            Assert.That(Object.FindAnyObjectByType<ProceduralLevelLoadingPresenter>().IsVisible, Is.False);
            Assert.That(battle.Player.SuppressCombatInput, Is.False);
            OffscreenEnemyIndicatorPresenter indicators =
                Object.FindAnyObjectByType<OffscreenEnemyIndicatorPresenter>();
            Assert.That(indicators, Is.Not.Null);
            Assert.That(indicators.PoolSize, Is.EqualTo(30));
            Assert.That(GameObject.Find("OffscreenEnemyIndicatorTemplate"), Is.Null,
                "Inactive template must not render as an indicator.");
            FloorPortal portal = Object.FindAnyObjectByType<FloorPortal>();
            DungeonCell bossExit = coordinator.CurrentPlan.Geometry
                .RoomById(coordinator.CurrentPlan.BossRoomId).BossExitAnchor.Value;
            Assert.That(portal, Is.Not.Null);
            Assert.That(portal.IsOpen, Is.False);
            Assert.That((Vector2)portal.transform.position,
                Is.EqualTo(ProceduralGeometryProjection.CellCenter(bossExit)));
            Assert.That(portal.transform.localScale, Is.EqualTo(new Vector3(4f, 4f, 1f)));
            SpriteRenderer portalRenderer = portal.GetComponent<SpriteRenderer>();
            Assert.That(portalRenderer, Is.Not.Null);
            Assert.That(portalRenderer.sprite, Is.Not.Null);
            Assert.That(portalRenderer.sprite.name, Is.EqualTo("Knob"));
            Assert.That(portalRenderer.color, Is.EqualTo(new Color(0.35f, 0.9f, 1f)));
            Assert.That(portalRenderer.sortingOrder, Is.EqualTo(1));
            CircleCollider2D portalCollider = portal.GetComponent<CircleCollider2D>();
            Assert.That(portalCollider, Is.Not.Null);
            Assert.That(portalCollider.isTrigger, Is.True);
            Assert.That(portalCollider.radius, Is.EqualTo(0.25f));

            Assert.That(DungeonPlanValidator.TryValidate(coordinator.CurrentPlan, out string error), Is.True, error);
            int expectedCombatRooms = coordinator.CurrentPlan.Rooms.Count(room =>
                room.Kind != DungeonRoomKind.Start && room.Kind != DungeonRoomKind.SafeChest);
            Room[] generatedRooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include)
                .OrderBy(room => room.name)
                .ToArray();
            Assert.That(generatedRooms, Has.Length.EqualTo(expectedCombatRooms));
            Assert.That(Object.FindObjectsByType<ProceduralLevelMaterializer>(FindObjectsInactive.Include), Has.Length.EqualTo(1));
            Assert.That(Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include)
                .Count(map => map.name == "FloorTilemap"), Is.EqualTo(1));
            Tilemap fog = Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include)
                .Single(map => map.name == "FogTilemap");
            DungeonRoomGeometryPlan startGeometry = coordinator.CurrentPlan.Geometry
                .RoomById(coordinator.CurrentPlan.StartRoomId);
            DungeonCell startFloor = startGeometry.BaseFloorCells.First();
            Assert.That(fog.GetColor(ProceduralGeometryProjection.TileCell(startFloor)).a, Is.Zero);
            DungeonCell hiddenCell = coordinator.CurrentPlan.Geometry.Rooms
                .Where(room => room.RoomId != coordinator.CurrentPlan.StartRoomId)
                .SelectMany(room => room.BaseFloorCells)
                .First(cell => !coordinator.Exploration.HardRevealedCells.Contains(cell));
            Assert.That(
                fog.GetColor(ProceduralGeometryProjection.TileCell(hiddenCell)).a,
                Is.GreaterThan(0f));
            var fogPresenter = Object.FindAnyObjectByType<ProceduralFogPresenter>();
            Assert.That(fogPresenter.Refresh(), Is.False);
            Assert.That(fogPresenter.UpdatedCellCount, Is.Zero);
            Assert.That(GameObject.Find("WorldRoot"), Is.Null);
            Assert.That(GameObject.Find("Room1"), Is.Null);
            Assert.That(GameObject.Find("TempleTilemapRoot"), Is.Null);
            Assert.That(coordinator.Exploration.CurrentRoomId, Is.EqualTo(coordinator.CurrentPlan.StartRoomId));
            Vector2 expectedStart = ProceduralGeometryProjection.CellCenter(
                coordinator.CurrentPlan.Geometry.RoomById(coordinator.CurrentPlan.StartRoomId).CenterAnchor);
            Assert.That((Vector2)battle.Player.transform.position, Is.EqualTo(expectedStart));

            Physics2D.SyncTransforms();
            var entryTriggersByRoom = new Dictionary<Room, BoxCollider2D[]>();
            foreach (Room room in generatedRooms)
            {
                DungeonRoomGeometryPlan geometry = coordinator.CurrentPlan.Geometry.RoomById(room.name);
                BoxCollider2D[] entryTriggers = room
                    .GetComponentsInChildren<ProceduralRoomEntryTrigger>(true)
                    .Select(trigger => trigger.GetComponent<BoxCollider2D>())
                    .Where(trigger => trigger.enabled
                        && trigger.isTrigger
                        && trigger.gameObject.activeInHierarchy)
                    .ToArray();
                Assert.That(entryTriggers, Is.Not.Empty, room.name);
                entryTriggersByRoom.Add(room, entryTriggers);
                HashSet<DungeonCell> projectedCells = entryTriggers
                    .SelectMany(trigger => CellsInBounds(trigger.bounds))
                    .ToHashSet();
                Assert.That(projectedCells.SetEquals(geometry.WalkableCells), Is.True, room.name);
                Assert.That(entryTriggers.Sum(trigger => CellsInBounds(trigger.bounds).Count()),
                    Is.EqualTo(geometry.WalkableCells.Count),
                    $"{room.name} entry volumes must not overlap.");
            }

            AssertDistinctRoomEntryVolumesCannotSharePlayerFootprint(
                generatedRooms,
                entryTriggersByRoom,
                battle.Player.GetComponent<CircleCollider2D>());

            DungeonRoomGeometryPlan concaveRoom = coordinator.CurrentPlan.Geometry.Rooms
                .First(room => room.ShapeKind != DungeonRoomShapeKind.Rectangle
                    && room.Bounds.Cells.Any(cell => !room.BaseFloorCells.Contains(cell)));
            DungeonCell concaveGap = concaveRoom.Bounds.Cells
                .First(cell => !concaveRoom.BaseFloorCells.Contains(cell));
            battle.Player.transform.position = ProceduralGeometryProjection.CellCenter(concaveGap);
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(battle.ActiveRoom, Is.Null,
                $"Concave gap in {concaveRoom.RoomId} must not count as room entry.");

            foreach (DungeonCorridorPlan corridor in coordinator.CurrentPlan.Geometry.Corridors)
            {
                foreach (DungeonCell cell in corridor.FloorCells)
                {
                    Collider2D solid = Physics2D.OverlapCircleAll(
                            ProceduralGeometryProjection.CellCenter(cell),
                            battle.Player.GetComponent<CircleCollider2D>().radius)
                        .FirstOrDefault(collider => !collider.isTrigger && collider.gameObject.activeInHierarchy);
                    Assert.That(solid, Is.Null, $"{corridor.FirstRoomId}->{corridor.SecondRoomId} at {cell}");
                }
            }

            battle.Player.transform.position = expectedStart;
            Physics2D.SyncTransforms();
            Assert.That(Object.FindAnyObjectByType<ProceduralRoomEntryTrigger>(), Is.Not.Null);

            HazardPit hazard = Object.FindObjectsByType<HazardPit>(FindObjectsSortMode.None).First();
            hazard.ConfigureTimeSource(new FixedPitTimeSource(0.6f));
            BoxCollider2D pitArea = hazard.GetComponent<BoxCollider2D>();
            battle.Player.transform.position = (Vector2)pitArea.bounds.center
                + Vector2.down * (pitArea.bounds.extents.y + 1.5f);
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return null;
            int healthBeforeFall = battle.Player.PlayerState.CurrentHealth;
            battle.Player.transform.position = (Vector2)pitArea.bounds.center + Vector2.up * 0.5f;
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return null;
            yield return null;
            Assert.That(battle.Player.PlayerState.CurrentHealth, Is.EqualTo(healthBeforeFall - 10));
            Assert.That(battle.Player.GetComponent<PitFallSequence>().IsFalling, Is.False);

            int healthBeforeDash = battle.Player.PlayerState.CurrentHealth;
            Assert.That(battle.Player.Dash.TryStartDash(Vector2.right), Is.True);
            battle.Player.transform.position = (Vector2)pitArea.bounds.center + Vector2.up * 0.5f;
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(battle.Player.PlayerState.CurrentHealth, Is.EqualTo(healthBeforeDash));
            battle.Player.transform.position = expectedStart;
        }

        [UnityTest]
        public IEnumerator DedicatedScene_RevealsOnlyTraversedCorridorAndKeepsItRevealed()
        {
            Scene scene = EditorSceneManager.LoadSceneInPlayMode(
                ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            ProceduralLevelCoordinator coordinator = null;
            for (int frame = 0; frame < 120; frame++)
            {
                coordinator = Object.FindObjectsByType<ProceduralLevelCoordinator>(
                        FindObjectsInactive.Exclude)
                    .FirstOrDefault(candidate => candidate.gameObject.scene == scene);
                if (coordinator != null && coordinator.CurrentPlan != null)
                {
                    break;
                }

                yield return null;
            }

            Assert.That(coordinator, Is.Not.Null);
            yield return coordinator.GenerateNewFloor(42);
            yield return null;

            DungeonCell start = coordinator.CurrentPlan.Geometry
                .RoomById(coordinator.CurrentPlan.StartRoomId).CenterAnchor;
            DungeonCorridorPlan corridor = coordinator.CurrentPlan.Geometry.Corridors
                .First(candidate => candidate.FirstRoomId == coordinator.CurrentPlan.StartRoomId
                    || candidate.SecondRoomId == coordinator.CurrentPlan.StartRoomId);
            DungeonCell[] unrevealed = corridor.FloorCells
                .Where(cell => !coordinator.Exploration.HardRevealedCells.Contains(cell))
                .OrderBy(cell => Mathf.Abs(cell.X - start.X) + Mathf.Abs(cell.Y - start.Y))
                .ToArray();
            Assert.That(unrevealed.Length, Is.GreaterThanOrEqualTo(3));
            DungeonCell traversed = unrevealed[unrevealed.Length / 3];
            DungeonCell untraversed = unrevealed[unrevealed.Length - 1];
            string destinationRoomId = corridor.FirstRoomId == coordinator.CurrentPlan.StartRoomId
                ? corridor.SecondRoomId
                : corridor.FirstRoomId;

            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            ProceduralMinimapPresenter minimap = Object.FindAnyObjectByType<ProceduralMinimapPresenter>();
            int minimapBuilds = minimap.TextureBuildCount;
            battle.Player.transform.position = ProceduralGeometryProjection.CellCenter(traversed);
            Physics2D.SyncTransforms();
            yield return null;

            Assert.That(coordinator.Exploration.CurrentRoomId,
                Is.EqualTo(coordinator.CurrentPlan.StartRoomId));
            Assert.That(coordinator.Exploration.VisitedRoomIds, Does.Not.Contain(destinationRoomId));
            Assert.That(coordinator.Exploration.HardRevealedCells, Contains.Item(traversed));
            Assert.That(coordinator.Exploration.HardRevealedCells, Has.No.Member(untraversed));
            Tilemap fog = Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include)
                .Single(map => map.name == "FogTilemap");
            Assert.That(fog.GetColor(ProceduralGeometryProjection.TileCell(traversed)).a, Is.Zero);
            Assert.That(minimap.TextureBuildCount, Is.EqualTo(minimapBuilds),
                "Corridor fog updates must not rebuild the unchanged minimap silhouette.");

            battle.Player.transform.position = ProceduralGeometryProjection.CellCenter(start);
            Physics2D.SyncTransforms();
            yield return null;

            Assert.That(coordinator.Exploration.HardRevealedCells, Contains.Item(traversed));
        }

        [UnityTest]
        public IEnumerator DedicatedScene_CommitFailureRestoresLastValidFloor()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadCoordinator(42, value => coordinator = value);
            DungeonFloorPlan previousPlan = coordinator.CurrentPlan;
            int previousVersion = coordinator.GenerationVersion;
            int? previousSeed = coordinator.CurrentSeed;
            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            Vector3 previousPosition = battle.Player.transform.position;
            GameObject previousGeometry = Object.FindObjectsByType<Transform>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(item => item.name == "GeneratedFloorGeometry" && item.gameObject.activeInHierarchy)
                .gameObject;

            coordinator.ConfigureCommitValidationForTests(_ =>
                throw new System.InvalidOperationException("Injected commit validation failure."));
            LogAssert.Expect(LogType.Error, new Regex("Floor commit failed:.*Injected commit validation failure"));
            yield return coordinator.GenerateNewFloor(43);
            yield return null;
            coordinator.ConfigureCommitValidationForTests(null);

            Assert.That(coordinator.CurrentPlan, Is.SameAs(previousPlan));
            Assert.That(coordinator.GenerationVersion, Is.EqualTo(previousVersion));
            Assert.That(coordinator.CurrentSeed, Is.EqualTo(previousSeed));
            Assert.That(previousGeometry.activeInHierarchy, Is.True);
            Assert.That(battle.Player.transform.position, Is.EqualTo(previousPosition));
            Assert.That(Object.FindObjectsByType<Transform>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Count(item => item.name == "GeneratedFloorGeometry" && item.gameObject.activeInHierarchy),
                Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator DedicatedScene_CommitFailureRetryUsesNewSeedAndClearsErrorState()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadCoordinator(42, value => coordinator = value);
            ProceduralLevelLoadingPresenter loading =
                Object.FindAnyObjectByType<ProceduralLevelLoadingPresenter>();
            coordinator.ConfigureCommitValidationForTests(_ =>
                throw new System.InvalidOperationException("Injected retry validation failure."));
            LogAssert.Expect(LogType.Error, new Regex("Floor commit failed:.*Injected retry validation failure"));

            yield return coordinator.GenerateNewFloor(43);

            Assert.That(coordinator.LastFailedSeed, Is.EqualTo(43));
            Assert.That(coordinator.LastGenerationError,
                Does.Contain("Injected retry validation failure"));
            Assert.That(loading.IsErrorVisible, Is.True);
            Assert.That(Object.FindAnyObjectByType<ActionBattleController>().Player.SuppressAllInput, Is.True);
            coordinator.ConfigureCommitValidationForTests(null);
            coordinator.RetryFailedGeneration();
            for (int frame = 0; frame < 180 && loading.IsVisible; frame++)
            {
                yield return null;
            }

            Assert.That(coordinator.CurrentSeed, Is.Not.EqualTo(43));
            Assert.That(coordinator.LastFailedSeed, Is.Null);
            Assert.That(coordinator.LastGenerationError, Is.Null);
            Assert.That(loading.IsVisible, Is.False);
            Assert.That(Object.FindAnyObjectByType<ActionBattleController>().Player.SuppressAllInput, Is.False);
        }

        [UnityTest]
        public IEnumerator DedicatedScene_OverlappingGenerationRequestsCommitOnlyFirstRequest()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadCoordinator(7, value => coordinator = value);
            int previousVersion = coordinator.GenerationVersion;
            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            ProceduralLevelLoadingPresenter loading = Object.FindAnyObjectByType<ProceduralLevelLoadingPresenter>();

            Coroutine first = coordinator.GenerateNewFloor(42);
            Coroutine second = coordinator.GenerateNewFloor(43);
            Assert.That(second, Is.SameAs(first));
            Assert.That(loading.IsVisible, Is.True);
            Assert.That(battle.Player.SuppressCombatInput, Is.True);
            Assert.That(battle.Player.SuppressAllInput, Is.True);
            yield return first;
            yield return null;

            Assert.That(coordinator.GenerationVersion, Is.EqualTo(previousVersion + 1));
            Assert.That(coordinator.CurrentSeed, Is.EqualTo(42));
            Assert.That(loading.IsVisible, Is.False);
            Assert.That(battle.Player.SuppressCombatInput, Is.False);
            Assert.That(battle.Player.SuppressAllInput, Is.False);
        }

        [UnityTest]
        public IEnumerator DedicatedScene_DisablingDuringLoadingRestoresOwnedInputState()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadCoordinator(7, value => coordinator = value);
            int previousVersion = coordinator.GenerationVersion;
            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            ProceduralLevelLoadingPresenter loading = Object.FindAnyObjectByType<ProceduralLevelLoadingPresenter>();

            coordinator.GenerateNewFloor(42);
            Assert.That(loading.IsVisible, Is.True);
            Assert.That(battle.Player.SuppressCombatInput, Is.True);
            Assert.That(battle.Player.SuppressAllInput, Is.True);
            coordinator.gameObject.SetActive(false);
            yield return null;

            Assert.That(loading.IsVisible, Is.False);
            Assert.That(battle.Player.SuppressCombatInput, Is.False);
            Assert.That(battle.Player.SuppressAllInput, Is.False);
            Assert.That(coordinator.GenerationVersion, Is.EqualTo(previousVersion));
            coordinator.gameObject.SetActive(true);
        }

        [UnityTest]
        public IEnumerator DedicatedScene_PlayerDeathShowsGameOverInsteadOfFreezingSilently()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;

            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            GameOverPanelPresenter panel = Object.FindFirstObjectByType<GameOverPanelPresenter>(
                FindObjectsInactive.Include);
            Assert.That(battle, Is.Not.Null);
            Assert.That(battle.Player.PlayerState, Is.Not.Null);
            Assert.That(panel, Is.Not.Null);
            Assert.That(panel.gameObject.activeSelf, Is.False);

            battle.Player.PlayerState.ApplyDamage(battle.Player.PlayerState.CurrentHealth);
            yield return new WaitForSecondsRealtime(1.4f);

            Assert.That(panel.gameObject.activeSelf, Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            Object.FindAnyObjectByType<TimeScaleController>()?.RequestNormalTime();
        }

        [UnityTest]
        public IEnumerator DedicatedScene_EntersModernCardModeWithBoundFiveCardHand()
        {
            Scene scene = EditorSceneManager.LoadSceneInPlayMode(
                ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            ProceduralLevelCoordinator coordinator = null;
            for (int frame = 0; frame < 120; frame++)
            {
                coordinator = Object.FindObjectsByType<ProceduralLevelCoordinator>(
                        FindObjectsInactive.Exclude)
                    .FirstOrDefault(candidate => candidate.gameObject.scene == scene);
                if (coordinator != null && scene.isLoaded && coordinator.CurrentPlan != null)
                {
                    break;
                }

                yield return null;
            }

            Assert.That(coordinator, Is.Not.Null);
            yield return coordinator.GenerateNewFloor(42);
            yield return null;
            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            DungeonRoomGeometryPlan room = coordinator.CurrentPlan.Geometry.RoomById("C1");
            battle.Player.transform.position = ProceduralGeometryProjection.CellCenter(room.CenterAnchor);
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(battle.ActiveRoom, Is.Not.Null);
            Assert.That(battle.ActiveRoom.Enemies, Is.Not.Empty);

            ProceduralMinimapPresenter minimap = Object.FindAnyObjectByType<ProceduralMinimapPresenter>();
            Assert.That(minimap.IsVisibleForCurrentMode, Is.False);
            CanvasGroup minimapCanvas = GameObject.Find("ProceduralMinimapPanel")
                .GetComponent<CanvasGroup>();
            Assert.That(minimapCanvas.alpha, Is.Zero);

            BattleModeController mode = Object.FindAnyObjectByType<BattleModeController>();
            MethodInfo enterCardMode = typeof(BattleModeController).GetMethod(
                "EnterCardMode",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(enterCardMode, Is.Not.Null);
            enterCardMode.Invoke(mode, new object[] { battle.ActiveRoom.Enemies[0] });
            yield return null;

            CardBattleHudPresenter cardHud = Object.FindFirstObjectByType<CardBattleHudPresenter>(
                FindObjectsInactive.Include);
            Assert.That(battle.Context.CurrentBattleMode, Is.EqualTo(BattleMode.CardMode));
            Assert.That(mode.HasActiveCardSession, Is.True);
            Assert.That(cardHud.gameObject.activeInHierarchy, Is.True);
            Assert.That(Object.FindObjectsByType<CardView>(FindObjectsInactive.Exclude), Has.Length.EqualTo(5));
            Assert.That(minimap.IsVisibleForCurrentMode, Is.False);
            Assert.That(minimapCanvas.alpha, Is.Zero);

            for (int frame = 0; frame < 180 && battle.ActiveRoom != null; frame++)
            {
                foreach (EnemyState enemy in battle.Context.EnemyStates
                             .Where(enemy => !enemy.IsDead)
                             .ToArray())
                {
                    enemy.ApplyDamage(enemy.MaxHealth);
                }

                yield return null;
                if (battle.ActiveRoom != null)
                {
                    Assert.That(minimap.IsVisibleForCurrentMode, Is.False);
                    Assert.That(minimapCanvas.alpha, Is.Zero);
                }
            }

            Assert.That(battle.ActiveRoom, Is.Null);
            Assert.That(battle.Context.BattleResult, Is.EqualTo(BattleResult.Victory));
            Assert.That(minimap.IsVisibleForCurrentMode, Is.True);
            yield return null;
            Assert.That(minimapCanvas.alpha, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator GameScene_MinimapUsesVisitedFrontierAndFinalMarkerHierarchy()
        {
            Scene scene = EditorSceneManager.LoadSceneInPlayMode(
                GameScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            ProceduralLevelCoordinator coordinator = null;
            for (int frame = 0; frame < 180; frame++)
            {
                coordinator = Object.FindObjectsByType<ProceduralLevelCoordinator>(
                        FindObjectsInactive.Exclude)
                    .FirstOrDefault(candidate => candidate.gameObject.scene == scene);
                if (coordinator != null && coordinator.CurrentPlan != null)
                {
                    break;
                }

                yield return null;
            }

            Assert.That(coordinator, Is.Not.Null);
            yield return null;

            ProceduralMinimapPresenter minimap = Object.FindObjectsByType<ProceduralMinimapPresenter>(
                    FindObjectsInactive.Include)
                .Single(candidate => candidate.gameObject.scene == scene);
            DungeonFloorPlan plan = coordinator.CurrentPlan;
            RoomExplorationState exploration = coordinator.Exploration;
            var expectedRooms = exploration.VisitedRoomIds
                .Concat(exploration.VisitedRoomIds.SelectMany(plan.NeighbourRoomIds))
                .ToHashSet();
            Assert.That(minimap.Snapshot.Rooms.Select(room => room.RoomId), Is.EquivalentTo(expectedRooms));
            Assert.That(minimap.Snapshot.Corridors.All(corridor =>
            {
                DungeonConnectionPlan connection = plan.ConnectionById(corridor.ConnectionId);
                return exploration.VisitedRoomIds.Contains(connection.FirstRoomId)
                    || exploration.VisitedRoomIds.Contains(connection.SecondRoomId);
            }), Is.True);

            Transform markerRoot = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Single(candidate => candidate.name == "Markers");
            Transform template = markerRoot.Find("UnknownRoomMarkerTemplate");
            Transform player = markerRoot.Find("PlayerMarker");
            Assert.That(template, Is.Not.Null);
            Assert.That(player, Is.Not.Null);
            Assert.That(template.Find("BossRoomIcon"), Is.Not.Null);
            Assert.That(template.Find("SafeChestRoomIcon"), Is.Not.Null);
            Transform playerDot = player.Find("PlayerDot");
            Assert.That(playerDot, Is.Not.Null);
            Assert.That(playerDot.localRotation, Is.EqualTo(Quaternion.identity));
        }

        [UnityTest]
        public IEnumerator DedicatedScene_RestoresCarriedNonBasicWeaponsAndAmmo()
        {
            string[] weaponIds =
            {
                StandardWeaponIds.Rifle,
                StandardWeaponIds.Flamethrower
            };
            foreach (string weaponId in weaponIds)
            {
                RunProgress.ResetRun();
                RunProgress.AdvanceFloor(
                    deckCards: null,
                    weaponIds: new[] { StandardWeaponIds.Sniper, weaponId },
                    equippedWeaponId: weaponId,
                    magazineAmmo: 3,
                    reserveAmmo: 7);
                Scene scene = EditorSceneManager.LoadSceneInPlayMode(
                    ScenePath,
                    new LoadSceneParameters(LoadSceneMode.Single));
                ActionBattleController battle = null;
                for (int frame = 0; frame < 120; frame++)
                {
                    battle = Object.FindObjectsByType<ActionBattleController>(
                            FindObjectsInactive.Exclude)
                        .FirstOrDefault(candidate => candidate.gameObject.scene == scene);
                    if (battle != null && battle.Player != null && battle.Player.Weapon != null)
                    {
                        break;
                    }

                    yield return null;
                }

                Assert.That(battle, Is.Not.Null, weaponId);
                Assert.That(battle.WeaponInventory.EquippedWeaponId, Is.EqualTo(weaponId));
                Assert.That(battle.Player.Weapon.CurrentMagazineAmmo, Is.EqualTo(3));
                Assert.That(battle.Player.Weapon.CurrentReserveAmmo, Is.EqualTo(7));
            }
        }

        private sealed class FixedPitTimeSource : IHazardPitTimeSource
        {
            public FixedPitTimeSource(float deltaTime) => DeltaTime = deltaTime;

            public float DeltaTime { get; }
        }

        private static IEnumerator LoadCoordinator(
            int seed,
            System.Action<ProceduralLevelCoordinator> completed)
        {
            Scene scene = EditorSceneManager.LoadSceneInPlayMode(
                ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            ProceduralLevelCoordinator coordinator = null;
            for (int frame = 0; frame < 120; frame++)
            {
                coordinator = Object.FindObjectsByType<ProceduralLevelCoordinator>(
                        FindObjectsInactive.Exclude)
                    .FirstOrDefault(candidate => candidate.gameObject.scene == scene);
                if (coordinator != null && coordinator.CurrentPlan != null)
                {
                    break;
                }

                yield return null;
            }

            Assert.That(coordinator, Is.Not.Null);
            yield return coordinator.GenerateNewFloor(seed);
            yield return null;
            completed(coordinator);
        }

        private static IEnumerable<DungeonCell> CellsInBounds(Bounds bounds)
        {
            int xMin = Mathf.RoundToInt(bounds.min.x);
            int yMin = Mathf.RoundToInt(bounds.min.y);
            int xMax = Mathf.RoundToInt(bounds.max.x);
            int yMax = Mathf.RoundToInt(bounds.max.y);
            for (int y = yMin; y < yMax; y++)
            {
                for (int x = xMin; x < xMax; x++)
                {
                    yield return new DungeonCell(x, y);
                }
            }
        }

        private static void AssertDistinctRoomEntryVolumesCannotSharePlayerFootprint(
            IReadOnlyList<Room> rooms,
            IReadOnlyDictionary<Room, BoxCollider2D[]> entryTriggersByRoom,
            CircleCollider2D playerCollider)
        {
            Assert.That(playerCollider, Is.Not.Null);
            float playerFootprintDiameter = Mathf.Max(
                playerCollider.bounds.size.x,
                playerCollider.bounds.size.y);
            Assert.That(playerFootprintDiameter, Is.GreaterThan(0f));

            for (int firstRoomIndex = 0; firstRoomIndex < rooms.Count; firstRoomIndex++)
            {
                Room firstRoom = rooms[firstRoomIndex];
                for (int secondRoomIndex = firstRoomIndex + 1;
                     secondRoomIndex < rooms.Count;
                     secondRoomIndex++)
                {
                    Room secondRoom = rooms[secondRoomIndex];
                    foreach (BoxCollider2D firstTrigger in entryTriggersByRoom[firstRoom])
                    {
                        foreach (BoxCollider2D secondTrigger in entryTriggersByRoom[secondRoom])
                        {
                            ColliderDistance2D separation = firstTrigger.Distance(secondTrigger);
                            Assert.That(separation.isValid, Is.True,
                                $"{firstRoom.name}/{secondRoom.name} entry-volume distance must be valid.");
                            Assert.That(separation.distance, Is.GreaterThan(playerFootprintDiameter),
                                $"{firstRoom.name}/{secondRoom.name} entry volumes are only "
                                + $"{separation.distance:0.###} apart for a "
                                + $"{playerFootprintDiameter:0.###}-wide player footprint.");
                        }
                    }
                }
            }
        }
    }
}
