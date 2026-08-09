using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Game.ActionMode;
using Game.Battle;
using Game.Core.Runtime;
using Game.Enemies;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using Game.Rewards;
using Game.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    public sealed class ProceduralCombatPromotionPlayModeTests
    {
        private const string GameScenePath = "Assets/Scenes/Game.unity";
        private const int SceneReadyFrameLimit = 180;

        [UnityTearDown]
        public IEnumerator RestoreGlobalStateAndUnloadGame()
        {
            Time.timeScale = 1f;

            Scene gameScene = SceneManager.GetSceneByPath(GameScenePath);
            if (gameScene.IsValid() && gameScene.isLoaded)
            {
                Scene cleanupScene = SceneManager.CreateScene("ProceduralCombatPromotionTestCleanup");
                SceneManager.SetActiveScene(cleanupScene);
                AsyncOperation unload = SceneManager.UnloadSceneAsync(gameScene);
                if (unload != null)
                {
                    yield return unload;
                }
            }

            RunProgress.ResetRun();
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return null;
        }

        [UnityTest]
        public IEnumerator GameScene_GeneratesOneConfiguredFloor_AndWiresIndicatorBehavior()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadGame(value => coordinator = value);
            yield return coordinator.GenerateNewFloor(42);
            yield return null;

            ProceduralLevelCoordinator[] coordinators = Object
                .FindObjectsByType<ProceduralLevelCoordinator>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None)
                .Where(candidate => candidate.gameObject.scene.path == GameScenePath)
                .ToArray();
            Assert.That(coordinators, Has.Length.EqualTo(1));
            Assert.That(coordinator.CurrentPlan, Is.Not.Null);
            Assert.That(coordinator.LastGenerationError, Is.Null.Or.Empty);
            Assert.That(GetField(coordinator, "_normalEnemyEncounterSettings"), Is.Not.Null);
            Assert.That(GetField(coordinator, "_normalEnemyEncounterCatalog"), Is.Not.Null);

            OffscreenEnemyIndicatorPresenter indicators = Object
                .FindObjectsByType<OffscreenEnemyIndicatorPresenter>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None)
                .Single(candidate => candidate.gameObject.scene.path == GameScenePath);
            Assert.That(indicators.enabled, Is.True);
            GameObject template = (GameObject)GetField(indicators, "_template");
            Assert.That(template, Is.Not.Null);
            Assert.That(
                template.GetComponentsInChildren<Image>(true).All(image => !image.raycastTarget),
                Is.True,
                "Indicator template images must not intercept UI input.");

            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            yield return EnterRoom(coordinator, battle, "C1");
            EnemyController enemy = battle.ActiveRoom.Enemies.First(candidate =>
                candidate != null && candidate.State != null && !candidate.State.IsDead);
            Camera camera = (Camera)GetField(indicators, "_camera");
            enemy.transform.position = camera.transform.position + Vector3.right * 100f + Vector3.forward * 10f;
            Physics2D.SyncTransforms();

            battle.Context.CurrentBattleMode = BattleMode.ActionMode;
            yield return null;
            Assert.That(indicators.VisibleCount, Is.GreaterThan(0));

            battle.Context.CurrentBattleMode = BattleMode.CardMode;
            yield return null;
            Assert.That(indicators.VisibleCount, Is.Zero);

            battle.Context.CurrentBattleMode = BattleMode.ActionMode;
            KillEveryEnemy(battle.Context);
            yield return null;
            Assert.That(indicators.VisibleCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator BossRewardPortalEntry_AdvancesOnce_ReloadsGameOnce_AndRestoresHealth()
        {
            ProceduralLevelCoordinator coordinator = null;
            yield return LoadGame(value => coordinator = value);
            yield return coordinator.GenerateNewFloor(42);
            yield return null;

            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            string[] directRoute = { "C1", "C2", "C3", "C4", "C5", "C6", "Boss" };
            foreach (string roomId in directRoute)
            {
                yield return EnterRoom(coordinator, battle, roomId);
                yield return ClearActiveRoom(battle, roomId);
            }

            FloorPortal portal = Object.FindAnyObjectByType<FloorPortal>();
            RewardChest chest = Object.FindAnyObjectByType<RewardChest>(FindObjectsInactive.Include);
            RewardFlowController rewards = Object.FindAnyObjectByType<RewardFlowController>();
            Assert.That(portal, Is.Not.Null);
            Assert.That(portal.IsOpen, Is.False);
            Assert.That(chest, Is.Not.Null);

            SpriteRenderer chestRenderer = chest.GetComponent<SpriteRenderer>();
            for (int frame = 0; frame < 60 && !chestRenderer.enabled; frame++)
            {
                yield return null;
            }

            Assert.That(chestRenderer.enabled, Is.True, "Boss reward chest did not arm in 60 frames.");
            InvokePrivate(rewards, "HandleChestOpened");
            if (!portal.IsOpen)
            {
                Assert.That(rewards.TrySkipCurrentReward(), Is.True);
                yield return null;
            }

            Assert.That(portal.IsOpen, Is.True);
            int previousFloor = RunProgress.CurrentFloor;
            battle.Player.PlayerState.ApplyDamage(60);
            int expectedRecoveredHealth = 90;
            Collider2D playerCollider = battle.Player.GetComponent<Collider2D>();
            Assert.That(playerCollider, Is.Not.Null);
            Assert.That(playerCollider.GetComponent<CombatantBinder>(), Is.Not.Null);
            CircleCollider2D portalTrigger = portal.GetComponent<CircleCollider2D>();
            Assert.That(portalTrigger, Is.Not.Null);
            Assert.That(portalTrigger.enabled, Is.True);
            Assert.That(portalTrigger.isTrigger, Is.True);

            int gameLoadCount = 0;
            UnityAction<Scene, LoadSceneMode> countGameLoad = (scene, mode) =>
            {
                if (scene.path == GameScenePath)
                {
                    gameLoadCount++;
                }
            };
            SceneManager.sceneLoaded += countGameLoad;
            ProceduralLevelCoordinator reloadedCoordinator = null;
            try
            {
                battle.Player.transform.position = portal.transform.position;
                Physics2D.SyncTransforms();
                yield return new WaitForFixedUpdate();
                yield return WaitForGameCoordinator(
                    candidate => !ReferenceEquals(candidate, coordinator),
                    value => reloadedCoordinator = value);
                for (int frame = 0; frame < 5; frame++)
                {
                    yield return null;
                }
            }
            finally
            {
                SceneManager.sceneLoaded -= countGameLoad;
            }

            Assert.That(gameLoadCount, Is.EqualTo(1));
            Assert.That(RunProgress.CurrentFloor, Is.EqualTo(previousFloor + 1));
            Assert.That(reloadedCoordinator, Is.Not.Null);
            Assert.That(reloadedCoordinator.CurrentPlan, Is.Not.Null);
            Assert.That(reloadedCoordinator.LastGenerationError, Is.Null.Or.Empty);
            Assert.That(GetField(reloadedCoordinator, "_normalEnemyEncounterSettings"), Is.Not.Null);
            Assert.That(GetField(reloadedCoordinator, "_normalEnemyEncounterCatalog"), Is.Not.Null);

            ActionBattleController reloadedBattle = Object.FindAnyObjectByType<ActionBattleController>();
            Assert.That(
                reloadedBattle.Player.PlayerState.CurrentHealth,
                Is.EqualTo(expectedRecoveredHealth));
        }

        private static IEnumerator LoadGame(Action<ProceduralLevelCoordinator> completed)
        {
            Time.timeScale = 1f;
            RunProgress.ResetRun();
            Scene scene = EditorSceneManager.LoadSceneInPlayMode(
                GameScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            Assert.That(scene.IsValid(), Is.True);

            ProceduralLevelCoordinator coordinator = null;
            yield return WaitForGameCoordinator(
                candidate => candidate.gameObject.scene == scene,
                value => coordinator = value);
            completed(coordinator);
        }

        private static IEnumerator WaitForGameCoordinator(
            Func<ProceduralLevelCoordinator, bool> predicate,
            Action<ProceduralLevelCoordinator> completed)
        {
            ProceduralLevelCoordinator coordinator = null;
            for (int frame = 0; frame < SceneReadyFrameLimit; frame++)
            {
                coordinator = Object
                    .FindObjectsByType<ProceduralLevelCoordinator>(
                        FindObjectsInactive.Exclude,
                        FindObjectsSortMode.None)
                    .FirstOrDefault(candidate =>
                        candidate.gameObject.scene.path == GameScenePath
                        && candidate.CurrentPlan != null
                        && predicate(candidate));
                if (coordinator != null)
                {
                    break;
                }

                yield return null;
            }

            Assert.That(coordinator, Is.Not.Null,
                $"Game coordinator and plan were not ready in {SceneReadyFrameLimit} frames.");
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
            Assert.That(battle.ActiveRoom.name, Is.EqualTo(roomId));
        }

        private static void KillEveryEnemy(BattleContext context)
        {
            EnemyState alive;
            while ((alive = context.EnemyStates.FirstOrDefault(state => !state.IsDead)) != null)
            {
                alive.ApplyDamage(alive.CurrentHealth);
            }
        }

        private static IEnumerator ClearActiveRoom(ActionBattleController battle, string roomId)
        {
            Room room = battle.ActiveRoom;
            for (int frame = 0; frame < 120 && !room.IsCleared; frame++)
            {
                KillEveryEnemy(battle.Context);
                yield return null;
            }

            Assert.That(room.IsCleared, Is.True, roomId + " did not clear in 120 frames.");
            yield return null;
        }

        private static object GetField(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, target.GetType().Name + "." + fieldName);
            return field.GetValue(target);
        }

        private static void InvokePrivate(object target, string methodName, params object[] arguments)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, target.GetType().Name + "." + methodName);
            method.Invoke(target, arguments);
        }
    }
}
