#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using Game.ActionMode;
using Game.Battle;
using Game.Cards;
using Game.Core.Runtime;
using Game.Development;
using Game.Enemies;
using Game.GameFlow;
using Game.Rewards;
using Game.UI.Cards;
using Game.UI.Cards.Demo;
using Game.UI.Rewards;
using Game.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace Game.Tests.EditMode
{
    public sealed class M3IntegrationContentTests
    {
        private const string ScenePath = "Assets/Scenes/Development/Dev_Integration.unity";
        private const string CardValidationScenePath =
            "Assets/Scenes/Development/Dev_CardGame.unity";
        private const string ActionScenePath =
            "Assets/Scenes/Development/Dev_ActionEnemy.unity";
        private const string GameScenePath = "Assets/Scenes/Game.unity";
        private const string RewardRemovalPolicyPath =
            "Assets/ScriptableObjects/Rewards/RewardRemovalPolicy.asset";
        private const string CardRemovalOverlayPrefabPath =
            "Assets/Prefabs/UI/CardRemovalOverlay.prefab";
        private const string CardRemovalCardPrefabPath =
            "Assets/Prefabs/UI/CardRemovalCardView.prefab";
        private const string RewardSlotPrefabPath =
            "Assets/Prefabs/UI/RewardCandidateSlotView.prefab";
        private const string CardsFolder = "Assets/ScriptableObjects/Cards/";
        private const string EffectsFolder = "Assets/ScriptableObjects/CardEffects/";
        private const string BasicEnemyActionPath =
            "Assets/ScriptableObjects/EnemyActions/EnemyAction_BasicShot.asset";
        private const string ValidationBuilderTypeName =
            "Game.EditorTools.MvpCardValidationSceneBuilder, Assembly-CSharp-Editor";
        private const string IntegrationBuilderTypeName =
            "Game.EditorTools.M3IntegrationSceneBuilder, Assembly-CSharp-Editor";
        private const string IntegrationPatcherTypeName =
            "Game.EditorTools.CardModeUiScenePatcher, Assembly-CSharp-Editor";
        private const string CardRemovalPatcherTypeName =
            "Game.EditorTools.CardRemovalRewardScenePatcher, Assembly-CSharp-Editor";

        private static readonly ExpectedCard[] ExpectedCards =
        {
            new ExpectedCard("card.basic_defense", 1, CardType.Defense, CardTargetType.Self, CardEffectType.GainBlock, CardTargetRule.Self, 5),
            new ExpectedCard("card.extra_draw", 0, CardType.Utility, CardTargetType.Self, CardEffectType.Draw, CardTargetRule.Self, 2)
        };

        [Test]
        public void PersistentStarterCards_MatchCurrentSharedContracts()
        {
            var ids = new HashSet<string>();
            for (int index = 0; index < ExpectedCards.Length; index++)
            {
                ExpectedCard expected = ExpectedCards[index];
                CardData card = AssetDatabase.LoadAssetAtPath<CardData>(CardsFolder + expected.Id + ".asset");
                CardEffectData effect = AssetDatabase.LoadAssetAtPath<CardEffectData>(EffectsFolder + expected.Id + ".asset");

                Assert.That(card, Is.Not.Null, expected.Id + " card asset is missing.");
                Assert.That(effect, Is.Not.Null, expected.Id + " effect asset is missing.");
                Assert.That(ids.Add(card.Id), Is.True, "Card Id must be unique.");
                Assert.That(card.TryValidate(out string cardError), Is.True, cardError);
                Assert.That(effect.TryValidate(out string effectError), Is.True, effectError);
                Assert.That(card.Id, Is.EqualTo(expected.Id));
                Assert.That(card.Cost, Is.EqualTo(expected.Cost));
                Assert.That(card.CardType, Is.EqualTo(expected.CardType));
                Assert.That(card.TargetType, Is.EqualTo(expected.TargetType));
                Assert.That(card.Effects, Has.Length.EqualTo(1));
                Assert.That(card.Effects[0], Is.SameAs(effect));
                Assert.That(effect.EffectType, Is.EqualTo(expected.EffectType));
                Assert.That(effect.TargetRule, Is.EqualTo(expected.TargetRule));
                Assert.That(effect.BaseValue, Is.EqualTo(expected.Value));
            }

            CardData hollowPoint = AssetDatabase.LoadAssetAtPath<CardData>(
                CardsFolder + "card.slow.asset");
            Assert.That(hollowPoint, Is.Not.Null);
            Assert.That(hollowPoint.CardType, Is.EqualTo(CardType.Attack));
            Assert.That(hollowPoint.Effects, Has.Length.EqualTo(2));
            Assert.That(
                hollowPoint.Effects[0].EffectType,
                Is.EqualTo(CardEffectType.Damage));
            Assert.That(hollowPoint.Effects[0].BaseValue, Is.EqualTo(3));
            Assert.That(
                hollowPoint.Effects[1].EffectType,
                Is.EqualTo(CardEffectType.ApplyStatus));
            Assert.That(
                hollowPoint.Effects[1].StatusEffectId,
                Is.EqualTo(StatusEffects.SlowId));
            Assert.That(hollowPoint.Effects[1].Duration, Is.EqualTo(1f));
        }

        [Test]
        public void MvpStarterDeckLoader_LoadsApprovedCommonProfile()
        {
            Type builderType = Type.GetType(ValidationBuilderTypeName, throwOnError: true);
            MethodInfo loadStarterDeck = builderType.GetMethod(
                "LoadStarterDeck",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(loadStarterDeck, Is.Not.Null);

            CardData[] approved = (CardData[])loadStarterDeck.Invoke(null, null);
            Assert.That(approved, Has.Length.EqualTo(10));
            Assert.That(
                CountCards(approved, BasicAttackCardCatalog.SlotCardId),
                Is.EqualTo(4));
            Assert.That(CountCards(approved, "card.basic_defense"), Is.EqualTo(4));
            Assert.That(CountCards(approved, "card.extra_draw"), Is.EqualTo(1));
            Assert.That(CountCards(approved, "card.slow"), Is.EqualTo(1));
        }

        [Test]
        public void PromoteToIntegration_RefusesDifferentActiveScene()
        {
            Type builderType = Type.GetType(ValidationBuilderTypeName, throwOnError: true);
            MethodInfo promote = builderType.GetMethod(
                "PromoteToIntegration",
                BindingFlags.Static | BindingFlags.Public);
            Assert.That(promote, Is.Not.Null);

            Scene previous = SceneManager.GetActiveScene();
            Scene probe = EditorSceneManager.OpenScene(
                CardValidationScenePath,
                OpenSceneMode.Additive);
            try
            {
                Assert.That(SceneManager.SetActiveScene(probe), Is.True);
                Assert.That(
                    () => promote.Invoke(null, null),
                    Throws.TypeOf<TargetInvocationException>()
                        .With.InnerException.TypeOf<System.InvalidOperationException>());
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded)
                {
                    SceneManager.SetActiveScene(previous);
                }

                EditorSceneManager.CloseScene(probe, removeScene: true);
            }
        }

        [Test]
        public void M3IntegrationBuilder_RefusesToOverwriteExistingScene()
        {
            Type builderType = Type.GetType(IntegrationBuilderTypeName, throwOnError: true);
            MethodInfo create = builderType.GetMethod(
                "CreateContentAndScene",
                BindingFlags.Static | BindingFlags.Public);
            Assert.That(create, Is.Not.Null);
            Assert.That(
                () => create.Invoke(null, null),
                Throws.TypeOf<TargetInvocationException>()
                    .With.InnerException.TypeOf<System.InvalidOperationException>()
                    .And.InnerException.Message.Contains(
                        "Game/Setup/8. Promote Card Deck Comparison"));
        }

        [Test]
        public void WeaponBasicAttackCatalog_ContainsSlotAndAllSessionCards()
        {
            BasicAttackCardCatalog catalog =
                AssetDatabase.LoadAssetAtPath<BasicAttackCardCatalog>(
                    CardsFolder + "BasicAttackCardCatalog.asset");
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.TryValidate(out string error), Is.True, error);
            Assert.That(catalog.BasicAttackSlotCard.Id,
                Is.EqualTo(BasicAttackCardCatalog.SlotCardId));
            Assert.That(
                catalog.TryGetAttackCard(StandardWeaponIds.Sniper, out CardData sniper),
                Is.True);
            Assert.That(sniper.Effects[0].BaseValue, Is.EqualTo(12));
            Assert.That(
                catalog.TryGetAttackCard(StandardWeaponIds.Rifle, out CardData rifle),
                Is.True);
            Assert.That(rifle.Effects[0].BaseValue, Is.EqualTo(10));
            Assert.That(
                catalog.TryGetAttackCard(
                    StandardWeaponIds.Flamethrower,
                    out CardData flamethrower),
                Is.True);
            Assert.That(flamethrower.Effects, Has.Length.EqualTo(2));
            Assert.That(flamethrower.Effects[0].BaseValue, Is.EqualTo(3));
            Assert.That(flamethrower.Effects[1].StatusEffectId,
                Is.EqualTo(StatusEffects.BurnId));
            Assert.That(flamethrower.Effects[1].BaseValue, Is.Zero);
            Assert.That(flamethrower.Effects[1].Duration, Is.Zero);
            Assert.That(flamethrower.Effects[1].StackCount, Is.EqualTo(1));
        }

        [Test]
        public void PersistentBasicEnemyAction_MatchesThreeByOneContentSpec()
        {
            EnemyActionData action =
                AssetDatabase.LoadAssetAtPath<EnemyActionData>(BasicEnemyActionPath);

            Assert.That(action, Is.Not.Null);
            Assert.That(action.IntentType, Is.EqualTo(IntentType.Attack));
            Assert.That(action.DamagePerHit, Is.EqualTo(3));
            Assert.That(action.HitCount, Is.EqualTo(1));
        }

        [Test]
        public void DevIntegration_UsesPersistentContentAndRealActionCardComposition()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                Assert.That(FindComponent<BattleModeController>(scene), Is.Not.Null);
                GameObject panel = FindGameObject(scene, "M3CardBattlePanel");
                CardBattleHudPresenter hud = panel == null
                    ? null
                    : panel.GetComponent<CardBattleHudPresenter>();
                Assert.That(hud, Is.Not.Null);
                Assert.That(FindComponent<EventSystem>(scene), Is.Not.Null);
                // Enemies are spawn-only: the scene holds spawn points, not instances.
                Assert.That(FindComponents<EnemySpawnPoint>(scene), Has.Count.EqualTo(8));
                Assert.That(FindComponents<EnemyController>(scene), Is.Empty);
                Assert.That(FindComponent<CardRuntimeDemoController>(scene), Is.Null,
                    "Integration scene must not use the runtime-created CARD-008 fixture.");

                BattleModeController mode = FindComponent<BattleModeController>(scene);
                CardData[] starterDeck =
                    ReadPrivateField<CardData[]>(mode, "_starterDeck");
                Assert.That(starterDeck, Has.Length.EqualTo(10));
                Assert.That(
                    CountCards(starterDeck, BasicAttackCardCatalog.SlotCardId),
                    Is.EqualTo(4));
                Assert.That(
                    CountCards(starterDeck, "card.basic_defense"),
                    Is.EqualTo(4));
                Assert.That(
                    CountCards(starterDeck, "card.extra_draw"),
                    Is.EqualTo(1));
                Assert.That(
                    CountCards(starterDeck, "card.slow"),
                    Is.EqualTo(1));
                Assert.That(ReadPrivateField<CardBattleHudPresenter>(mode, "_cardBattleHud"), Is.SameAs(hud));
                Assert.That(
                    ReadPrivateField<BasicAttackCardCatalog>(
                        mode,
                        "_basicAttackCardCatalog"),
                    Is.Not.Null);
                Assert.That(ReadPrivateField<float>(mode, "_actionSecondsBeforeCardMode"), Is.EqualTo(20f));
                CardDuelRunner cardDuel = FindComponent<CardDuelRunner>(scene);
                Assert.That(cardDuel, Is.Not.Null);
                Assert.That(
                    ReadPrivateField<CardBattleHudPresenter>(cardDuel, "_hud"),
                    Is.SameAs(hud),
                    "CardDuelRunner must bind the same HUD panel that BattleModeController displays.");
                CardData[] duelDeck =
                    ReadPrivateField<CardData[]>(cardDuel, "_deckComposition");
                Assert.That(duelDeck, Is.EqualTo(starterDeck));
                Assert.That(
                    FindComponent<CardDeckProfileSelector>(scene),
                    Is.Null,
                    "Dev_Integration grows its common deck through rewards; "
                    + "archetype selection belongs only in Dev_CardGame.");
                CardPileModalPresenter pile =
                    FindComponent<CardPileModalPresenter>(scene);
                Assert.That(pile, Is.Not.Null);
                ScrollRect scroll = ReadPrivateField<ScrollRect>(
                    pile,
                    "scrollRect");
                Assert.That(scroll, Is.Not.Null);
                RectTransform content = ReadPrivateField<RectTransform>(
                    pile,
                    "contentRoot");
                Assert.That(scroll.content, Is.SameAs(content));
                Assert.That(content.parent, Is.SameAs(scroll.viewport));
                Assert.That(scroll.viewport.GetComponent<RectMask2D>(), Is.Not.Null);
                Assert.That(content.GetComponent<VerticalLayoutGroup>(), Is.Not.Null);
                Assert.That(content.GetComponent<ContentSizeFitter>(), Is.Not.Null);
                Assert.That(scroll.horizontal, Is.False);
                Assert.That(scroll.vertical, Is.True);
                Assert.That(scroll.verticalScrollbar, Is.Not.Null);
                Assert.That(
                    ReadPrivateField<GameObject>(pile, "emptyStateRoot"),
                    Is.Not.Null);

                RewardPanelPresenter rewardPanel =
                    FindComponent<RewardPanelPresenter>(scene);
                Assert.That(rewardPanel, Is.Not.Null);
                Assert.That(
                    ReadPrivateField<RewardSlotView[]>(rewardPanel, "_slots"),
                    Has.Length.EqualTo(5));

                RewardFlowController rewardFlow =
                    FindComponent<RewardFlowController>(scene);
                Assert.That(rewardFlow, Is.Not.Null);
                RewardTableData normal = ReadPrivateField<RewardTableData>(
                    rewardFlow,
                    "_rewardTable");
                RewardTableData boss = ReadPrivateField<RewardTableData>(
                    rewardFlow,
                    "_bossRewardTable");
                Assert.That(
                    normal,
                    Is.SameAs(AssetDatabase.LoadAssetAtPath<RewardTableData>(
                        "Assets/ScriptableObjects/Rewards/RewardTable_Normal.asset")));
                Assert.That(
                    boss,
                    Is.SameAs(AssetDatabase.LoadAssetAtPath<RewardTableData>(
                        "Assets/ScriptableObjects/Rewards/RewardTable_Boss.asset")));
                AssertRewardPool(normal.CardPool);
                AssertRewardPool(boss.CardPool);
                Assert.That(normal.SlotCount, Is.EqualTo(3));
                Assert.That(boss.SlotCount, Is.EqualTo(5));
                Assert.That(boss.GuaranteedGunSlots, Is.EqualTo(1));
                Assert.That(FindGameObject(scene, "M3CardBattlePanel"), Is.Not.Null);
                Assert.That(FindGameObject(scene, "PlayerHealth"), Is.Not.Null);
                Assert.That(FindGameObject(scene, "PlayerHealthBar"), Is.Not.Null);
                Assert.That(FindGameObject(scene, "Block"), Is.Not.Null);
                Assert.That(FindGameObject(scene, "EnemyHealth"), Is.Not.Null);
                Assert.That(FindGameObject(scene, "EnemyHealthBar"), Is.Not.Null);
                Assert.That(FindGameObject(scene, "EndTurnButton"), Is.Not.Null);
                Assert.That(FindGameObject(scene, "CompleteEnemyTurnButton"), Is.Not.Null);

                Room room2 = FindGameObject(scene, "Room2")?.GetComponent<Room>();
                Room room3 = FindGameObject(scene, "Room3")?.GetComponent<Room>();
                Room room4 = FindGameObject(scene, "Room4")?.GetComponent<Room>();
                Assert.That(room2, Is.Not.Null);
                Assert.That(room3, Is.Not.Null);
                Assert.That(room4, Is.Not.Null);
                EnemySpawnPoint[] room2Spawns = ReadPrivateField<EnemySpawnPoint[]>(room2, "_spawnPoints");
                EnemySpawnPoint[] room3Spawns = ReadPrivateField<EnemySpawnPoint[]>(room3, "_spawnPoints");
                EnemySpawnPoint[] room4Spawns = ReadPrivateField<EnemySpawnPoint[]>(room4, "_spawnPoints");
                Assert.That(room2Spawns, Has.Length.EqualTo(3));
                Assert.That(room3Spawns, Has.Length.EqualTo(3));
                Assert.That(room4Spawns, Has.Length.EqualTo(2));
                Assert.That(CountSpawnEnemyId(room2Spawns, "enemy-normal-1"), Is.EqualTo(2));
                Assert.That(CountSpawnEnemyId(room2Spawns, "enemy-territory-1"), Is.EqualTo(1));
                Assert.That(CountSpawnEnemyId(room3Spawns, "enemy-sentinel-1"), Is.EqualTo(1));
                Assert.That(CountSpawnEnemyId(room3Spawns, "enemy-wisp-1"), Is.EqualTo(2));
                Assert.That(CountSpawnEnemyId(room4Spawns, "enemy-chaser-1"), Is.EqualTo(1));
                Assert.That(CountSpawnEnemyId(room4Spawns, "enemy-sentinel-1"), Is.EqualTo(1));

                ActionBattleController actionBattle = FindComponent<ActionBattleController>(scene);
                Room[] rooms = ReadPrivateField<Room[]>(actionBattle, "_rooms");
                Assert.That(rooms, Is.EqualTo(new[] { room2, room3, room4 }));

                var serializedHud = new SerializedObject(hud);
                Assert.That(
                    serializedHud.FindProperty("requireCombatantHud").boolValue,
                    Is.True);
                string[] requiredHudReferences =
                {
                    "playerHealthText",
                    "playerHealthBar",
                    "blockText",
                    "enemyHealthText",
                    "enemyHealthBar"
                };
                for (int index = 0; index < requiredHudReferences.Length; index++)
                {
                    string propertyName = requiredHudReferences[index];
                    Assert.That(
                        serializedHud.FindProperty(propertyName).objectReferenceValue,
                        Is.Not.Null,
                        propertyName + " must be wired.");
                }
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
        public void ProductionRewardRemovalPolicy_UsesApprovedProbabilities()
        {
            RewardRemovalPolicyData policy =
                AssetDatabase.LoadAssetAtPath<RewardRemovalPolicyData>(
                    RewardRemovalPolicyPath);

            Assert.That(policy, Is.Not.Null);
            Assert.That(
                AssetDatabase.GetAssetPath(policy),
                Is.EqualTo(RewardRemovalPolicyPath));
            Assert.That(policy.NormalCombatProbability, Is.EqualTo(0.15f));
            Assert.That(policy.BossCombatProbability, Is.EqualTo(1f));
            Assert.That(policy.SafeChestProbability, Is.EqualTo(0.5f));
            Assert.That(
                policy.TryValidate(out string policyError),
                Is.True,
                policyError);
        }

        [Test]
        public void Game_UsesProductionCardRemovalPolicyAndPanelWiring()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(GameScenePath);
            try
            {
                List<RewardFlowController> rewardFlows =
                    FindComponents<RewardFlowController>(scene);
                Assert.That(rewardFlows, Has.Count.EqualTo(1));

                RewardFlowController rewardFlow = rewardFlows[0];
                RewardRemovalPolicyData expectedPolicy =
                    AssetDatabase.LoadAssetAtPath<RewardRemovalPolicyData>(
                        RewardRemovalPolicyPath);
                Assert.That(expectedPolicy, Is.Not.Null);

                var serializedRewardFlow = new SerializedObject(rewardFlow);
                serializedRewardFlow.UpdateIfRequiredOrScript();
                SerializedProperty removalPolicyProperty =
                    serializedRewardFlow.FindProperty("_removalPolicy");
                Assert.That(removalPolicyProperty, Is.Not.Null);
                Assert.That(
                    removalPolicyProperty.objectReferenceValue,
                    Is.SameAs(expectedPolicy));
                Assert.That(
                    AssetDatabase.GetAssetPath(
                        removalPolicyProperty.objectReferenceValue),
                    Is.EqualTo(RewardRemovalPolicyPath));

                List<CardRemovalPanelPresenter> removalPanels =
                    FindComponents<CardRemovalPanelPresenter>(scene);
                Assert.That(removalPanels, Has.Count.EqualTo(1));
                CardRemovalPanelPresenter expectedPanel = removalPanels[0];
                Assert.That(expectedPanel.gameObject.scene.path, Is.EqualTo(GameScenePath));
                Assert.That(
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(
                        expectedPanel.gameObject),
                    Is.EqualTo(CardRemovalOverlayPrefabPath));

                SerializedProperty removalPanelProperty =
                    serializedRewardFlow.FindProperty("_cardRemovalPanel");
                Assert.That(removalPanelProperty, Is.Not.Null);
                Assert.That(
                    removalPanelProperty.objectReferenceValue,
                    Is.SameAs(expectedPanel));

                GameObject overlay = FindGameObject(scene, "CardRemovalOverlay");
                Assert.That(overlay, Is.Not.Null);
                Assert.That(overlay.activeSelf, Is.False);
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
        public void Game_RewardPanelUsesFiveSharedCardViewSlots()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(GameScenePath);
            try
            {
                RewardPanelPresenter rewardPanel =
                    FindComponent<RewardPanelPresenter>(scene);
                Assert.That(rewardPanel, Is.Not.Null);
                RewardSlotView[] slots = ReadPrivateField<RewardSlotView[]>(
                    rewardPanel,
                    "_slots");
                Assert.That(slots, Has.Length.EqualTo(5));
                for (int index = 0; index < slots.Length; index++)
                {
                    Assert.That(slots[index], Is.Not.Null, index.ToString());
                    Assert.That(
                        PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(
                            slots[index].gameObject),
                        Is.EqualTo(RewardSlotPrefabPath),
                        index.ToString());
                    Assert.That(
                        slots[index].GetComponent<CardView>().enabled,
                        Is.False,
                        index.ToString());
                }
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
        public void CardRemovalRewardScenePatcher_RepairsExistingBrokenOverlay()
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var parent = new GameObject("RewardCanvas", typeof(RectTransform));
                SceneManager.MoveGameObjectToScene(parent, scene);
                var brokenOverlay = new GameObject(
                    "CardRemovalOverlay",
                    typeof(RectTransform),
                    typeof(CardRemovalPanelPresenter));
                brokenOverlay.transform.SetParent(parent.transform, false);
                CardRemovalPanelPresenter brokenPresenter =
                    brokenOverlay.GetComponent<CardRemovalPanelPresenter>();
                MethodInfo hasReferences = typeof(CardRemovalPanelPresenter).GetMethod(
                    "HasReferences",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(hasReferences, Is.Not.Null);
                Assert.That(hasReferences.Invoke(brokenPresenter, null), Is.False);

                Type patcher = Type.GetType(CardRemovalPatcherTypeName);
                Assert.That(patcher, Is.Not.Null);
                MethodInfo ensureOverlay = patcher.GetMethod(
                    "EnsureOverlay",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(ensureOverlay, Is.Not.Null);
                CardRemovalPanelPresenter repaired =
                    ensureOverlay.Invoke(null, new object[] { brokenOverlay })
                    as CardRemovalPanelPresenter;

                Assert.That(repaired, Is.SameAs(brokenPresenter));
                Assert.That(hasReferences.Invoke(repaired, null), Is.True);
                Assert.That(
                    ReadPrivateField<CardRemovalEntryView[]>(repaired, "_entries"),
                    Has.Length.EqualTo(24));

                GameObject removalCardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    CardRemovalCardPrefabPath);
                Assert.That(removalCardPrefab, Is.Not.Null);
                Assert.That(
                    removalCardPrefab.GetComponent<Game.UI.Cards.CardView>().enabled,
                    Is.False);
                Assert.That(
                    removalCardPrefab.GetComponent<CardRemovalEntryView>(),
                    Is.Not.Null);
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
        public void CardModeUiScenePatcher_PreflightRejectsMissingComposition()
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            try
            {
                Exception error = InvokeIntegrationPatcher("PreflightPatch", scene);
                Assert.That(error, Is.TypeOf<InvalidOperationException>());
                Assert.That(
                    scene.GetRootGameObjects(),
                    Is.Empty,
                    "Preflight must not mutate an invalid Scene.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void CardModeUiScenePatcher_PreflightRejectsArchetypeSelectorWithoutMutation()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                BattleModeController mode = FindComponent<BattleModeController>(scene);
                CardData[] before = ReadPrivateField<CardData[]>(mode, "_starterDeck");
                var selectorRoot = new GameObject("ForbiddenArchetypeSelector");
                SceneManager.MoveGameObjectToScene(selectorRoot, scene);
                selectorRoot.AddComponent<CardDeckProfileSelector>();

                Exception error = InvokeIntegrationPatcher("PreflightPatch", scene);

                Assert.That(error, Is.TypeOf<InvalidOperationException>());
                Assert.That(
                    ReadPrivateField<CardData[]>(mode, "_starterDeck"),
                    Is.EqualTo(before));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void CardModeUiScenePatcher_IsIdempotentInPreviewScene()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                Assert.That(
                    InvokeIntegrationPatcher("PreflightPatch", scene),
                    Is.Null);
                Assert.That(
                    InvokeIntegrationPatcher("PatchCommonStarterDeck", scene),
                    Is.Null);
                Assert.That(
                    InvokeIntegrationPatcher("PatchPileModal", scene),
                    Is.Null);
                Assert.That(
                    InvokeIntegrationPatcher("PatchCommonStarterDeck", scene),
                    Is.Null);
                Assert.That(
                    InvokeIntegrationPatcher("PatchPileModal", scene),
                    Is.Null);

                CardPileModalPresenter pile =
                    FindComponent<CardPileModalPresenter>(scene);
                ScrollRect[] scrolls =
                    pile.GetComponentsInChildren<ScrollRect>(true);
                Assert.That(scrolls, Has.Length.EqualTo(1));
                Assert.That(
                    scrolls[0].GetComponentsInChildren<Scrollbar>(true),
                    Has.Length.EqualTo(1));
                Assert.That(
                    scrolls[0].viewport.Find("EmptyState"),
                    Is.Not.Null);
                Assert.That(
                    scrolls[0].content.parent,
                    Is.SameAs(scrolls[0].viewport));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void DevActionEnemy_UsesSlotDeckAndValidWeaponCatalog()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(ActionScenePath);
            try
            {
                BattleModeController mode =
                    FindComponent<BattleModeController>(scene);
                Assert.That(mode, Is.Not.Null);

                CardData[] starterDeck =
                    ReadPrivateField<CardData[]>(mode, "_starterDeck");
                Assert.That(starterDeck, Has.Length.EqualTo(12));
                Assert.That(
                    CountCards(starterDeck, BasicAttackCardCatalog.SlotCardId),
                    Is.EqualTo(4));
                Assert.That(
                    CountCards(starterDeck, "card.basic_defense"),
                    Is.EqualTo(4));
                Assert.That(
                    CountCards(starterDeck, "card.extra_draw"),
                    Is.EqualTo(2));
                Assert.That(
                    CountCards(starterDeck, "card.slow"),
                    Is.EqualTo(2));
                Assert.That(
                    CountCards(starterDeck, "card.basic_attack"),
                    Is.Zero);
                Assert.That(
                    CountCards(
                        starterDeck,
                        BasicAttackCardCatalog.SniperCardId),
                    Is.Zero);
                Assert.That(
                    CountCards(
                        starterDeck,
                        BasicAttackCardCatalog.RifleCardId),
                    Is.Zero);
                Assert.That(
                    CountCards(
                        starterDeck,
                        BasicAttackCardCatalog.FlamethrowerCardId),
                    Is.Zero);

                BasicAttackCardCatalog catalog =
                    ReadPrivateField<BasicAttackCardCatalog>(
                        mode,
                        "_basicAttackCardCatalog");
                Assert.That(catalog, Is.Not.Null);
                Assert.That(
                    catalog.TryValidate(out string catalogError),
                    Is.True,
                    catalogError);

                CardDuelRunner cardDuel =
                    FindComponent<CardDuelRunner>(scene);
                Assert.That(cardDuel, Is.Not.Null);
                Assert.That(
                    ReadPrivateField<CardData[]>(
                        cardDuel,
                        "_deckComposition"),
                    Is.EqualTo(starterDeck));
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
        public void DevActionEnemy_DungeonGeometryUsesSolidRectsAndWorldSizedColliders()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(ActionScenePath);
            try
            {
                GameObject floor = FindGameObject(scene, "Floor_Room1");
                Assert.That(floor, Is.Not.Null);
                SpriteRenderer floorRenderer = floor.GetComponent<SpriteRenderer>();
                Assert.That(floorRenderer, Is.Not.Null);
                Assert.That(floorRenderer.sprite, Is.Not.Null);
                Assert.That(
                    floorRenderer.sprite.name,
                    Is.EqualTo("dev_solid_rect"));
                Assert.That(
                    floorRenderer.sprite.rect.size,
                    Is.EqualTo(
                        new Vector2(
                            floorRenderer.sprite.texture.width,
                            floorRenderer.sprite.texture.height)));
                Assert.That(
                    floorRenderer.enabled,
                    Is.False,
                    "Collision-only floor renderers must stay hidden behind the tilemap.");

                AssertWorldSizedCollider(scene, "Divider_Upper", new Vector2(1f, 10.4f));
                AssertWorldSizedCollider(scene, "Divider_Lower", new Vector2(1f, 10.4f));
                AssertWorldSizedCollider(scene, "Wall_Top", new Vector2(169f, 1f));
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
        }

        [TestCase(ActionScenePath)]
        [TestCase(ScenePath)]
        public void DevelopmentScene_PixelArtVisualsReplacePlaceholders(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(scenePath);
            try
            {
                Assert.That(FindGameObject(scene, "TempleTilemapRoot"), Is.Not.Null);
                Assert.That(
                    FindGameObject(scene, "FloorTilemap")?.GetComponent<Tilemap>(),
                    Is.Not.Null);
                Assert.That(
                    FindGameObject(scene, "WallTilemap")?.GetComponent<Tilemap>(),
                    Is.Not.Null);
                Assert.That(
                    FindGameObject(scene, "PitTilemap")?.GetComponent<Tilemap>(),
                    Is.Not.Null);

                GameObject player = FindGameObject(scene, "Player");
                Assert.That(player, Is.Not.Null);
                Assert.That(
                    player.GetComponentInChildren<SoldierAimVisual>(true),
                    Is.Not.Null);
                AssertPlaceholderViewHidden(player);

                // Enemies are spawn-only: their pixel-art visuals live on the spawn
                // prefabs, so the scene itself holds no enemy instances or visuals.
                List<EnemySpawnPoint> spawnPoints = FindComponents<EnemySpawnPoint>(scene);
                Assert.That(spawnPoints, Has.Count.EqualTo(8));
                Assert.That(FindComponents<EnemyController>(scene), Is.Empty);
                Assert.That(CountSpawnVisual<GolemTurretVisual>(spawnPoints), Is.EqualTo(2));
                Assert.That(CountSpawnVisual<WatcherCoreVisual>(spawnPoints), Is.EqualTo(1));
                Assert.That(CountSpawnVisual<BossIdolVisual>(spawnPoints), Is.EqualTo(1));
                Assert.That(CountSpawnVisual<SentinelStatueVisual>(spawnPoints), Is.EqualTo(2));
                Assert.That(CountSpawnVisual<FlameWispVisual>(spawnPoints), Is.EqualTo(2));
                for (int index = 0; index < spawnPoints.Count; index++)
                {
                    EnemyController prefab = spawnPoints[index].EnemyPrefab;
                    Assert.That(prefab, Is.Not.Null);
                    AssertPlaceholderViewHidden(prefab.gameObject);
                }
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
        }

        [TestCase(ActionScenePath)]
        [TestCase(ScenePath)]
        public void DevelopmentScene_DoorVisualKeepsAuthoredWorldSize(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(scenePath);
            try
            {
                AssertDoorVisualWorldSize(scene, "Door_Room2");
                AssertDoorVisualWorldSize(scene, "Door_Room3");
                AssertDoorVisualWorldSize(scene, "Door_Room4");
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
        }

        [TestCase(ActionScenePath)]
        [TestCase(ScenePath)]
        public void DevelopmentScene_HazardPitsRetainGameplayAndVisualWiring(
            string scenePath)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(scenePath);
            try
            {
                Assert.That(
                    FindGameObject(scene, "PitTilemap")?.GetComponent<Tilemap>(),
                    Is.Not.Null);
                AssertHazardPit(scene, "Pit_Room2_A", new Vector2(2f, 4f));
                AssertHazardPit(scene, "Pit_Room2_B", new Vector2(2f, 2f));
                AssertHazardPit(scene, "Pit_Room3_A", new Vector2(2f, 4f));
                AssertHazardPit(scene, "Pit_Room3_B", new Vector2(2f, 2f));
                AssertHazardPit(scene, "Pit_Room4_A", new Vector2(2f, 4f));
                AssertHazardPit(scene, "Pit_Room4_B", new Vector2(2f, 2f));
                Assert.That(FindComponents<HazardPit>(scene), Has.Count.EqualTo(6));
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
        }

        private static void AssertDoorVisualWorldSize(Scene scene, string doorName)
        {
            GameObject door = FindGameObject(scene, doorName);
            Assert.That(door, Is.Not.Null);
            Transform visual = door.transform.Find("DoorVisual");
            Assert.That(visual, Is.Not.Null);
            SpriteRenderer renderer = visual.GetComponent<SpriteRenderer>();
            Assert.That(renderer, Is.Not.Null);
            Assert.That(renderer.sprite, Is.Not.Null);
            Assert.That(renderer.bounds.size.x, Is.EqualTo(1f).Within(0.01f));
            Assert.That(renderer.bounds.size.y, Is.EqualTo(6f).Within(0.01f));
        }

        private static void AssertHazardPit(
            Scene scene,
            string objectName,
            Vector2 expectedSize)
        {
            GameObject pit = FindGameObject(scene, objectName);
            Assert.That(pit, Is.Not.Null, objectName);
            Assert.That(pit.GetComponent<HazardPit>(), Is.Not.Null, objectName);
            BoxCollider2D area = pit.GetComponent<BoxCollider2D>();
            Assert.That(area, Is.Not.Null, objectName);
            Assert.That(area.isTrigger, Is.True, objectName);
            Assert.That(
                area.bounds.size.x,
                Is.EqualTo(expectedSize.x).Within(0.01f),
                objectName);
            Assert.That(
                area.bounds.size.y,
                Is.EqualTo(expectedSize.y).Within(0.01f),
                objectName);
        }

        private static void AssertPlaceholderViewHidden(GameObject owner)
        {
            Transform view = owner.transform.Find("View");
            Assert.That(view, Is.Not.Null, owner.name + " has no placeholder View.");
            SpriteRenderer renderer = view.GetComponent<SpriteRenderer>();
            Assert.That(renderer, Is.Not.Null);
            Assert.That(
                renderer.enabled,
                Is.False,
                owner.name + " still exposes its placeholder Sprite.");
        }

        private static void AssertWorldSizedCollider(
            Scene scene,
            string objectName,
            Vector2 expectedSize)
        {
            GameObject gameObject = FindGameObject(scene, objectName);
            Assert.That(gameObject, Is.Not.Null);
            BoxCollider2D collider = gameObject.GetComponent<BoxCollider2D>();
            Assert.That(collider, Is.Not.Null);
            Assert.That(
                collider.bounds.size.x,
                Is.EqualTo(expectedSize.x).Within(0.01f));
            Assert.That(
                collider.bounds.size.y,
                Is.EqualTo(expectedSize.y).Within(0.01f));
        }

        private static T ReadPrivateField<T>(Component component, string fieldName)
        {
            FieldInfo field = component.GetType().GetField(fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName + " field is missing.");
            return (T)field.GetValue(component);
        }

        private static Exception InvokeIntegrationPatcher(
            string methodName,
            Scene scene)
        {
            Type patcher = Type.GetType(IntegrationPatcherTypeName);
            Assert.That(patcher, Is.Not.Null);
            MethodInfo method = patcher.GetMethod(
                methodName,
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, methodName + " is missing.");
            try
            {
                method.Invoke(null, new object[] { scene });
                return null;
            }
            catch (TargetInvocationException exception)
            {
                return exception.InnerException ?? exception;
            }
        }

        private static int CountCards(IReadOnlyList<CardData> cards, string id)
        {
            int count = 0;
            for (int index = 0; index < cards.Count; index++)
            {
                if (cards[index] != null && cards[index].Id == id)
                {
                    count++;
                }
            }

            return count;
        }

        private static void AssertRewardPool(IReadOnlyList<CardData> cards)
        {
            string[] expectedIds =
            {
                "card.extra_draw",
                "card.slow",
                "card.snipe",
                "card.flame_shield",
                "card.shield_bash",
                "card.shield_throw",
                "card.titanium_shield",
                "card.ballistic_plate_upgrade",
                "card.incendiary_round",
                "card.fuel_injection",
                "card.ignite",
                "card.incinerate"
            };
            Assert.That(cards.Count, Is.EqualTo(expectedIds.Length));
            for (int index = 0; index < expectedIds.Length; index++)
            {
                Assert.That(cards[index], Is.Not.Null);
                Assert.That(cards[index].Id, Is.EqualTo(expectedIds[index]));
            }
        }

        private static int CountSpawnVisual<T>(List<EnemySpawnPoint> spawnPoints) where T : Component
        {
            int count = 0;
            for (int index = 0; index < spawnPoints.Count; index++)
            {
                EnemyController prefab = spawnPoints[index] != null
                    ? spawnPoints[index].EnemyPrefab
                    : null;
                if (prefab != null && prefab.GetComponentInChildren<T>(true) != null)
                {
                    count++;
                }
            }

            return count;
        }

        private static int CountSpawnEnemyId(EnemySpawnPoint[] spawnPoints, string id)
        {
            int count = 0;
            for (int index = 0; index < spawnPoints.Length; index++)
            {
                EnemyController prefab = spawnPoints[index] != null
                    ? spawnPoints[index].EnemyPrefab
                    : null;
                if (prefab != null && prefab.Data != null && prefab.Data.Id == id)
                {
                    count++;
                }
            }

            return count;
        }

        private static T FindComponent<T>(Scene scene) where T : Component
        {
            List<T> components = FindComponents<T>(scene);
            return components.Count == 0 ? null : components[0];
        }

        private static List<T> FindComponents<T>(Scene scene) where T : Component
        {
            var components = new List<T>();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                components.AddRange(roots[index].GetComponentsInChildren<T>(true));
            }

            return components;
        }

        private static GameObject FindGameObject(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                Transform[] transforms = roots[index].GetComponentsInChildren<Transform>(true);
                for (int child = 0; child < transforms.Length; child++)
                {
                    if (transforms[child].name == name)
                    {
                        return transforms[child].gameObject;
                    }
                }
            }

            return null;
        }

        private readonly struct ExpectedCard
        {
            public ExpectedCard(string id, int cost, CardType cardType, CardTargetType targetType, CardEffectType effectType, CardTargetRule targetRule, int value)
            {
                Id = id;
                Cost = cost;
                CardType = cardType;
                TargetType = targetType;
                EffectType = effectType;
                TargetRule = targetRule;
                Value = value;
            }

            public string Id { get; }
            public int Cost { get; }
            public CardType CardType { get; }
            public CardTargetType TargetType { get; }
            public CardEffectType EffectType { get; }
            public CardTargetRule TargetRule { get; }
            public int Value { get; }
        }
    }
}
#endif
