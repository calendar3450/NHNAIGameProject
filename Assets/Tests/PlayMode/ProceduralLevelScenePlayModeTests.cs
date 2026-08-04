using System.Collections;
using System.Linq;
using System.Reflection;
using Game.Battle;
using Game.ActionMode;
using Game.Core.Runtime;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using Game.Infrastructure;
using Game.UI;
using Game.UI.Cards;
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

        [UnityTearDown]
        public IEnumerator RestoreTimeScale()
        {
            Time.timeScale = 1f;
            RunProgress.ResetRun();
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
            coordinator.GenerateNewFloor(42);
            yield return null;
            yield return null;

            Assert.That(DungeonPlanValidator.TryValidate(coordinator.CurrentPlan, out string error), Is.True, error);
            Assert.That(Object.FindObjectsByType<Room>(FindObjectsInactive.Include), Has.Length.EqualTo(13));
            Assert.That(Object.FindObjectsByType<ProceduralLevelMaterializer>(FindObjectsInactive.Include), Has.Length.EqualTo(1));
            Assert.That(Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include)
                .Count(map => map.name == "FloorTilemap"), Is.EqualTo(1));
            Assert.That(GameObject.Find("WorldRoot"), Is.Null);
            Assert.That(GameObject.Find("Room1"), Is.Null);
            Assert.That(GameObject.Find("TempleTilemapRoot"), Is.Null);
            Assert.That(coordinator.Exploration.CurrentRoomId, Is.EqualTo(coordinator.CurrentPlan.StartRoomId));
            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();

            Physics2D.SyncTransforms();
            foreach (Room room in Object.FindObjectsByType<Room>(FindObjectsInactive.Include))
            {
                DungeonRoomGeometryPlan geometry = coordinator.CurrentPlan.Geometry.RoomById(room.name);
                BoxCollider2D trigger = room.GetComponent<BoxCollider2D>();
                Assert.That((Vector2)trigger.bounds.center,
                    Is.EqualTo(ProceduralGeometryProjection.ToWorldRect(geometry.Bounds).Center), room.name);
                Assert.That((Vector2)trigger.bounds.size,
                    Is.EqualTo(new Vector2(geometry.Bounds.Width - 4.5f, geometry.Bounds.Height - 4.5f)),
                    room.name);
            }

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

            Vector2 expectedStart = ProceduralGeometryProjection.CellCenter(
                coordinator.CurrentPlan.Geometry.RoomById(coordinator.CurrentPlan.StartRoomId).CenterAnchor);
            Assert.That((Vector2)battle.Player.transform.position, Is.EqualTo(expectedStart));
            Assert.That(Object.FindAnyObjectByType<ProceduralRoomEntryTrigger>(), Is.Not.Null);

            HazardPit hazard = Object.FindObjectsByType<HazardPit>(FindObjectsSortMode.None).First();
            hazard.ConfigureTimeSource(new FixedPitTimeSource(0.6f));
            BoxCollider2D pitArea = hazard.GetComponent<BoxCollider2D>();
            battle.Player.transform.position = (Vector2)pitArea.bounds.center
                + Vector2.down * (pitArea.bounds.extents.y + 1.5f);
            yield return null;
            int healthBeforeFall = battle.Player.PlayerState.CurrentHealth;
            battle.Player.transform.position = (Vector2)pitArea.bounds.center + Vector2.up * 0.5f;
            yield return null;
            yield return null;
            yield return null;
            Assert.That(battle.Player.PlayerState.CurrentHealth, Is.EqualTo(healthBeforeFall - 10));
            Assert.That(battle.Player.GetComponent<PitFallSequence>().IsFalling, Is.False);

            int healthBeforeDash = battle.Player.PlayerState.CurrentHealth;
            Assert.That(battle.Player.Dash.TryStartDash(Vector2.right), Is.True);
            battle.Player.transform.position = (Vector2)pitArea.bounds.center + Vector2.up * 0.5f;
            yield return null;
            Assert.That(battle.Player.PlayerState.CurrentHealth, Is.EqualTo(healthBeforeDash));
            battle.Player.transform.position = expectedStart;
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
            coordinator.GenerateNewFloor(42);
            yield return null;
            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            DungeonRoomGeometryPlan room = coordinator.CurrentPlan.Geometry.RoomById("C1");
            battle.Player.transform.position = ProceduralGeometryProjection.ToWorldRect(room.Bounds).Center;
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(battle.ActiveRoom, Is.Not.Null);
            Assert.That(battle.ActiveRoom.Enemies, Is.Not.Empty);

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
        }

        private sealed class FixedPitTimeSource : IHazardPitTimeSource
        {
            public FixedPitTimeSource(float deltaTime) => DeltaTime = deltaTime;

            public float DeltaTime { get; }
        }
    }
}
