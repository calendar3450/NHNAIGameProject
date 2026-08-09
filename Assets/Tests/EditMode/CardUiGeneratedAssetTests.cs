#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using Game.Cards;
using Game.Cards.Presentation;
using Game.Development;
using Game.UI;
using Game.UI.Cards;
using Game.UI.Cards.Demo;
using Game.UI.Rewards;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Tests.EditMode
{
    public sealed class CardUiGeneratedAssetTests
    {
        private const string ScenePath =
            "Assets/Scenes/Development/Dev_CoreCard.unity";
        private const string PrefabPath =
            "Assets/Prefabs/UI/CardView.prefab";
        private const string RewardSlotPrefabPath =
            "Assets/Prefabs/UI/RewardCandidateSlotView.prefab";
        private const string RemovalCardPrefabPath =
            "Assets/Prefabs/UI/CardRemovalCardView.prefab";
        private const string RemovalOverlayPrefabPath =
            "Assets/Prefabs/UI/CardRemovalOverlay.prefab";
        private const string RemovalButtonSpritePath =
            "Assets/Art/UI/CardMode/Common/ui_card_removal_button.png";
        private const string RemovalRewardArtworkPath =
            "Assets/Resources/Sprites/Rewards/art_reward_card_removal.png";
        private const string DemoFontPath =
            "Assets/Art/Fonts/NanumGothic CardDemo SDF.asset";
        private const string DemoSourceFontPath =
            "Assets/Art/Fonts/NanumGothic-Regular.ttf";
        private const string IntegrationScenePath =
            "Assets/Scenes/Development/Dev_Integration.unity";

        private static readonly string[] RequiredCardUiTexts =
        {
            "카드 제거",
            "영구 덱에서 카드 1장을 선택해 제거합니다.",
            "영구 제거할 카드 선택",
            "선택한 카드를 영구 제거하시겠습니까?",
            "기본 공격 슬롯은 최소 1장 필요합니다.",
            "덱의 마지막 카드는 제거할 수 없습니다.",
            "기본 공격 슬롯이 없어 제거할 수 없습니다.",
            "이 카드는 지금 제거할 수 없습니다.",
            "둔화 적용"
        };

        [Test]
        public void CardRemovalRewardArtwork_UsesApprovedImportContract()
        {
            TextureImporter importer =
                AssetImporter.GetAtPath(RemovalRewardArtworkPath) as TextureImporter;
            Texture2D texture =
                AssetDatabase.LoadAssetAtPath<Texture2D>(RemovalRewardArtworkPath);
            Sprite sprite =
                AssetDatabase.LoadAssetAtPath<Sprite>(RemovalRewardArtworkPath);

            Assert.That(importer, Is.Not.Null);
            Assert.That(texture, Is.Not.Null);
            Assert.That(sprite, Is.Not.Null);
            Assert.That(texture.width, Is.EqualTo(512));
            Assert.That(texture.height, Is.EqualTo(336));
            Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single));
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(importer.mipmapEnabled, Is.False);
            Assert.That(importer.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
            Assert.That(importer.sRGBTexture, Is.True);
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
        }

        [Test]
        public void RewardCandidateSlotPrefab_MatchesCardViewVisualContract()
        {
            GameObject cardPrefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            GameObject rewardPrefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(RewardSlotPrefabPath);
            Assert.That(cardPrefab, Is.Not.Null);
            Assert.That(rewardPrefab, Is.Not.Null);
            Assert.That(
                PrefabUtility.GetCorrespondingObjectFromSource(rewardPrefab),
                Is.SameAs(cardPrefab));

            Assert.That(rewardPrefab.GetComponent<CardView>(), Is.Not.Null);
            Assert.That(rewardPrefab.GetComponent<CardView>().enabled, Is.False);
            RewardSlotView rewardView = rewardPrefab.GetComponent<RewardSlotView>();
            Assert.That(rewardView, Is.Not.Null);

            Assert.That(
                rewardPrefab.GetComponent<RectTransform>().sizeDelta,
                Is.EqualTo(cardPrefab.GetComponent<RectTransform>().sizeDelta));
            Assert.That(
                rewardPrefab.GetComponent<Image>().sprite,
                Is.SameAs(cardPrefab.GetComponent<Image>().sprite));
            Assert.That(
                rewardPrefab.GetComponent<Image>().type,
                Is.EqualTo(cardPrefab.GetComponent<Image>().type));
            Assert.That(
                rewardPrefab.GetComponent<Button>().targetGraphic,
                Is.SameAs(rewardPrefab.GetComponent<Image>()));

            string[] visualPaths =
            {
                "Artwork",
                "Name",
                "CostBadge",
                "CostBadge/Cost",
                "DescriptionPanel",
                "DescriptionPanel/Description"
            };
            foreach (string path in visualPaths)
            {
                RectTransform expected = cardPrefab.transform.Find(path)
                    as RectTransform;
                RectTransform actual = rewardPrefab.transform.Find(path)
                    as RectTransform;
                Assert.That(expected, Is.Not.Null, path);
                Assert.That(actual, Is.Not.Null, path);
                Assert.That(actual.anchoredPosition, Is.EqualTo(expected.anchoredPosition), path);
                Assert.That(actual.sizeDelta, Is.EqualTo(expected.sizeDelta), path);
            }

            Assert.That(
                rewardPrefab.transform.Find("CostBadge").GetComponent<Image>().sprite,
                Is.SameAs(cardPrefab.transform.Find("CostBadge").GetComponent<Image>().sprite));
            Assert.That(
                rewardPrefab.transform.Find("DescriptionPanel").GetComponent<Image>().sprite,
                Is.SameAs(cardPrefab.transform.Find("DescriptionPanel").GetComponent<Image>().sprite));
            Assert.That(
                rewardPrefab.transform.Find("DescriptionPanel").GetComponent<Image>().type,
                Is.EqualTo(cardPrefab.transform.Find("DescriptionPanel").GetComponent<Image>().type));
            Assert.That(
                rewardPrefab.transform.Find("Artwork").GetComponent<Image>().preserveAspect,
                Is.EqualTo(cardPrefab.transform.Find("Artwork").GetComponent<Image>().preserveAspect));
            AssertTmpStyleMatches(cardPrefab, rewardPrefab, "CostBadge/Cost");
            AssertTmpStyleMatches(cardPrefab, rewardPrefab, "Name");
            AssertTmpStyleMatches(
                cardPrefab,
                rewardPrefab,
                "DescriptionPanel/Description");

            var serializedRewardView = new SerializedObject(rewardView);
            AssertAssigned(serializedRewardView, "_selectButton");
            AssertAssigned(serializedRewardView, "_artworkImage");
            AssertAssigned(serializedRewardView, "_costTmpText");
            AssertAssigned(serializedRewardView, "_nameTmpText");
            AssertAssigned(serializedRewardView, "_descriptionTmpText");
            AssertAssigned(serializedRewardView, "_costBadgeRoot");
            Assert.That(rewardPrefab.transform.Find("Unavailable").gameObject.activeSelf, Is.False);
            Assert.That(
                rewardPrefab.transform.Find("CombatPreviewStatusIcon").gameObject.activeSelf,
                Is.False);
            Assert.That(rewardPrefab.GetComponent<UiButtonFeedback>(), Is.Not.Null);
            Button rewardButton = rewardPrefab.GetComponent<Button>();
            Assert.That(rewardButton.transition, Is.EqualTo(Selectable.Transition.ColorTint));
            ColorBlock rewardColors = rewardButton.colors;
            Assert.That(
                rewardColors.highlightedColor.grayscale,
                Is.GreaterThan(rewardColors.normalColor.grayscale));
            Assert.That(
                rewardColors.pressedColor.grayscale,
                Is.LessThan(rewardColors.normalColor.grayscale));
        }

        [Test]
        public void GeneratedRemovalCardPrefab_HasBorderOnlyFocusFrame()
        {
            GameObject prefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(RemovalCardPrefabPath);
            Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.GetComponent<CardView>().enabled, Is.False);
            Assert.That(prefab.GetComponent<CardRemovalEntryView>(), Is.Not.Null);
            Assert.That(
                prefab.GetComponent<Button>().transition,
                Is.EqualTo(Selectable.Transition.None));

            Transform focusFrame = prefab.transform.Find("RemovalFocusFrame");
            Assert.That(focusFrame, Is.Not.Null);
            Assert.That(focusFrame.GetComponent<Graphic>(), Is.Null);
            Assert.That(focusFrame.GetComponent<Outline>(), Is.Null);

            foreach (string edgeName in new[] { "Top", "Bottom", "Left", "Right" })
            {
                Transform edge = focusFrame.Find(edgeName);
                Assert.That(edge, Is.Not.Null, edgeName);
                Image edgeImage = edge.GetComponent<Image>();
                Assert.That(edgeImage, Is.Not.Null, edgeName);
                Assert.That(edgeImage.raycastTarget, Is.False, edgeName);
                Assert.That(edgeImage.color.a, Is.GreaterThanOrEqualTo(0.9f), edgeName);
                RectTransform edgeRect = (RectTransform)edge;
                if (edgeName == "Top" || edgeName == "Bottom")
                {
                    Assert.That(edgeRect.rect.height, Is.LessThanOrEqualTo(6f), edgeName);
                }
                else
                {
                    Assert.That(edgeRect.rect.width, Is.LessThanOrEqualTo(6f), edgeName);
                }
            }
        }

        [Test]
        public void GeneratedRemovalOverlay_KeepsTitleAboveScrollableCards()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                RemovalOverlayPrefabPath);
            Assert.That(prefab, Is.Not.Null);

            RectTransform title = prefab.transform
                .Find("SelectionPanel/Title") as RectTransform;
            RectTransform scrollView = prefab.transform
                .Find("SelectionPanel/CardRemovalScrollView") as RectTransform;
            Assert.That(title, Is.Not.Null);
            Assert.That(scrollView, Is.Not.Null);
            Assert.That(title.anchorMin, Is.EqualTo(new Vector2(0.5f, 1f)));
            Assert.That(title.anchorMax, Is.EqualTo(new Vector2(0.5f, 1f)));
            Assert.That(title.pivot, Is.EqualTo(new Vector2(0.5f, 1f)));
            Assert.That(scrollView.anchorMax.y, Is.LessThanOrEqualTo(0.86f));
        }

        [Test]
        public void GeneratedRemovalOverlay_UsesThemedButtonsAndTranslucentSelection()
        {
            GameObject prefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(RemovalOverlayPrefabPath);
            Sprite expectedSprite =
                AssetDatabase.LoadAssetAtPath<Sprite>(RemovalButtonSpritePath);
            Assert.That(prefab, Is.Not.Null);
            Assert.That(expectedSprite, Is.Not.Null);

            var importer = AssetImporter.GetAtPath(RemovalButtonSpritePath)
                as TextureImporter;
            Assert.That(importer, Is.Not.Null);
            Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single));
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Bilinear));
            Assert.That(importer.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
            Assert.That(importer.mipmapEnabled, Is.False);
            Assert.That(importer.alphaIsTransparency, Is.True);
            Assert.That(importer.spriteBorder, Is.EqualTo(new Vector4(32f, 20f, 32f, 20f)));

            string[] buttonPaths =
            {
                "SelectionPanel/SelectionCancelButton",
                "ConfirmationPanel/ConfirmRemovalButton",
                "ConfirmationPanel/ConfirmationCancelButton"
            };
            for (int index = 0; index < buttonPaths.Length; index++)
            {
                Transform buttonTransform = prefab.transform.Find(buttonPaths[index]);
                Assert.That(buttonTransform, Is.Not.Null, buttonPaths[index]);
                Image image = buttonTransform.GetComponent<Image>();
                Button button = buttonTransform.GetComponent<Button>();
                Assert.That(image, Is.Not.Null, buttonPaths[index]);
                Assert.That(button, Is.Not.Null, buttonPaths[index]);
                Assert.That(image.sprite, Is.SameAs(expectedSprite), buttonPaths[index]);
                Assert.That(image.type, Is.EqualTo(Image.Type.Sliced), buttonPaths[index]);
                Assert.That(image.color, Is.EqualTo(Color.white), buttonPaths[index]);
                Assert.That(button.targetGraphic, Is.SameAs(image), buttonPaths[index]);
                Assert.That(
                    button.transition,
                    Is.EqualTo(Selectable.Transition.ColorTint),
                    buttonPaths[index]);
                Assert.That(
                    button.colors.disabledColor,
                    Is.Not.EqualTo(button.colors.normalColor),
                    buttonPaths[index]);
            }

            Image selectionBlocker = prefab.transform
                .Find("SelectionPanel")
                .GetComponent<Image>();
            Image scrollBackground = prefab.transform
                .Find("SelectionPanel/CardRemovalScrollView")
                .GetComponent<Image>();
            Image confirmationBlocker = prefab.transform
                .Find("ConfirmationPanel")
                .GetComponent<Image>();
            Assert.That(selectionBlocker.color.a, Is.EqualTo(0.40f).Within(0.001f));
            Assert.That(scrollBackground.color.a, Is.EqualTo(0.65f).Within(0.001f));
            Assert.That(selectionBlocker.raycastTarget, Is.True);
            Assert.That(scrollBackground.raycastTarget, Is.True);
            Assert.That(confirmationBlocker.color.a, Is.EqualTo(0.96f).Within(0.001f));
            Assert.That(confirmationBlocker.raycastTarget, Is.True);
        }

        [Test]
        public void GeneratedCardDemoFont_PersistsAllProductionCardGlyphs()
        {
            UnityEngine.Object fontAsset =
                AssetDatabase.LoadMainAssetAtPath(DemoFontPath);
            Assert.That(fontAsset, Is.Not.Null);
            Type fontAssetType = fontAsset.GetType();
            Assert.That(fontAssetType.FullName, Is.EqualTo("TMPro.TMP_FontAsset"));

            object sourceFontFile = fontAssetType
                .GetProperty("sourceFontFile")
                ?.GetValue(fontAsset);
            Assert.That(
                sourceFontFile,
                Is.SameAs(AssetDatabase.LoadAssetAtPath<Font>(DemoSourceFontPath)));
            Assert.That(
                fontAssetType.GetProperty("atlasPopulationMode")
                    ?.GetValue(fontAsset)
                    ?.ToString(),
                Is.EqualTo("Dynamic"));
            Assert.That(
                fontAssetType.GetProperty("isMultiAtlasTexturesEnabled")
                    ?.GetValue(fontAsset),
                Is.EqualTo(true));

            var serializedFont = new SerializedObject(fontAsset);
            SerializedProperty clearDynamicDataOnBuild =
                serializedFont.FindProperty("m_ClearDynamicDataOnBuild");
            Assert.That(clearDynamicDataOnBuild, Is.Not.Null);
            Assert.That(clearDynamicDataOnBuild.boolValue, Is.False);

            StatusEffectPresentationCatalog statusCatalog =
                AssetDatabase.LoadAssetAtPath<StatusEffectPresentationCatalog>(
                    "Assets/ScriptableObjects/UI/CardMode/StatusEffectPresentationCatalog.asset");
            Assert.That(statusCatalog, Is.Not.Null);

            var descriptionGenerator =
                new CardEffectDescriptionGenerator(statusCatalog);
            var requiredText = new StringBuilder();
            string[] cardPaths = AssetDatabase.FindAssets(
                    "t:CardData",
                    new[] { "Assets/ScriptableObjects/Cards" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
            for (int index = 0; index < cardPaths.Length; index++)
            {
                CardData card =
                    AssetDatabase.LoadAssetAtPath<CardData>(cardPaths[index]);
                Assert.That(card, Is.Not.Null, cardPaths[index]);
                requiredText.Append(card.DisplayName);
                requiredText.Append(card.Description);
                if (card.IsPlayable)
                {
                    bool generated = descriptionGenerator.TryGenerate(
                        card,
                        out string generatedDescription,
                        out string error);
                    Assert.That(generated, Is.True, $"{card.Id}: {error}");
                    requiredText.Append(generatedDescription);
                }
            }

            for (int index = 0; index < RequiredCardUiTexts.Length; index++)
            {
                requiredText.Append(RequiredCardUiTexts[index]);
            }

            var hasCharacters = fontAssetType.GetMethod(
                "HasCharacters",
                new[]
                {
                    typeof(string),
                    typeof(uint[]).MakeByRefType(),
                    typeof(bool),
                    typeof(bool)
                });
            Assert.That(hasCharacters, Is.Not.Null);
            object[] arguments =
            {
                requiredText.ToString(),
                null,
                false,
                false
            };
            bool hasAllCharacters = (bool)hasCharacters.Invoke(fontAsset, arguments);
            uint[] missingCharacters = (uint[])arguments[1];
            Assert.That(
                hasAllCharacters,
                Is.True,
                "Missing glyphs: " + (missingCharacters == null
                    ? string.Empty
                    : string.Join(", ", missingCharacters)));
        }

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
                AssertBlockHudLayout(hud);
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
                CardRuntimeDemoController controller =
                    FindComponentInScene<CardRuntimeDemoController>(scene);
                Assert.That(controller, Is.Not.Null);
                AssertAssigned(
                    new SerializedObject(controller),
                    "shieldBreakPreviewButton");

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
                "Assets/Art/UI/CardMode/Icons/icon_intent_defense.png",
                "Assets/Art/UI/CardMode/Icons/icon_intent_prepare.png",
                "Assets/Art/UI/CardMode/Icons/icon_intent_slow.png",
                "Assets/Art/UI/CardMode/Icons/icon_intent_burn.png",
                "Assets/Art/UI/CardMode/Icons/icon_block_shield.png",
                "Assets/Art/UI/CardMode/Icons/icon_block_shield_broken.png",
                "Assets/Art/UI/CardMode/Common/icon_missing_asset.png",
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
            Assert.That(
                AssetDatabase.LoadAssetAtPath<Texture2D>(
                    "Assets/Art/UI/CardMode/Source/card_mode_combat_hud_sprite_sheet.png"),
                Is.Not.Null);
            string[] alphaSprites =
            {
                "Assets/Art/UI/CardMode/Icons/icon_intent_attack.png",
                "Assets/Art/UI/CardMode/Icons/icon_intent_defense.png",
                "Assets/Art/UI/CardMode/Icons/icon_block_shield.png",
                "Assets/Art/UI/CardMode/Icons/icon_block_shield_broken.png"
            };
            for (int index = 0; index < alphaSprites.Length; index++)
            {
                AssertTransparentCorners(alphaSprites[index]);
            }

            StatusEffectPresentationCatalog statusCatalog =
                AssetDatabase.LoadAssetAtPath<StatusEffectPresentationCatalog>(
                    "Assets/ScriptableObjects/UI/CardMode/StatusEffectPresentationCatalog.asset");
            Assert.That(statusCatalog, Is.Not.Null);
            Assert.That(statusCatalog.TryValidate(out string catalogError), Is.True, catalogError);
            IntentPresentationCatalog intentCatalog =
                AssetDatabase.LoadAssetAtPath<IntentPresentationCatalog>(
                    "Assets/ScriptableObjects/UI/CardMode/IntentPresentationCatalog.asset");
            Assert.That(intentCatalog, Is.Not.Null);
            foreach (IntentPresentationKey key in new[]
                     {
                         IntentPresentationKey.Attack,
                         IntentPresentationKey.Defense,
                         IntentPresentationKey.Prepare,
                         IntentPresentationKey.Slow,
                         IntentPresentationKey.Burn,
                         IntentPresentationKey.ModeSeal
                     })
            {
                Assert.That(
                    intentCatalog.TryResolve(key, out _, out Sprite icon),
                    Is.True,
                    key.ToString());
                Assert.That(icon, Is.Not.Null, key.ToString());
            }

            CardModeVisualStyle visualStyle =
                AssetDatabase.LoadAssetAtPath<CardModeVisualStyle>(
                    "Assets/ScriptableObjects/UI/CardMode/CardModeVisualStyle.asset");
            Assert.That(visualStyle, Is.Not.Null);
            Assert.That(visualStyle.BlockShieldSprite, Is.Not.Null);
            Assert.That(visualStyle.BrokenBlockShieldSprite, Is.Not.Null);
            Assert.That(visualStyle.BlockBreakSeconds, Is.EqualTo(0.18f).Within(0.0001f));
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
                "card.basic_attack.sniper",
                "card.basic_attack.rifle",
                "card.basic_attack.flamethrower",
                "card.basic_attack.shotgun",
                "card.basic_attack.grenade_launcher",
                "card.basic_attack.handgun",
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

                BlockHudPresenter[] blockPresenters =
                    hud.GetComponentsInChildren<BlockHudPresenter>(true);
                Assert.That(blockPresenters, Has.Length.EqualTo(2));
                for (int index = 0; index < blockPresenters.Length; index++)
                {
                    var blockSerialized =
                        new SerializedObject(blockPresenters[index]);
                    AssertAssigned(blockSerialized, "shieldImage");
                    AssertAssigned(blockSerialized, "visualStyle");
                }
                AssertBlockHudLayout(hud);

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
        [TestCase(
            "boss.warlord",
            "Assets/Art/Sprites/Enemies/boss_warlord_idle_sheet.png",
            "boss_warlord_idle_0")]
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

        private static void AssertTmpStyleMatches(
            GameObject expectedRoot,
            GameObject actualRoot,
            string path)
        {
            Component expected = RequireTmpText(expectedRoot, path);
            Component actual = RequireTmpText(actualRoot, path);
            string[] propertyNames =
            {
                "font",
                "fontSize",
                "alignment",
                "enableWordWrapping",
                "overflowMode",
                "margin",
                "richText"
            };
            foreach (string propertyName in propertyNames)
            {
                var expectedProperty = expected.GetType().GetProperty(propertyName);
                var actualProperty = actual.GetType().GetProperty(propertyName);
                Assert.That(expectedProperty, Is.Not.Null, $"{path}.{propertyName}");
                Assert.That(actualProperty, Is.Not.Null, $"{path}.{propertyName}");
                Assert.That(
                    actualProperty.GetValue(actual),
                    Is.EqualTo(expectedProperty.GetValue(expected)),
                    $"{path}.{propertyName}");
            }
        }

        private static Component RequireTmpText(GameObject root, string path)
        {
            Transform target = root.transform.Find(path);
            Assert.That(target, Is.Not.Null, path);
            Component component = target
                .GetComponents<Component>()
                .FirstOrDefault(candidate =>
                    candidate != null
                    && candidate.GetType().Namespace == "TMPro"
                    && candidate.GetType().GetProperty("font") != null);
            Assert.That(component, Is.Not.Null, path);
            return component;
        }

        private static void AssertActiveButton(Scene scene, string objectName)
        {
            GameObject target = FindGameObjectInScene(scene, objectName);
            Assert.That(target, Is.Not.Null, $"{objectName} is missing.");
            Assert.That(target.activeSelf, Is.True, $"{objectName} is inactive.");
            Assert.That(target.GetComponent<Button>(), Is.Not.Null);
        }

        private static void AssertBlockHudLayout(CardBattleHudPresenter hud)
        {
            BlockHudPresenter[] presenters =
                hud.GetComponentsInChildren<BlockHudPresenter>(true);
            Assert.That(presenters, Has.Length.EqualTo(2));
            for (int index = 0; index < presenters.Length; index++)
            {
                BlockHudPresenter presenter = presenters[index];
                var serialized = new SerializedObject(presenter);
                GameObject shieldRoot = serialized.FindProperty("shieldRoot")
                    .objectReferenceValue as GameObject;
                Component valueText = serialized.FindProperty("valueText")
                    .objectReferenceValue as Component;
                Assert.That(shieldRoot, Is.Not.Null);
                Assert.That(valueText, Is.Not.Null);
                Assert.That(
                    valueText.GetComponent<RectTransform>().anchoredPosition,
                    Is.EqualTo(new Vector2(0f, -43f)),
                    "Block value must be laid out below the shield sprite.");
                Assert.That(
                    valueText.GetComponent<RectTransform>().sizeDelta,
                    Is.EqualTo(new Vector2(70f, 24f)));
                RectTransform statuses = presenter.transform.Find("Statuses")
                    .GetComponent<RectTransform>();
                Assert.That(statuses, Is.Not.Null);
                Assert.That(statuses.anchoredPosition, Is.EqualTo(new Vector2(0f, -204f)));
                float expectedX = presenter.transform.name.StartsWith("Player")
                    ? 174f
                    : -174f;
                Assert.That(
                    shieldRoot.GetComponent<RectTransform>().anchoredPosition,
                    Is.EqualTo(new Vector2(expectedX, -122f)));
            }
        }

        private static void AssertTransparentCorners(string assetPath)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.That(ImageConversion.LoadImage(texture, File.ReadAllBytes(assetPath)), Is.True);
            try
            {
                Assert.That(texture.GetPixel(0, 0).a, Is.EqualTo(0f));
                Assert.That(texture.GetPixel(texture.width - 1, 0).a, Is.EqualTo(0f));
                Assert.That(texture.GetPixel(0, texture.height - 1).a, Is.EqualTo(0f));
                Assert.That(
                    texture.GetPixel(texture.width - 1, texture.height - 1).a,
                    Is.EqualTo(0f));
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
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
