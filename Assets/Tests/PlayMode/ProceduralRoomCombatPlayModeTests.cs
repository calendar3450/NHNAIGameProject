using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.ActionMode;
using Game.Battle;
using Game.Core.Runtime;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using Game.Rewards;
using Game.UI.Rewards;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    public sealed class ProceduralRoomCombatPlayModeTests
    {
        private const string ScenePath = "Assets/Scenes/Development/Dev_ProceduralLevel.unity";

        [UnityTearDown]
        public IEnumerator RestoreSharedPlayModeState()
        {
            Time.timeScale = 1f;
            RunProgress.ResetRun();

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid() && activeScene.isLoaded && activeScene.path == ScenePath)
            {
                Scene cleanupScene = SceneManager.CreateScene(
                    $"ProceduralRoomCombatCleanup_{Time.frameCount}");
                SceneManager.SetActiveScene(cleanupScene);
                yield return SceneManager.UnloadSceneAsync(activeScene);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator DirectRooms_LockAndAssignedBandRoomReinforcesFromOwningGeometry()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadFloor(42, value => coordinator = value);
            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            DungeonRoomPlan reinforcementRoom = coordinator.CurrentPlan.Rooms
                .Where(room => room.Kind == DungeonRoomKind.DirectCombat)
                .OrderBy(room => coordinator.CurrentPlan.GetShortestGraphDistance(
                    coordinator.CurrentPlan.StartRoomId,
                    room.Id))
                .First(room => room.EncounterBand != NormalEnemyEncounterBand.Early);
            DungeonRoomPlan[] roomsBeforeReinforcement = coordinator.CurrentPlan.Rooms
                .Where(room => room.Kind == DungeonRoomKind.DirectCombat)
                .Where(room => coordinator.CurrentPlan.GetShortestGraphDistance(
                    coordinator.CurrentPlan.StartRoomId,
                    room.Id) < coordinator.CurrentPlan.GetShortestGraphDistance(
                    coordinator.CurrentPlan.StartRoomId,
                    reinforcementRoom.Id))
                .OrderBy(room => coordinator.CurrentPlan.GetShortestGraphDistance(
                    coordinator.CurrentPlan.StartRoomId,
                    room.Id))
                .ToArray();

            foreach (DungeonRoomPlan roomPlan in roomsBeforeReinforcement)
            {
                yield return EnterRoom(coordinator, battle, roomPlan.Id);
                Assert.That(battle.ActiveRoom.name, Is.EqualTo(roomPlan.Id));
                Assert.That(ActiveDoorCount(), Is.GreaterThan(0));
                KillEveryEnemy(battle.Context);
                yield return null;
                Assert.That(battle.ActiveRoom, Is.Null);
                Assert.That(ActiveDoorCount(), Is.Zero);
            }

            yield return EnterRoom(coordinator, battle, reinforcementRoom.Id);
            RoomEncounterPlan expectedEncounter = NormalEnemyEncounterPolicy.CreatePlan(
                coordinator.CurrentPlan.GetShortestGraphDistance(
                    coordinator.CurrentPlan.StartRoomId,
                    reinforcementRoom.Id),
                reinforcementRoom.EncounterBand);
            Assert.That(expectedEncounter.ReinforcementWeakEnemyCount, Is.GreaterThan(0));
            int initialCount = battle.Context.EnemyStates.Count;
            Assert.That(initialCount, Is.EqualTo(expectedEncounter.InitialEnemyCount));
            EnemyState first = battle.Context.EnemyStates.First(state => !state.IsDead);
            first.ApplyDamage(first.MaxHealth);
            yield return null;
            Assert.That(battle.Context.EnemyStates.Count, Is.GreaterThan(initialCount));
            Assert.That(ActiveDoorCount(), Is.GreaterThan(0));

            KillEveryEnemy(battle.Context);
            yield return null;
            Assert.That(battle.ActiveRoom, Is.Null);
            Assert.That(ActiveDoorCount(), Is.Zero);
            Assert.That(coordinator.Exploration.ClearedRoomIds, Contains.Item(reinforcementRoom.Id));
        }

        [UnityTest]
        public IEnumerator SameWallDoors_LockAndUnlockTogether()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadFloor(42, value => coordinator = value);
            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            string[] pathToHub = { "C1", "C2", "Branch1", "Branch2" };
            foreach (string roomId in pathToHub.Take(pathToHub.Length - 1))
            {
                yield return EnterRoom(coordinator, battle, roomId);
                KillEveryEnemy(battle.Context);
                yield return null;
            }

            const string hubRoomId = "Branch2";
            DungeonRoomGeometryPlan hubGeometry = coordinator.CurrentPlan.Geometry.RoomById(hubRoomId);
            DungeonDoorGeometryPlan[] sameWallDoors = hubGeometry.Doors
                .GroupBy(door => door.Direction)
                .Select(group => group.ToArray())
                .Single(group => group.Length == 2);
            DoorCloseVisual[] blockers = Object
                .FindObjectsByType<DoorCloseVisual>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(blocker => sameWallDoors.Any(door =>
                    blocker.gameObject.name == $"Door_{hubRoomId}_{door.DoorId}"))
                .ToArray();
            Assert.That(blockers, Has.Length.EqualTo(2));
            Assert.That(blockers.All(blocker => !blocker.gameObject.activeInHierarchy), Is.True);

            yield return EnterRoom(coordinator, battle, hubRoomId);
            Assert.That(blockers.All(blocker => blocker.gameObject.activeInHierarchy), Is.True);
            Assert.That(blockers.All(blocker => blocker.GetComponent<BoxCollider2D>().enabled), Is.True);

            KillEveryEnemy(battle.Context);
            yield return null;
            Assert.That(blockers.All(blocker => !blocker.gameObject.activeInHierarchy), Is.True);
        }

        [UnityTest]
        public IEnumerator NonAdjacentCombatEntry_IsRejectedWithoutMutatingExplorationBattleOrDoors()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadFloor(42, value => coordinator = value);
            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            DungeonRoomPlan nonAdjacentPlan = coordinator.CurrentPlan.Rooms
                .Where(room => room.Kind == DungeonRoomKind.DirectCombat)
                .First(room => coordinator.CurrentPlan.GetShortestGraphDistance(
                    coordinator.Exploration.CurrentRoomId,
                    room.Id) > 1);
            Room nonAdjacentRoom = FindCombatRoom(nonAdjacentPlan.Id);
            string currentBefore = coordinator.Exploration.CurrentRoomId;
            string[] visitedBefore = coordinator.Exploration.VisitedRoomIds.ToArray();
            DungeonCell[] revealedBefore = coordinator.Exploration.HardRevealedCells.ToArray();
            int revisionBefore = coordinator.Exploration.Revision;
            string[] doorStatesBefore = DoorBlockerStateSnapshot();

            NotifyProceduralEntry(nonAdjacentRoom, battle.Player.GetComponent<Collider2D>());
            yield return null;

            Assert.That(coordinator.Exploration.CurrentRoomId, Is.EqualTo(currentBefore));
            Assert.That(coordinator.Exploration.VisitedRoomIds, Is.EquivalentTo(visitedBefore));
            Assert.That(coordinator.Exploration.Revision, Is.EqualTo(revisionBefore));
            Assert.That(coordinator.Exploration.HardRevealedCells, Is.EquivalentTo(revealedBefore));
            Assert.That(battle.ActiveRoom, Is.Null);
            Assert.That(DoorBlockerStateSnapshot(), Is.EqualTo(doorStatesBefore));
        }

        [UnityTest]
        public IEnumerator AdjacentCombatEntry_UpdatesExplorationBeforeEnteredEventAndEntersOnce()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadFloor(42, value => coordinator = value);
            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            DungeonRoomPlan adjacentPlan = coordinator.CurrentPlan.Rooms
                .Where(room => room.Kind == DungeonRoomKind.DirectCombat)
                .First(room => coordinator.CurrentPlan.AreConnected(
                    coordinator.Exploration.CurrentRoomId,
                    room.Id));
            Room adjacentRoom = FindCombatRoom(adjacentPlan.Id);
            int enteredCount = 0;
            string currentRoomAtEntered = null;
            adjacentRoom.OnPlayerEntered += enteredRoom =>
            {
                enteredCount++;
                currentRoomAtEntered = coordinator.Exploration.CurrentRoomId;
                Assert.That(enteredRoom, Is.SameAs(adjacentRoom));
            };

            Collider2D playerCollider = battle.Player.GetComponent<Collider2D>();
            NotifyProceduralEntry(adjacentRoom, playerCollider);
            NotifyProceduralEntry(adjacentRoom, playerCollider);
            yield return null;

            Assert.That(currentRoomAtEntered, Is.EqualTo(adjacentPlan.Id));
            Assert.That(coordinator.Exploration.CurrentRoomId, Is.EqualTo(adjacentPlan.Id));
            Assert.That(enteredCount, Is.EqualTo(1));
            Assert.That(battle.ActiveRoom, Is.SameAs(adjacentRoom));
        }

        [UnityTest]
        public IEnumerator ActiveCombat_DifferentAdjacentRoomEntryCannotSplitExplorationOrMutateDoors()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadFloor(42, value => coordinator = value);
            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            const string activeRoomId = "C1";
            yield return EnterRoom(coordinator, battle, activeRoomId);
            Room activeRoom = battle.ActiveRoom;
            DungeonRoomPlan adjacentCombatPlan = coordinator.CurrentPlan
                .NeighbourRoomIds(activeRoomId)
                .Select(coordinator.CurrentPlan.RoomById)
                .First(room => room.Kind == DungeonRoomKind.DirectCombat);
            Room adjacentRoom = FindCombatRoom(adjacentCombatPlan.Id);
            string[] visitedBefore = coordinator.Exploration.VisitedRoomIds.ToArray();
            DungeonCell[] revealedBefore = coordinator.Exploration.HardRevealedCells.ToArray();
            int revisionBefore = coordinator.Exploration.Revision;
            string[] doorStatesBefore = DoorBlockerStateSnapshot();

            NotifyProceduralEntry(adjacentRoom, battle.Player.GetComponent<Collider2D>());
            yield return null;

            Assert.That(coordinator.Exploration.CurrentRoomId, Is.EqualTo(activeRoomId));
            Assert.That(coordinator.Exploration.VisitedRoomIds, Is.EquivalentTo(visitedBefore));
            Assert.That(coordinator.Exploration.Revision, Is.EqualTo(revisionBefore));
            Assert.That(coordinator.Exploration.HardRevealedCells, Is.EquivalentTo(revealedBefore));
            Assert.That(battle.ActiveRoom, Is.SameAs(activeRoom));
            Assert.That(DoorBlockerStateSnapshot(), Is.EqualTo(doorStatesBefore));
        }

        [UnityTest]
        public IEnumerator DeadPlayerCombatEntry_IsRejectedWithoutMutatingExplorationBattleOrDoors()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadFloor(42, value => coordinator = value);
            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            DungeonRoomPlan adjacentPlan = coordinator.CurrentPlan.Rooms
                .Where(room => room.Kind == DungeonRoomKind.DirectCombat)
                .First(room => coordinator.CurrentPlan.AreConnected(
                    coordinator.Exploration.CurrentRoomId,
                    room.Id));
            Room adjacentRoom = FindCombatRoom(adjacentPlan.Id);
            CombatantBinder playerBinder = battle.Player.GetComponent<CombatantBinder>();
            playerBinder.State.ApplyDamage(playerBinder.State.MaxHealth);
            Assert.That(playerBinder.State.IsDead, Is.True);
            string currentBefore = coordinator.Exploration.CurrentRoomId;
            string[] visitedBefore = coordinator.Exploration.VisitedRoomIds.ToArray();
            DungeonCell[] revealedBefore = coordinator.Exploration.HardRevealedCells.ToArray();
            int revisionBefore = coordinator.Exploration.Revision;
            string[] doorStatesBefore = DoorBlockerStateSnapshot();
            int enteredCount = 0;
            adjacentRoom.OnPlayerEntered += _ => enteredCount++;

            NotifyProceduralEntry(adjacentRoom, battle.Player.GetComponent<Collider2D>());
            yield return null;

            Assert.That(coordinator.Exploration.CurrentRoomId, Is.EqualTo(currentBefore));
            Assert.That(coordinator.Exploration.VisitedRoomIds, Is.EquivalentTo(visitedBefore));
            Assert.That(coordinator.Exploration.Revision, Is.EqualTo(revisionBefore));
            Assert.That(coordinator.Exploration.HardRevealedCells, Is.EquivalentTo(revealedBefore));
            Assert.That(battle.ActiveRoom, Is.Null);
            Assert.That(enteredCount, Is.Zero);
            Assert.That(DoorBlockerStateSnapshot(), Is.EqualTo(doorStatesBefore));
        }

        [UnityTest]
        public IEnumerator RegenerateDuringCombat_OldRoomCannotMutateNewFloor()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadFloor(7, value => coordinator = value);
            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            Room oldRoom = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(room => room.name == "C1");
            typeof(ActionBattleController).GetMethod(
                    "HandleRoomEntered",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(battle, new object[] { oldRoom });
            Assert.That(oldRoom, Is.Not.Null);
            Assert.That(battle.ActiveRoom, Is.SameAs(oldRoom));

            var staleAuthorization = (Func<Room, bool>)typeof(Room)
                .GetField(
                    "_proceduralEntryAuthorization",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(oldRoom);
            Assert.That(staleAuthorization, Is.Not.Null);

            int oldGeneration = coordinator.GenerationVersion;
            yield return coordinator.GenerateNewFloor(8);
            yield return null;
            string currentBeforeStaleEntry = coordinator.Exploration.CurrentRoomId;
            string[] visitedBeforeStaleEntry = coordinator.Exploration.VisitedRoomIds.ToArray();
            int revisionBeforeStaleEntry = coordinator.Exploration.Revision;
            Assert.That(staleAuthorization(oldRoom), Is.False);
            oldRoom.MarkCleared();

            Assert.That(coordinator.GenerationVersion, Is.EqualTo(oldGeneration + 1));
            Assert.That(battle.ActiveRoom, Is.Null);
            Assert.That(battle.Context, Is.Null);
            Assert.That(coordinator.Exploration.CurrentRoomId, Is.EqualTo(currentBeforeStaleEntry));
            Assert.That(coordinator.Exploration.VisitedRoomIds, Is.EquivalentTo(visitedBeforeStaleEntry));
            Assert.That(coordinator.Exploration.Revision, Is.EqualTo(revisionBeforeStaleEntry));
            Assert.That(coordinator.Exploration.ClearedRoomIds, Does.Not.Contain("C1"));
        }

        [UnityTest]
        public IEnumerator BossPortal_OpensOnlyAfterBossRewardIsResolved()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadFloor(42, value => coordinator = value);
            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            string[] directRoute = { "C1", "C2", "C3", "C4", "C5", "C6", "Boss" };
            foreach (string roomId in directRoute)
            {
                yield return EnterRoom(coordinator, battle, roomId);
                KillEveryEnemy(battle.Context);
                yield return null;
                yield return null;
            }

            FloorPortal portal = Object.FindAnyObjectByType<FloorPortal>();
            Assert.That(portal, Is.Not.Null);
            Assert.That(portal.IsOpen, Is.False, "Boss clear alone must not open the portal.");

            RewardChest chest = Object.FindAnyObjectByType<RewardChest>(FindObjectsInactive.Include);
            for (int frame = 0; frame < 30 && !chest.GetComponent<SpriteRenderer>().enabled; frame++)
            {
                yield return null;
            }
            Assert.That(chest.GetComponent<SpriteRenderer>().enabled, Is.True);
            DungeonCell bossCenter = coordinator.CurrentPlan.Geometry
                .RoomById(coordinator.CurrentPlan.BossRoomId).CenterAnchor;
            Assert.That((Vector2)chest.transform.position,
                Is.EqualTo(ProceduralGeometryProjection.CellCenter(bossCenter)));
            battle.Player.transform.position = chest.transform.position;
            Physics2D.SyncTransforms();
            yield return new WaitForSeconds(0.7f);
            typeof(RewardChest).GetMethod(
                    "OnTriggerStay2D",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(chest, new object[] { battle.Player.GetComponent<Collider2D>() });
            yield return new WaitForSecondsRealtime(0.5f);

            if (!portal.IsOpen)
            {
                RewardFlowController rewards = Object.FindAnyObjectByType<RewardFlowController>();
                Assert.That(rewards.TrySkipCurrentReward(), Is.True);
                yield return null;
            }

            Assert.That(portal.IsOpen, Is.True);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(7));
        }

        [UnityTest]
        public IEnumerator SafeChest_SkipCompletesOnceAndCannotRearmConsumedRoom()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadFloor(42, value => coordinator = value);
            DungeonRoomPlan safeRoom = coordinator.CurrentPlan.Rooms
                .Single(room => room.Kind == DungeonRoomKind.SafeChest);
            string[] path = ShortestPath(
                coordinator.CurrentPlan,
                coordinator.CurrentPlan.StartRoomId,
                safeRoom.Id);
            for (int index = 1; index < path.Length - 1; index++)
            {
                coordinator.EnterPassiveRoom(path[index], coordinator.GenerationVersion);
            }

            Vector3 chestPosition = ProceduralGeometryProjection.CellCenter(
                coordinator.CurrentPlan.Geometry.RoomById(safeRoom.Id).CenterAnchor);
            coordinator.EnterSafeChestRoom(safeRoom.Id, chestPosition, coordinator.GenerationVersion);
            RewardChest chest = Object.FindAnyObjectByType<RewardChest>(FindObjectsInactive.Include);
            RewardFlowController rewards = Object.FindAnyObjectByType<RewardFlowController>();
            Assert.That(chest.GetComponent<SpriteRenderer>().enabled, Is.True);
            int completedBefore = RunProgress.CompletedRewardOpportunityCount;

            typeof(RewardFlowController).GetMethod(
                    "HandleChestOpened",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(rewards, null);
            Assert.That(rewards.TrySkipCurrentReward(), Is.True);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(completedBefore + 1));
            Assert.That(coordinator.Exploration.ClearedRoomIds, Contains.Item(safeRoom.Id));

            string neighbour = coordinator.CurrentPlan.NeighbourRoomIds(safeRoom.Id).First();
            coordinator.EnterPassiveRoom(neighbour, coordinator.GenerationVersion);
            coordinator.EnterSafeChestRoom(safeRoom.Id, chestPosition, coordinator.GenerationVersion);
            Assert.That(chest.GetComponent<SpriteRenderer>().enabled, Is.False);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(completedBefore + 1));
        }

        [UnityTest]
        public IEnumerator SafeChest_LeavingUnopenedCountsOnceAndStaleGenerationCannotRearm()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadFloor(43, value => coordinator = value);
            DungeonRoomPlan safeRoom = coordinator.CurrentPlan.Rooms
                .Single(room => room.Kind == DungeonRoomKind.SafeChest);
            string[] path = ShortestPath(
                coordinator.CurrentPlan,
                coordinator.CurrentPlan.StartRoomId,
                safeRoom.Id);
            for (int index = 1; index < path.Length - 1; index++)
            {
                coordinator.EnterPassiveRoom(path[index], coordinator.GenerationVersion);
            }

            int staleVersion = coordinator.GenerationVersion;
            Vector3 chestPosition = ProceduralGeometryProjection.CellCenter(
                coordinator.CurrentPlan.Geometry.RoomById(safeRoom.Id).CenterAnchor);
            coordinator.EnterSafeChestRoom(safeRoom.Id, chestPosition, staleVersion);
            int completedBefore = RunProgress.CompletedRewardOpportunityCount;
            string neighbour = coordinator.CurrentPlan.NeighbourRoomIds(safeRoom.Id).First();
            coordinator.EnterPassiveRoom(neighbour, staleVersion);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(completedBefore + 1));
            Assert.That(coordinator.Exploration.ClearedRoomIds, Contains.Item(safeRoom.Id));

            yield return coordinator.GenerateNewFloor(44);
            yield return null;
            RewardChest chest = Object.FindAnyObjectByType<RewardChest>(FindObjectsInactive.Include);
            coordinator.EnterSafeChestRoom(safeRoom.Id, chestPosition, staleVersion);
            Assert.That(chest.GetComponent<SpriteRenderer>().enabled, Is.False);
        }

        [UnityTest]
        public IEnumerator SafeChest_SelectionCompletesExactlyOnce()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadFloor(45, value => coordinator = value);
            DungeonRoomPlan safeRoom = coordinator.CurrentPlan.Rooms
                .Single(room => room.Kind == DungeonRoomKind.SafeChest);
            string[] path = ShortestPath(
                coordinator.CurrentPlan,
                coordinator.CurrentPlan.StartRoomId,
                safeRoom.Id);
            for (int index = 1; index < path.Length - 1; index++)
            {
                coordinator.EnterPassiveRoom(path[index], coordinator.GenerationVersion);
            }

            Vector3 chestPosition = ProceduralGeometryProjection.CellCenter(
                coordinator.CurrentPlan.Geometry.RoomById(safeRoom.Id).CenterAnchor);
            coordinator.EnterSafeChestRoom(safeRoom.Id, chestPosition, coordinator.GenerationVersion);
            RewardFlowController rewards = Object.FindAnyObjectByType<RewardFlowController>();
            typeof(RewardFlowController).GetMethod(
                    "HandleChestOpened",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(rewards, null);
            RewardPanelPresenter panel = Object.FindAnyObjectByType<RewardPanelPresenter>(
                FindObjectsInactive.Include);
            RewardSlotView[] slots = (RewardSlotView[])typeof(RewardPanelPresenter)
                .GetField("_slots", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(panel);
            Button select = slots
                .Select(slot => (Button)typeof(RewardSlotView)
                    .GetField("_selectButton", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(slot))
                .First(button => button.interactable);
            int completedBefore = RunProgress.CompletedRewardOpportunityCount;

            select.onClick.Invoke();

            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(completedBefore + 1));
            Assert.That(coordinator.Exploration.ClearedRoomIds, Contains.Item(safeRoom.Id));
            Assert.That(rewards.TrySkipCurrentReward(), Is.False);
        }

        private static IEnumerator LoadFloor(int seed, Action<ProceduralLevelCoordinator> completed)
        {
            Time.timeScale = 1f;
            Scene scene = EditorSceneManager.LoadSceneInPlayMode(
                ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            Assert.That(scene.IsValid(), Is.True);
            ProceduralLevelCoordinator coordinator = null;
            for (int frame = 0; frame < 120; frame++)
            {
                coordinator = Object.FindAnyObjectByType<ProceduralLevelCoordinator>();
                if (coordinator != null
                    && coordinator.gameObject.scene == scene
                    && scene.isLoaded
                    && coordinator.CurrentPlan != null)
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

        private static IEnumerator EnterRoom(
            ProceduralLevelCoordinator coordinator,
            ActionBattleController battle,
            string roomId)
        {
            DungeonRoomGeometryPlan geometry = coordinator.CurrentPlan.Geometry.RoomById(roomId);
            battle.Player.transform.position = ProceduralGeometryProjection.CellCenter(geometry.CenterAnchor);
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(battle.ActiveRoom, Is.Not.Null, roomId);
        }

        private static void KillEveryEnemy(BattleContext context)
        {
            EnemyState alive;
            while ((alive = context.EnemyStates.FirstOrDefault(state => !state.IsDead)) != null)
            {
                alive.ApplyDamage(alive.MaxHealth);
            }
        }

        private static int ActiveDoorCount() => Object
            .FindObjectsByType<DoorCloseVisual>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Count(door => door.gameObject.activeInHierarchy);

        private static Room FindCombatRoom(string roomId) => Object
            .FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Single(room => room.name == roomId);

        private static void NotifyProceduralEntry(Room room, Collider2D playerCollider)
        {
            MethodInfo notifyEntry = typeof(Room).GetMethod(
                "NotifyProceduralEntry",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                new[] { typeof(Collider2D) },
                null);
            Assert.That(notifyEntry, Is.Not.Null);
            notifyEntry.Invoke(room, new object[] { playerCollider });
        }

        private static string[] DoorBlockerStateSnapshot() => Object
            .FindObjectsByType<DoorCloseVisual>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .OrderBy(door => door.gameObject.name, StringComparer.Ordinal)
            .Select(door =>
            {
                Collider2D blocker = door.GetComponent<Collider2D>();
                return $"{door.gameObject.name}:{door.gameObject.activeInHierarchy}:"
                    + $"{(blocker != null && blocker.enabled)}";
            })
            .ToArray();

        private static string[] ShortestPath(DungeonFloorPlan plan, string start, string target)
        {
            var queue = new Queue<string>();
            var previous = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [start] = null
            };
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                string current = queue.Dequeue();
                if (current == target)
                {
                    break;
                }

                foreach (string neighbour in plan.NeighbourRoomIds(current))
                {
                    if (!previous.ContainsKey(neighbour))
                    {
                        previous.Add(neighbour, current);
                        queue.Enqueue(neighbour);
                    }
                }
            }

            var result = new List<string>();
            for (string current = target; current != null; current = previous[current])
            {
                result.Add(current);
            }

            result.Reverse();
            return result.ToArray();
        }
    }
}
