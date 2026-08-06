using System.Linq;
using Game.Battle;
using Game.GameFlow.ProceduralLevel;
using Game.Rewards;
using Game.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Tests.EditMode
{
    public sealed class ProceduralCombatPromotionSceneStructureTests
    {
        private const string ScenePath = "Assets/Scenes/Game.unity";
        private const string SettingsPath =
            "Assets/ScriptableObjects/Combat/NormalEnemyEncounterSettings.asset";
        private const string CatalogPath =
            "Assets/ScriptableObjects/Combat/NormalEnemyEncounterCatalog.asset";

        [Test]
        public void Game_UsesSharedEncounterAssetsWithoutLegacyScenePools()
        {
            Scene scene = OpenGameReadOnly();
            ProceduralLevelCoordinator coordinator = FindComponents<ProceduralLevelCoordinator>(scene).Single();
            var serialized = new SerializedObject(coordinator);

            AssertAssetReference(serialized, "_normalEnemyEncounterSettings", SettingsPath);
            AssertAssetReference(serialized, "_normalEnemyEncounterCatalog", CatalogPath);
            Assert.That(serialized.FindProperty("_earlyEnemyPrefabs"), Is.Null);
            Assert.That(serialized.FindProperty("_midEnemyPrefabs"), Is.Null);
            Assert.That(serialized.FindProperty("_lateEnemyPrefabs"), Is.Null);
            Assert.That(serialized.FindProperty("_bossEnemyPrefab"), Is.Null);
        }

        [Test]
        public void Game_IndicatorHierarchyIsCompleteAndDoesNotBlockUiRaycasts()
        {
            Scene scene = OpenGameReadOnly();
            ProceduralLevelCoordinator coordinator = FindComponents<ProceduralLevelCoordinator>(scene).Single();
            ActionBattleController battle = FindComponents<ActionBattleController>(scene).Single();
            Camera camera = FindComponents<Camera>(scene).Single();
            ActionHudPresenter hud = FindComponents<ActionHudPresenter>(scene).Single();
            OffscreenEnemyIndicatorPresenter presenter =
                FindComponents<OffscreenEnemyIndicatorPresenter>(scene).Single();
            Assert.That(presenter.enabled, Is.True);
            GameObject indicatorRoot = FindNamedObjects(scene, "OffscreenEnemyIndicators").Single();
            GameObject template = FindNamedObjects(scene, "OffscreenEnemyIndicatorTemplate").Single();
            GameObject cardPanel = FindNamedObjects(scene, "M3CardBattlePanel").Single();

            Assert.That(indicatorRoot.transform.parent, Is.SameAs(hud.transform));
            Assert.That(template.transform.parent, Is.SameAs(indicatorRoot.transform));
            Assert.That(template.activeSelf, Is.False);
            Assert.That(indicatorRoot.transform.GetSiblingIndex(),
                Is.EqualTo(cardPanel.transform.GetSiblingIndex() - 1));

            Image[] images = template.GetComponentsInChildren<Image>(true);
            Assert.That(images, Has.Length.EqualTo(4));
            Assert.That(
                indicatorRoot.GetComponentsInChildren<Image>(true).All(image => !image.raycastTarget),
                Is.True);
            Assert.That(
                images.Select(image => image.name),
                Is.EquivalentTo(new[] { "OutlineUpper", "OutlineLower", "ArmUpper", "ArmLower" }));

            var presenterObject = new SerializedObject(presenter);
            Assert.That(presenterObject.FindProperty("_battle").objectReferenceValue, Is.SameAs(battle));
            Assert.That(presenterObject.FindProperty("_camera").objectReferenceValue, Is.SameAs(camera));
            Assert.That(presenterObject.FindProperty("_root").objectReferenceValue,
                Is.SameAs(indicatorRoot.GetComponent<RectTransform>()));
            Assert.That(presenterObject.FindProperty("_template").objectReferenceValue, Is.SameAs(template));
            Assert.That(
                presenterObject.FindProperty("_settings").objectReferenceValue,
                Is.SameAs(new SerializedObject(coordinator)
                    .FindProperty("_normalEnemyEncounterSettings").objectReferenceValue));
        }

        [Test]
        public void Game_PreservesRequiredSingletonsAndContainsNoMissingScripts()
        {
            Scene scene = OpenGameReadOnly();

            Assert.That(FindComponents<Camera>(scene), Has.Length.EqualTo(1));
            Assert.That(FindComponents<AudioListener>(scene), Has.Length.EqualTo(1));
            Assert.That(FindComponents<EventSystem>(scene), Has.Length.EqualTo(1));
            Assert.That(FindComponents<ActionBattleController>(scene), Has.Length.EqualTo(1));
            Assert.That(FindComponents<BattleModeController>(scene), Has.Length.EqualTo(1));
            Assert.That(FindComponents<CardDuelRunner>(scene), Has.Length.EqualTo(1));
            Assert.That(FindComponents<RewardFlowController>(scene), Has.Length.EqualTo(1));
            Assert.That(FindComponents<ProceduralLevelCoordinator>(scene), Has.Length.EqualTo(1));
            Assert.That(FindNamedObjects(scene, "ProceduralLevelRoot"), Has.Length.EqualTo(1));

            foreach (GameObject gameObject in EnumerateSceneObjects(scene))
            {
                Assert.That(
                    GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(gameObject),
                    Is.Zero,
                    gameObject.name);
            }
        }

        [Test]
        public void Game_PatchPlanIsNoOpAfterAuthoring()
        {
            Scene scene = OpenGameReadOnly();

            System.Type setupType = System.Type.GetType(
                "Game.EditorTools.ProceduralCombatPromotionSceneSetup, Assembly-CSharp-Editor");
            Assert.That(setupType, Is.Not.Null);
            object plan = setupType.GetMethod("CreatePatchPlan")?.Invoke(null, new object[] { scene });
            Assert.That(plan, Is.Not.Null);
            System.Type planType = plan.GetType();
            Assert.That(planType.GetProperty("CreateCount")?.GetValue(plan), Is.EqualTo(0));
            Assert.That(planType.GetProperty("UpdateCount")?.GetValue(plan), Is.EqualTo(0));
            Assert.That(planType.GetProperty("IsNoOp")?.GetValue(plan), Is.EqualTo(true));
            Assert.That(scene.isDirty, Is.False, "Patch planning must not dirty the Game scene.");
        }

        private static Scene OpenGameReadOnly()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Assert.That(scene.IsValid(), Is.True);
            Assert.That(scene.isLoaded, Is.True);
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(scene));
            Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            Assert.That(scene.isDirty, Is.False);
            return scene;
        }

        private static void AssertAssetReference(
            SerializedObject serialized,
            string propertyName,
            string expectedPath)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            Assert.That(property, Is.Not.Null, propertyName);
            Assert.That(property.objectReferenceValue, Is.Not.Null, propertyName);
            Assert.That(AssetDatabase.GetAssetPath(property.objectReferenceValue), Is.EqualTo(expectedPath));
        }

        private static T[] FindComponents<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<T>(true))
                .Where(component => component != null && component.gameObject.scene == scene)
                .ToArray();

        private static GameObject[] FindNamedObjects(Scene scene, string name) =>
            EnumerateSceneObjects(scene)
                .Where(gameObject => gameObject.name == name)
                .ToArray();

        private static GameObject[] EnumerateSceneObjects(Scene scene) =>
            scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Where(transform => transform != null && transform.gameObject.scene == scene)
                .Select(transform => transform.gameObject)
                .ToArray();
    }
}
