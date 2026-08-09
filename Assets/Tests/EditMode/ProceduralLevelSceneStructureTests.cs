using System;
using System.Linq;
using System.Reflection;
using Game.ActionMode;
using Game.Battle;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using Game.Rewards;
using Game.UI.Rewards;
using Game.UI;
using Game.UI.Cards;
using Game.UI.Cards.Demo;
using Game.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Tests.EditMode
{
    public sealed class ProceduralLevelSceneStructureTests
    {
        private const string ScenePath = "Assets/Scenes/Development/Dev_ProceduralLevel.unity";
        private const string GameScenePath = "Assets/Scenes/Game.unity";

        [Test]
        public void Scene_IsEmptyBasedDedicatedManifestWithoutLegacyRooms()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            string[] expectedRoots =
            {
                "Main Camera", "Global Light 2D", "Systems", "BattleRoot",
                "UIRoot", "RewardServiceRoot", "ProceduralLevelRoot"
            };

            Assert.That(scene.GetRootGameObjects().Select(root => root.name), Is.EquivalentTo(expectedRoots));
            Assert.That(FindComponents<Room>(scene), Is.Empty);
            Assert.That(FindComponents<ProceduralLevelCoordinator>(scene).Length, Is.EqualTo(1));
            Assert.That(FindComponents<ProceduralLevelMaterializer>(scene).Length, Is.EqualTo(1));
            Assert.That(FindComponents<ProceduralMinimapPresenter>(scene).Length, Is.EqualTo(1));
            Assert.That(FindComponents<ProceduralFogPresenter>(scene).Length, Is.EqualTo(1));
            Assert.That(FindComponents<ProceduralLevelLoadingPresenter>(scene).Length, Is.EqualTo(1));
            Assert.That(FindByName(scene, "WorldRoot"), Is.Null);
            Assert.That(FindByName(scene, "TempleTilemapRoot"), Is.Null);
            Assert.That(FindByName(scene, "Room1"), Is.Null);
            Assert.That(FindByName(scene, "Floor_Room1"), Is.Null);
        }

        [Test]
        public void Scene_ProceduralAndSharedSystemReferencesAreComplete()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ActionBattleController battle = FindComponents<ActionBattleController>(scene).Single();
            ProceduralLevelCoordinator coordinator = FindComponents<ProceduralLevelCoordinator>(scene).Single();
            ProceduralLevelMaterializer materializer = FindComponents<ProceduralLevelMaterializer>(scene).Single();
            RewardFlowController rewardFlow = FindComponents<RewardFlowController>(scene).Single();
            RewardPanelPresenter rewardPanel = FindComponents<RewardPanelPresenter>(scene).Single();
            CardDuelRunner cardDuel = FindComponents<CardDuelRunner>(scene).Single();
            BattleModeController mode = FindComponents<BattleModeController>(scene).Single();
            GameOverFlowController gameOverFlow = FindComponents<GameOverFlowController>(scene).Single();

            var battleObject = new SerializedObject(battle);
            Assert.That(battleObject.FindProperty("_rooms").arraySize, Is.Zero);
            AssertReference(battleObject, "_player");
            AssertReference(battleObject, "_weaponData");
            AssertArrayReferences(battleObject, "_weaponCatalog");
            Assert.That(battleObject.FindProperty("_weaponCatalog").arraySize, Is.EqualTo(6));
            AssertReference(battleObject, "_playerProjectilePool");
            AssertReference(battleObject, "_enemyProjectilePool");

            var coordinatorObject = new SerializedObject(coordinator);
            AssertReference(coordinatorObject, "_battle");
            AssertReference(coordinatorObject, "_cardDuel");
            AssertReference(coordinatorObject, "_rewardFlow");
            AssertReference(coordinatorObject, "_materializer");
            AssertReference(coordinatorObject, "_minimapPresenter");
            AssertReference(coordinatorObject, "_fogPresenter");
            AssertReference(coordinatorObject, "_loadingPresenter");
            AssertReference(coordinatorObject, "_normalEnemyEncounterSettings");
            Assert.That(
                AssetDatabase.GetAssetPath(coordinatorObject
                    .FindProperty("_normalEnemyEncounterSettings").objectReferenceValue),
                Is.EqualTo("Assets/ScriptableObjects/Combat/NormalEnemyEncounterSettings.asset"));
            AssertReference(coordinatorObject, "_normalEnemyEncounterCatalog");
            var encounterCatalog = coordinatorObject
                .FindProperty("_normalEnemyEncounterCatalog").objectReferenceValue
                as NormalEnemyEncounterCatalog;
            Assert.That(encounterCatalog, Is.Not.Null);
            Assert.That(
                AssetDatabase.GetAssetPath(encounterCatalog),
                Is.EqualTo("Assets/ScriptableObjects/Combat/NormalEnemyEncounterCatalog.asset"));
            bool catalogValid = InvokeCatalogPreflight(encounterCatalog, out string catalogError);
            Assert.That(
                catalogValid,
                Is.True,
                catalogError);
            Assert.That(coordinatorObject.FindProperty("_bossEnemyPrefab"), Is.Null);
            Assert.That(coordinatorObject.FindProperty("_earlyEnemyPrefabs"), Is.Null);
            Assert.That(coordinatorObject.FindProperty("_midEnemyPrefabs"), Is.Null);
            Assert.That(coordinatorObject.FindProperty("_lateEnemyPrefabs"), Is.Null);

            OffscreenEnemyIndicatorPresenter indicators =
                FindComponents<OffscreenEnemyIndicatorPresenter>(scene).Single();
            var indicatorObject = new SerializedObject(indicators);
            AssertReference(indicatorObject, "_battle");
            AssertReference(indicatorObject, "_camera");
            AssertReference(indicatorObject, "_root");
            AssertReference(indicatorObject, "_template");
            AssertReference(indicatorObject, "_settings");
            Assert.That(
                indicatorObject.FindProperty("_settings").objectReferenceValue,
                Is.SameAs(coordinatorObject.FindProperty("_normalEnemyEncounterSettings").objectReferenceValue));
            GameObject indicatorRoot = FindByName(scene, "OffscreenEnemyIndicators");
            GameObject indicatorTemplate = FindByName(scene, "OffscreenEnemyIndicatorTemplate");
            Assert.That(indicatorRoot, Is.Not.Null);
            Assert.That(indicatorTemplate, Is.Not.Null);
            Assert.That(indicatorTemplate.GetComponentsInChildren<Image>(true), Has.Length.EqualTo(4));
            Assert.That(indicatorRoot.transform.GetSiblingIndex(),
                Is.LessThan(FindByName(scene, "M3CardBattlePanel").transform.GetSiblingIndex()));
            Assert.That(FindComponents<OffscreenEnemyIndicatorPresenter>(scene), Has.Length.EqualTo(1));

            var minimapObject = new SerializedObject(
                FindComponents<ProceduralMinimapPresenter>(scene).Single());
            AssertReference(minimapObject, "_canvasGroup");
            AssertReference(minimapObject, "_mapImage");
            AssertReference(minimapObject, "_content");
            AssertReference(minimapObject, "_markerRoot");
            AssertReference(minimapObject, "_markerTemplate");
            AssertReference(minimapObject, "_playerMarker");
            GameObject minimapPanel = FindByName(scene, "ProceduralMinimapPanel");
            Assert.That(minimapPanel, Is.Not.Null);
            RectTransform minimapPanelRect = minimapPanel.GetComponent<RectTransform>();
            Assert.That(minimapPanelRect.sizeDelta, Is.EqualTo(new Vector2(434f, 314f)));
            Assert.That(minimapPanelRect.anchorMin, Is.EqualTo(Vector2.one));
            Assert.That(minimapPanelRect.anchorMax, Is.EqualTo(Vector2.one));
            Assert.That(minimapPanelRect.anchoredPosition, Is.EqualTo(new Vector2(-20f, -20f)));
            Text minimapTitle = minimapPanel.transform.Find("Title").GetComponent<Text>();
            Assert.That(minimapTitle.fontSize, Is.EqualTo(22));

            GameObject silhouetteMap = FindByName(scene, "SilhouetteMap");
            Assert.That(silhouetteMap, Is.Not.Null);
            Assert.That(silhouetteMap.GetComponent<RectTransform>().sizeDelta,
                Is.EqualTo(new Vector2(407f, 257f)));
            Transform markers = silhouetteMap.transform.Find("Markers");
            Text unknownMarker = markers.Find("UnknownRoomMarkerTemplate").GetComponent<Text>();
            Text playerMarker = markers.Find("PlayerMarker").GetComponent<Text>();
            Assert.That(unknownMarker.fontSize, Is.EqualTo(20));
            Assert.That(playerMarker.fontSize, Is.EqualTo(20));
            Assert.That(unknownMarker.rectTransform.sizeDelta, Is.EqualTo(new Vector2(28f, 28f)));
            Assert.That(playerMarker.rectTransform.sizeDelta, Is.EqualTo(new Vector2(28f, 28f)));
            AssertMinimapNavigationVisuals(unknownMarker, playerMarker);

            var materializerObject = new SerializedObject(materializer);
            AssertArrayReferences(materializerObject, "_theme._floorTiles");
            SerializedProperty floorTiles = materializerObject.FindProperty("_theme._floorTiles");
            for (int index = 0; index < floorTiles.arraySize; index++)
            {
                string assetPath = AssetDatabase.GetAssetPath(
                    floorTiles.GetArrayElementAtIndex(index).objectReferenceValue);
                Assert.That(assetPath,
                    Is.EqualTo($"Assets/Art/Tiles/Temple/temple_floor_{index}.asset"),
                    $"_theme._floorTiles[{index}]");
            }
            SerializedProperty floorWeights = materializerObject.FindProperty("_theme._floorTileWeights");
            Assert.That(floorWeights, Is.Not.Null);
            Assert.That(floorWeights.arraySize, Is.EqualTo(6));
            int[] expectedFloorWeights = { 35, 24, 18, 12, 8, 3 };
            for (int index = 0; index < expectedFloorWeights.Length; index++)
            {
                Assert.That(floorWeights.GetArrayElementAtIndex(index).intValue,
                    Is.EqualTo(expectedFloorWeights[index]),
                    $"_theme._floorTileWeights[{index}]");
            }
            AssertArrayReferences(materializerObject, "_theme._wallTiles");
            AssertArrayReferences(materializerObject, "_theme._pitTiles");
            AssertReference(materializerObject, "_theme._doorSprite");
            Assert.That(
                AssetDatabase.GetAssetPath(materializerObject.FindProperty("_theme._doorSprite").objectReferenceValue),
                Is.EqualTo("Assets/Art/Sprites/Environment/temple_door.png"));
            AssertReference(materializerObject, "_theme._portalSprite");
            Assert.That(
                materializerObject.FindProperty("_theme._portalSprite").objectReferenceValue,
                Is.SameAs(AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd")));

            ActionHudPresenter actionHud = FindComponents<ActionHudPresenter>(scene).Single();
            var actionHudObject = new SerializedObject(actionHud);
            AssertReference(actionHudObject, "_healthPanel");
            AssertReference(actionHudObject, "_ammoPanel");
            AssertReference(actionHudObject, "_healthFill");
            SerializedProperty ammoProfiles = actionHudObject.FindProperty("_ammoProfiles");
            Assert.That(ammoProfiles, Is.Not.Null);
            Assert.That(ammoProfiles.arraySize, Is.EqualTo(5));
            for (int index = 0; index < ammoProfiles.arraySize; index++)
            {
                SerializedProperty profile = ammoProfiles.GetArrayElementAtIndex(index);
                Assert.That(profile.FindPropertyRelative("WeaponId").stringValue, Is.Not.Empty);
                Assert.That(profile.FindPropertyRelative("Root").objectReferenceValue, Is.Not.Null);
                Assert.That(profile.FindPropertyRelative("Group").objectReferenceValue, Is.Not.Null);
            }
            AssertReference(actionHudObject, "_reloadGroup");
            AssertReference(actionHudObject, "_reloadFill");
            Assert.That(FindByName(scene, "HealthPanel"), Is.Not.Null);
            Assert.That(FindByName(scene, "AmmoPanel"), Is.Not.Null);
            Assert.That(FindByName(scene, "AmmoDisplay_Fuel"), Is.Not.Null);
            Assert.That(FindByName(scene, "AmmoDisplay_Shotgun"), Is.Not.Null);
            Assert.That(FindByName(scene, "AmmoDisplay_GrenadeLauncher"), Is.Not.Null);
            Assert.That(FindByName(scene, "ReloadGroup"), Is.Not.Null);

            WeaponData flamethrower = AssetDatabase.LoadAssetAtPath<WeaponData>(
                "Assets/ScriptableObjects/Weapons/Weapon_Flamethrower.asset");
            Assert.That(flamethrower, Is.Not.Null);
            SerializedProperty flameFrames = new SerializedObject(flamethrower)
                .FindProperty("ProjectileVisual.Frames");
            Assert.That(flameFrames, Is.Not.Null);
            Assert.That(flameFrames.arraySize, Is.EqualTo(4));
            for (int index = 0; index < flameFrames.arraySize; index++)
            {
                Assert.That(flameFrames.GetArrayElementAtIndex(index).objectReferenceValue,
                    Is.Not.Null, $"flamethrower frame {index}");
            }
            GameObject projectilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/Projectiles/PlayerProjectile.prefab");
            Assert.That(projectilePrefab, Is.Not.Null);
            ProjectileFlipbookVisual flipbook = projectilePrefab.GetComponent<ProjectileFlipbookVisual>();
            Assert.That(flipbook, Is.Not.Null);
            AssertReference(new SerializedObject(flipbook), "_renderer");

            var rewardObject = new SerializedObject(rewardFlow);
            AssertReference(rewardObject, "_rewardTable");
            AssertReference(rewardObject, "_bossRewardTable");
            Assert.That(new SerializedObject(rewardPanel).FindProperty("_slots").arraySize, Is.EqualTo(5));
            Assert.That(new SerializedObject(cardDuel).FindProperty("_deckComposition").arraySize, Is.EqualTo(10));

            var modeObject = new SerializedObject(mode);
            AssertReference(modeObject, "_actionHud");
            AssertReference(modeObject, "_cardModePanel");
            AssertReference(modeObject, "_cardBattleHud");
            Assert.That(FindByName(scene, "CardModeDemoRoot"), Is.Not.Null);
            Assert.That(FindComponents<CardModeCombatantHudPresenter>(scene), Has.Length.EqualTo(2));
            Assert.That(FindComponents<EnemyIntentHudPresenter>(scene), Has.Length.EqualTo(1));
            Assert.That(FindComponents<CombatHitFeedbackPresenter>(scene), Has.Length.EqualTo(2));
            Assert.That(FindComponents<CardPileModalPresenter>(scene), Has.Length.EqualTo(1));

            PlayerActionController player = FindComponents<PlayerActionController>(scene).Single();
            Assert.That(player.transform.Find("SoldierVisual"), Is.Not.Null);
            SoldierAimVisual soldierVisual = FindComponents<SoldierAimVisual>(scene).Single();
            AssertReference(new SerializedObject(player), "_firePoint");
            var soldierObject = new SerializedObject(soldierVisual);
            AssertReference(soldierObject, "_bodyRenderer");
            AssertReference(soldierObject, "_gunPivot");
            AssertReference(soldierObject, "_gunRenderer");
            AssertReference(soldierObject, "_muzzleFlashRenderer");
            AssertArrayReferences(soldierObject, "_front");
            AssertArrayReferences(soldierObject, "_back");
            AssertArrayReferences(soldierObject, "_side");
            AssertArrayReferences(soldierObject, "_frontDiag");
            AssertArrayReferences(soldierObject, "_backDiag");
            AssertArrayReferences(soldierObject, "_dashFront");
            AssertArrayReferences(soldierObject, "_dashBack");
            AssertArrayReferences(soldierObject, "_dashSide");
            AssertArrayReferences(soldierObject, "_dashFrontDiag");
            AssertArrayReferences(soldierObject, "_dashBackDiag");
            AssertArrayReferences(soldierObject, "_muzzleFlashFrames");

            Assert.That(FindComponents<GameOverPanelPresenter>(scene), Has.Length.EqualTo(1));
            var gameOverObject = new SerializedObject(gameOverFlow);
            AssertReference(gameOverObject, "_battle");
            AssertReference(gameOverObject, "_timeScale");
            AssertReference(gameOverObject, "_panel");

            foreach (GameObject gameObject in scene.GetRootGameObjects()
                         .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                         .Select(transform => transform.gameObject))
            {
                Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(gameObject), Is.Zero, gameObject.name);
            }
        }

        [Test]
        public void GameScene_IsFinalAuthorityForMinimapNavigationVisuals()
        {
            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            ProceduralMinimapPresenter presenter = FindComponents<ProceduralMinimapPresenter>(scene).Single();
            var serialized = new SerializedObject(presenter);
            AssertReference(serialized, "_canvasGroup");
            AssertReference(serialized, "_mapImage");
            AssertReference(serialized, "_content");
            AssertReference(serialized, "_markerRoot");
            AssertReference(serialized, "_markerTemplate");
            AssertReference(serialized, "_playerMarker");

            Text unknownMarker = serialized.FindProperty("_markerTemplate")
                .objectReferenceValue as Text;
            Text playerMarker = serialized.FindProperty("_playerMarker")
                .objectReferenceValue as Text;
            Assert.That(unknownMarker, Is.Not.Null);
            Assert.That(playerMarker, Is.Not.Null);
            AssertMinimapNavigationVisuals(unknownMarker, playerMarker);
        }

        [Test]
        public void GameScene_EndlessRunFlowAndResultPanelReferencesAreComplete()
        {
            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            EndlessRunFlowController flow = FindComponents<EndlessRunFlowController>(scene).Single();
            GameOverPanelPresenter panel = FindComponents<GameOverPanelPresenter>(scene).Single();

            var flowObject = new SerializedObject(flow);
            AssertReference(flowObject, "_balanceSettings");
            AssertReference(flowObject, "_timeScaleController");
            Assert.That(
                AssetDatabase.GetAssetPath(flowObject.FindProperty("_balanceSettings").objectReferenceValue),
                Is.EqualTo("Assets/ScriptableObjects/GameFlow/EndlessRunBalanceSettings.asset"));

            var panelObject = new SerializedObject(panel);
            AssertReference(panelObject, "_summaryText");
            AssertReference(panelObject, "_scoreBreakdownText");
            AssertReference(panelObject, "_bestRecordText");
            AssertReference(panelObject, "_saveFailureText");
            AssertReference(panelObject, "_emptyFloorsText");
            AssertReference(panelObject, "_floorListContent");
            AssertReference(panelObject, "_floorRowTemplate");
            Assert.That(panel.GetComponentsInChildren<ScrollRect>(true), Has.Length.EqualTo(1));
        }

        private static void AssertMinimapNavigationVisuals(Text unknownMarker, Text playerMarker)
        {
            Assert.That(unknownMarker.text, Is.EqualTo("?"));
            Assert.That(playerMarker.text, Is.Empty);

            Image boss = unknownMarker.transform.Find("BossRoomIcon")?.GetComponent<Image>();
            Image safeChest = unknownMarker.transform.Find("SafeChestRoomIcon")?.GetComponent<Image>();
            Image playerDot = playerMarker.transform.Find("PlayerDot")?.GetComponent<Image>();
            AssertSemanticMarkerImage(boss, new Vector2(20f, 20f), Color.white);
            AssertSemanticMarkerImage(safeChest, new Vector2(20f, 20f), Color.white);
            AssertSemanticMarkerImage(
                playerDot,
                new Vector2(12f, 12f),
                new Color(0.2f, 1f, 0.95f));
            Assert.That(boss.sprite.name, Is.EqualTo("boss_warlord_idle_0"));
            Assert.That(AssetDatabase.GetAssetPath(boss.sprite),
                Is.EqualTo("Assets/Art/Sprites/Enemies/boss_warlord_idle_sheet.png"));
            Assert.That(AssetDatabase.GetAssetPath(safeChest.sprite),
                Is.EqualTo("Assets/Resources/Sprites/reward_chest.png"));
            Assert.That(playerDot.sprite,
                Is.SameAs(AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd")));
            Assert.That(boss.gameObject.activeSelf, Is.False);
            Assert.That(safeChest.gameObject.activeSelf, Is.False);
            Assert.That(playerDot.gameObject.activeSelf, Is.True);
            Assert.That(playerMarker.rectTransform.localRotation, Is.EqualTo(Quaternion.identity));
        }

        private static void AssertSemanticMarkerImage(
            Image image,
            Vector2 expectedSize,
            Color expectedColor)
        {
            Assert.That(image, Is.Not.Null);
            Assert.That(image.sprite, Is.Not.Null);
            Assert.That(image.rectTransform.sizeDelta, Is.EqualTo(expectedSize));
            Assert.That(image.preserveAspect, Is.True);
            Assert.That(image.raycastTarget, Is.False);
            Assert.That(image.color, Is.EqualTo(expectedColor));
            Assert.That(image.rectTransform.localRotation, Is.EqualTo(Quaternion.identity));
        }

        private static void AssertReference(SerializedObject serializedObject, string propertyPath)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyPath);
            Assert.That(property, Is.Not.Null, propertyPath);
            Assert.That(property.objectReferenceValue, Is.Not.Null, propertyPath);
        }

        private static void AssertArrayReferences(SerializedObject serializedObject, string propertyPath)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyPath);
            Assert.That(property, Is.Not.Null, propertyPath);
            Assert.That(property.arraySize, Is.GreaterThan(0), propertyPath);
            for (int index = 0; index < property.arraySize; index++)
            {
                Assert.That(property.GetArrayElementAtIndex(index).objectReferenceValue,
                    Is.Not.Null, $"{propertyPath}[{index}]");
            }
        }

        private static bool InvokeCatalogPreflight(
            NormalEnemyEncounterCatalog catalog,
            out string error)
        {
            Type builderType = Type.GetType(
                "Game.EditorTools.ProceduralLevelSceneBuilder, Assembly-CSharp-Editor");
            Assert.That(builderType, Is.Not.Null);
            MethodInfo method = builderType.GetMethod(
                "TryValidateEncounterCatalog",
                BindingFlags.Public | BindingFlags.Static);
            Assert.That(method, Is.Not.Null);
            object[] arguments = { catalog, null };
            bool result = (bool)method.Invoke(null, arguments);
            error = arguments[1] as string;
            return result;
        }

        private static T[] FindComponents<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<T>(true))
                .ToArray();

        private static GameObject FindByName(Scene scene, string name) =>
            scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Select(transform => transform.gameObject)
                .FirstOrDefault(gameObject => gameObject.name == name);
    }
}
