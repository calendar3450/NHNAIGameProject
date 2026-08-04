using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Game.ActionMode;
using Game.Battle;
using Game.Core.Runtime;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    public sealed class ProceduralRoomCombatPlayModeTests
    {
        private const string ScenePath = "Assets/Scenes/Development/Dev_ProceduralLevel.unity";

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

            int oldGeneration = coordinator.GenerationVersion;
            coordinator.GenerateNewFloor(8);
            yield return null;
            oldRoom.MarkCleared();

            Assert.That(coordinator.GenerationVersion, Is.EqualTo(oldGeneration + 1));
            Assert.That(battle.ActiveRoom, Is.Null);
            Assert.That(battle.Context, Is.Null);
            Assert.That(coordinator.Exploration.CurrentRoomId, Is.EqualTo(coordinator.CurrentPlan.StartRoomId));
            Assert.That(coordinator.Exploration.ClearedRoomIds, Does.Not.Contain("C1"));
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
            coordinator.GenerateNewFloor(seed);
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
    }
}
