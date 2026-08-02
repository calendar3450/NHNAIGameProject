#if UNITY_EDITOR
using Game.Development;
using Game.UI.Cards;
using Game.UI.Cards.Demo;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Tests.EditMode
{
    public sealed class CardUiGeneratedAssetTests
    {
        private const string ScenePath =
            "Assets/Scenes/Development/Dev_CoreCard.unity";
        private const string PrefabPath =
            "Assets/Prefabs/UI/CardView.prefab";
        private const string IntegrationScenePath =
            "Assets/Scenes/Development/Dev_Integration.unity";

        [Test]
        public void GeneratedCardUiAssets_RetainRequiredReferencesAndControls()
        {
            GameObject prefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null, "Generate the CARD-008 UI assets first.");
            CardView cardView = prefab.GetComponent<CardView>();
            Assert.That(cardView, Is.Not.Null);
            var serializedCardView = new SerializedObject(cardView);
            AssertAssigned(serializedCardView, "playButton");
            AssertAssigned(serializedCardView, "artworkImage");
            AssertAssigned(serializedCardView, "demoCostText");
            AssertAssigned(serializedCardView, "demoNameText");
            AssertAssigned(serializedCardView, "demoDescriptionText");
            AssertAssigned(serializedCardView, "statusCatalog");
            AssertAssigned(serializedCardView, "missingArtwork");
            AssertAssigned(serializedCardView, "combatPreviewStatusIcon");

            Scene scene = EditorSceneManager.OpenPreviewScene(ScenePath);

            try
            {
                CardHandPresenter hand =
                    FindComponentInScene<CardHandPresenter>(scene);
                CardBattleHudPresenter hud =
                    FindComponentInScene<CardBattleHudPresenter>(scene);
                CardRuntimeDemoController demo =
                    FindComponentInScene<CardRuntimeDemoController>(scene);

                Assert.That(hand, Is.Not.Null);
                Assert.That(hud, Is.Not.Null);
                Assert.That(demo, Is.Not.Null);

                var serializedHand = new SerializedObject(hand);
                AssertAssigned(serializedHand, "cardContainer");
                Object prefabReference = serializedHand
                    .FindProperty("cardViewPrefab")
                    .objectReferenceValue;
                Assert.That(prefabReference, Is.Not.Null);
                Assert.That(
                    AssetDatabase.GetAssetPath(prefabReference),
                    Is.EqualTo(PrefabPath));
                AssertAssigned(serializedHand, "emptyHandTmpText");

                var serializedHud = new SerializedObject(hud);
                Assert.That(
                    serializedHud.FindProperty("handPresenter")
                        .objectReferenceValue,
                    Is.SameAs(hand));
                AssertAssigned(serializedHud, "endTurnButton");
                AssertAssigned(serializedHud, "completeEnemyTurnButton");
                AssertAssigned(serializedHud, "endTurnStatusText");
                AssertAssigned(serializedHud, "cardTooltip");
                AssertAssigned(serializedHud, "playerCombatantHud");
                AssertAssigned(serializedHud, "enemyCombatantHud");
                AssertAssigned(serializedHud, "enemyIntentHud");
                AssertAssigned(serializedHud, "playerStatusHud");
                AssertAssigned(serializedHud, "enemyStatusHud");
                Transform visualRoot = hud.transform.Find("CardModeDemoRoot");
                Assert.That(visualRoot, Is.Not.Null);
                Assert.That(visualRoot.Find("Title"), Is.Null);
                Assert.That(visualRoot.Find("EnergyBadge"), Is.Not.Null);
                Assert.That(visualRoot.Find("CurrentTurn"), Is.Not.Null);
                Assert.That(
                    serializedHud.FindProperty("energyText").objectReferenceValue,
                    Is.SameAs(visualRoot.Find("EnergyBadge/Energy")
                        .GetComponent<Text>()));
                Assert.That(
                    serializedHud.FindProperty("completedTurnsText").objectReferenceValue,
                    Is.SameAs(visualRoot.Find("CurrentTurn").GetComponent<Text>()));

                var serializedDemo = new SerializedObject(demo);
                Assert.That(
                    serializedDemo.FindProperty("cardBattleHud")
                        .objectReferenceValue,
                    Is.SameAs(hud));
                AssertAssigned(serializedDemo, "commonStarterDeckProfile");
                AssertAssigned(serializedDemo, "basicAttackCardCatalog");
                Assert.That(
                    serializedDemo.FindProperty("enemyDefinitions").arraySize,
                    Is.EqualTo(11));
                for (int index = 0; index < 11; index++)
                {
                    Game.Enemies.EnemyData enemy = serializedDemo
                        .FindProperty("enemyDefinitions")
                        .GetArrayElementAtIndex(index)
                        .objectReferenceValue as Game.Enemies.EnemyData;
                    Assert.That(enemy, Is.Not.Null, $"enemyDefinitions[{index}]");
                    Assert.That(enemy.CardPattern, Is.Not.Null, enemy.Id);
                }

                Assert.That(
                    FindComponentInScene<Game.Battle.ActionBattleController>(scene),
                    Is.Null);
                Assert.That(
                    FindComponentInScene<Game.Battle.BattleModeController>(scene),
                    Is.Null);
                Assert.That(
                    FindComponentInScene<Game.Battle.CardDuelRunner>(scene),
                    Is.Null);
                Assert.That(
                    FindComponentInScene<Game.Development.CardDeckProfileSelector>(scene),
                    Is.Null);

                AssertActiveButton(scene, "EndTurnButton");
                GameObject completeEnemyTurn =
                    FindGameObjectInScene(scene, "CompleteEnemyTurnButton");
                Assert.That(completeEnemyTurn, Is.Not.Null);
                Assert.That(completeEnemyTurn.GetComponent<Button>(), Is.Not.Null);
                Assert.That(completeEnemyTurn.activeSelf, Is.False);
                AssertActiveButton(scene, "Draw5Button");
                AssertActiveButton(scene, "ResetButton");
                AssertActiveButton(scene, "NextEnemyButton");
                AssertActiveButton(scene, "Re-enterButton");
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
        }

        [Test]
        public void CardModeDemoAssetsAndIntegrationScene_AreFullyWired()
        {
            string[] requiredSprites =
            {
                "Assets/Art/UI/CardMode/Hud/ui_cardmode_combatant_frame.png",
                "Assets/Art/UI/CardMode/Hud/ui_cardmode_health_bg.png",
                "Assets/Art/UI/CardMode/Hud/ui_cardmode_health_fill.png",
                "Assets/Art/UI/CardMode/Hud/ui_cardmode_block_frame.png",
                "Assets/Art/UI/CardMode/Icons/icon_intent_attack.png",
                "Assets/Art/UI/CardMode/Icons/icon_status_slow.png",
                "Assets/Art/UI/CardMode/Icons/icon_status_burn.png",
                "Assets/Art/UI/CardMode/Icons/icon_energy.png",
                "Assets/Art/UI/CardMode/Cards/ui_card_frame_common.png",
                "Assets/Art/UI/CardMode/Common/ui_pile_discard.png",
                "Assets/Art/UI/CardMode/Common/ui_pile_empty.png",
                "Assets/Art/UI/CardMode/Common/ui_modal_panel.png"
            };
            for (int index = 0; index < requiredSprites.Length; index++)
            {
                Assert.That(
                    AssetDatabase.LoadAssetAtPath<Sprite>(requiredSprites[index]),
                    Is.Not.Null,
                    requiredSprites[index]);
            }

            StatusEffectPresentationCatalog statusCatalog =
                AssetDatabase.LoadAssetAtPath<StatusEffectPresentationCatalog>(
                    "Assets/ScriptableObjects/UI/CardMode/StatusEffectPresentationCatalog.asset");
            Assert.That(statusCatalog, Is.Not.Null);
            Assert.That(statusCatalog.TryValidate(out string catalogError), Is.True, catalogError);
            Assert.That(
                AssetDatabase.LoadAssetAtPath<IntentPresentationCatalog>(
                    "Assets/ScriptableObjects/UI/CardMode/IntentPresentationCatalog.asset"),
                Is.Not.Null);
            Assert.That(
                AssetDatabase.LoadAssetAtPath<EnemyCardViewCatalog>(
                    "Assets/ScriptableObjects/UI/CardMode/EnemyCardViewCatalog.asset"),
                Is.Not.Null);
            Assert.That(
                AssetDatabase.LoadMainAssetAtPath(
                    "Assets/Art/Fonts/NanumGothic CardDemo SDF.asset"),
                Is.Not.Null);
            Assert.That(
                AssetDatabase.LoadMainAssetAtPath(
                    "Assets/Art/UI/CardMode/Icons/CardModeInlineStatus.asset"),
                Is.Not.Null);

            string[] playableCardIds =
            {
                "card.basic_attack.pistol",
                "card.basic_attack.rifle",
                "card.basic_attack.flamethrower",
                "card.basic_defense",
                "card.extra_draw",
                "card.slow"
            };
            for (int index = 0; index < playableCardIds.Length; index++)
            {
                Game.Cards.CardData card =
                    AssetDatabase.LoadAssetAtPath<Game.Cards.CardData>(
                        $"Assets/ScriptableObjects/Cards/{playableCardIds[index]}.asset");
                Assert.That(card, Is.Not.Null, playableCardIds[index]);
                Assert.That(card.Artwork, Is.Not.Null, playableCardIds[index]);
            }

            Scene scene = EditorSceneManager.OpenPreviewScene(IntegrationScenePath);
            try
            {
                GameObject panel = FindGameObjectInScene(scene, "M3CardBattlePanel");
                GameObject demoRoot = FindGameObjectInScene(scene, "CardModeDemoRoot");
                Assert.That(panel, Is.Not.Null);
                Assert.That(demoRoot, Is.Not.Null);
                Assert.That(panel.activeSelf, Is.False);
                Assert.That(
                    demoRoot.GetComponent<CardEnemyTurnPresentationCoordinator>(),
                    Is.Not.Null);
                Assert.That(
                    demoRoot.GetComponent<CardDebugHudTogglePresenter>(),
                    Is.Not.Null);

                CardBattleHudPresenter hud =
                    panel.GetComponent<CardBattleHudPresenter>();
                Assert.That(hud, Is.Not.Null);
                var serialized = new SerializedObject(hud);
                Transform visualRoot = hud.transform.Find("CardModeDemoRoot")
                    ?? hud.transform;
                Assert.That(visualRoot.Find("Title"), Is.Null);
                Assert.That(visualRoot.Find("EnergyBadge"), Is.Not.Null);
                Assert.That(visualRoot.Find("CurrentTurn"), Is.Not.Null);
                Assert.That(
                    serialized.FindProperty("energyText").objectReferenceValue,
                    Is.SameAs(visualRoot.Find("EnergyBadge/Energy")
                        .GetComponent<Text>()));
                Assert.That(
                    serialized.FindProperty("completedTurnsText").objectReferenceValue,
                    Is.SameAs(visualRoot.Find("CurrentTurn").GetComponent<Text>()));
                string[] demoReferences =
                {
                    "playerPortrait",
                    "enemyViewCatalog",
                    "playerCombatantHud",
                    "enemyCombatantHud",
                    "enemyIntentHud",
                    "playerStatusHud",
                    "enemyStatusHud",
                    "playerHitFeedback",
                    "enemyHitFeedback",
                    "drawPilePresenter",
                    "discardPilePresenter",
                    "pileModalPresenter",
                    "enemyTurnCoordinator"
                };
                for (int index = 0; index < demoReferences.Length; index++)
                {
                    AssertAssigned(serialized, demoReferences[index]);
                }

                GameObject completeEnemy =
                    FindGameObjectInScene(scene, "CompleteEnemyTurnButton");
                Assert.That(completeEnemy, Is.Not.Null);
                Assert.That(completeEnemy.activeSelf, Is.False);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase(
            "enemy-normal-1",
            "Assets/Art/Sprites/Enemies/golem_turret_idle_sheet.png",
            "golem_turret_idle_0")]
        [TestCase(
            "enemy-territory-1",
            "Assets/Art/Sprites/Enemies/watcher_core_idle_sheet.png",
            "watcher_core_idle_0")]
        [TestCase(
            "enemy-chaser-1",
            "Assets/Art/Sprites/Enemies/boss_idol_idle_sheet.png",
            "boss_idol_idle_0")]
        [TestCase(
            "enemy-boss-1",
            "Assets/Art/Sprites/Enemies/boss_idol_idle_sheet.png",
            "boss_idol_idle_0")]
        [TestCase(
            "enemy-sentinel-1",
            "Assets/Art/Sprites/Enemies/sentinel_statue_idle_sheet.png",
            "sentinel_statue_idle_0")]
        [TestCase(
            "enemy-wisp-1",
            "Assets/Art/Sprites/Enemies/flame_wisp_idle_sheet.png",
            "flame_wisp_idle_0")]
        [TestCase(
            "enemy.colossus",
            "Assets/Art/Sprites/Enemies/bronze_colossus_idle_sheet.png",
            "bronze_colossus_idle_0")]
        [TestCase(
            "enemy.tortoise",
            "Assets/Art/Sprites/Enemies/stone_tortoise_idle_sheet.png",
            "stone_tortoise_idle_0")]
        [TestCase(
            "enemy.acolyte",
            "Assets/Art/Sprites/Enemies/cursed_acolyte_idle_sheet.png",
            "cursed_acolyte_idle_0")]
        [TestCase(
            "enemy.monk",
            "Assets/Art/Sprites/Enemies/barrier_monk_idle_sheet.png",
            "barrier_monk_idle_0")]
        [TestCase(
            "enemy.censer",
            "Assets/Art/Sprites/Enemies/chill_censer_idle_sheet.png",
            "chill_censer_idle_0")]
        [TestCase(
            "enemy.ballista",
            "Assets/Art/Sprites/Enemies/ballista_statue_idle_sheet.png",
            "ballista_statue_idle_0")]
        public void EnemyCardViewCatalog_UsesActionModeIdlePortrait(
            string definitionId,
            string idleSheetPath,
            string idleFrameName)
        {
            EnemyCardViewCatalog catalog =
                AssetDatabase.LoadAssetAtPath<EnemyCardViewCatalog>(
                    "Assets/ScriptableObjects/UI/CardMode/EnemyCardViewCatalog.asset");
            Sprite expected = FindSpriteFrame(idleSheetPath, idleFrameName);

            Assert.That(catalog, Is.Not.Null);
            Assert.That(expected, Is.Not.Null, $"{idleSheetPath}:{idleFrameName}");
            Assert.That(
                catalog.TryResolve(definitionId, out Sprite actual),
                Is.True,
                definitionId);
            Assert.That(actual, Is.Not.Null, definitionId);
            Assert.That(
                AssetDatabase.GetAssetPath(actual),
                Is.EqualTo(idleSheetPath),
                $"{definitionId} must use the action-mode idle sheet.");
            Assert.That(
                actual.name,
                Is.EqualTo(idleFrameName),
                $"{definitionId} must use the first action-mode idle frame.");
        }

        [TestCase(
            "status_slow",
            "Assets/Art/UI/CardMode/Icons/icon_status_slow.png")]
        [TestCase(
            "status_burn",
            "Assets/Art/UI/CardMode/Icons/icon_status_burn.png")]
        public void InlineStatusSpriteAsset_GlyphRetainsSourceSprite(
            string characterName,
            string sourceSpritePath)
        {
            Object spriteAsset = AssetDatabase.LoadMainAssetAtPath(
                "Assets/Art/UI/CardMode/Icons/CardModeInlineStatus.asset");
            Sprite expected =
                AssetDatabase.LoadAssetAtPath<Sprite>(sourceSpritePath);

            Assert.That(spriteAsset, Is.Not.Null);
            Assert.That(expected, Is.Not.Null, sourceSpritePath);

            var serializedAsset = new SerializedObject(spriteAsset);
            SerializedProperty characterTable =
                serializedAsset.FindProperty("m_SpriteCharacterTable");
            SerializedProperty glyphTable =
                serializedAsset.FindProperty("m_GlyphTable");
            Assert.That(characterTable, Is.Not.Null);
            Assert.That(glyphTable, Is.Not.Null);

            int glyphIndex = -1;
            for (int index = 0;
                 index < characterTable.arraySize;
                 index++)
            {
                SerializedProperty candidate =
                    characterTable.GetArrayElementAtIndex(index);
                if (candidate.FindPropertyRelative("m_Name").stringValue
                    == characterName)
                {
                    glyphIndex = candidate
                        .FindPropertyRelative("m_GlyphIndex")
                        .intValue;
                    break;
                }
            }

            Assert.That(glyphIndex, Is.GreaterThanOrEqualTo(0), characterName);
            Object actual = null;
            for (int index = 0; index < glyphTable.arraySize; index++)
            {
                SerializedProperty candidate =
                    glyphTable.GetArrayElementAtIndex(index);
                if (candidate.FindPropertyRelative("m_Index").intValue
                    == glyphIndex)
                {
                    actual = candidate
                        .FindPropertyRelative("sprite")
                        .objectReferenceValue;
                    break;
                }
            }

            Assert.That(
                actual,
                Is.SameAs(expected),
                $"{characterName} must retain its generated source sprite reference.");
        }

        private static void AssertAssigned(
            SerializedObject serializedObject,
            string propertyName)
        {
            SerializedProperty property =
                serializedObject.FindProperty(propertyName);
            Assert.That(
                property,
                Is.Not.Null,
                $"{serializedObject.targetObject.name}.{propertyName} is missing.");
            Assert.That(
                property.objectReferenceValue,
                Is.Not.Null,
                $"{serializedObject.targetObject.name}.{propertyName} is unassigned.");
        }

        private static void AssertActiveButton(Scene scene, string objectName)
        {
            GameObject target = FindGameObjectInScene(scene, objectName);
            Assert.That(target, Is.Not.Null, $"{objectName} is missing.");
            Assert.That(target.activeSelf, Is.True, $"{objectName} is inactive.");
            Assert.That(target.GetComponent<Button>(), Is.Not.Null);
        }

        private static Sprite FindSpriteFrame(string assetPath, string spriteName)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int index = 0; index < assets.Length; index++)
            {
                if (assets[index] is Sprite sprite && sprite.name == spriteName)
                {
                    return sprite;
                }
            }

            return null;
        }

        private static T FindComponentInScene<T>(Scene scene)
            where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                T component = roots[index].GetComponentInChildren<T>(true);
                if (component != null)
                {
                    return component;
                }
            }

            return null;
        }

        private static GameObject FindGameObjectInScene(
            Scene scene,
            string objectName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                Transform[] transforms =
                    roots[index].GetComponentsInChildren<Transform>(true);
                for (int childIndex = 0;
                     childIndex < transforms.Length;
                     childIndex++)
                {
                    if (transforms[childIndex].name == objectName)
                    {
                        return transforms[childIndex].gameObject;
                    }
                }
            }

            return null;
        }
    }
}
#endif
