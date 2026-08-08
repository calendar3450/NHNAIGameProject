using System;
using System.Reflection;
using Game.Battle;
using Game.Cards;
using Game.GameFlow;
using Game.UI;
using Game.UI.Cards;
using Game.UI.Cards.Demo;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Upgrades the integration development scene with the card-mode demo hierarchy.
    /// Scene and prefab YAML are produced only through Unity serialization.
    /// </summary>
    public static class CardModeDemoSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Development/Dev_CardGame.unity";
        private const string CardViewPrefabPath = "Assets/Prefabs/UI/CardView.prefab";
        private const string AssetRoot = "Assets/Art/UI/CardMode";
        private const string CatalogRoot = "Assets/ScriptableObjects/UI/CardMode";
        private const string FontPath = "Assets/Art/Fonts/NanumGothic CardDemo SDF.asset";

        [MenuItem("Game/Setup/5. Build Card Mode Demo UI Scene")]
        public static void Build()
        {
            CardModeDemoAssetBuilder.Build();
            BuildCardViewPrefab();

            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                throw new InvalidOperationException(
                    "Open Dev_CardGame before rebuilding the card-mode demo UI. "
                    + "Dev_Integration is updated only after its conflict gate.");
            }
            GameObject panel = Find(scene, "M3CardBattlePanel");
            if (panel == null)
            {
                throw new InvalidOperationException(
                    "Build the M3 integration scene before the card-mode demo UI.");
            }

            CardBattleHudPresenter hud = panel.GetComponent<CardBattleHudPresenter>();
            if (hud == null)
            {
                throw new InvalidOperationException("M3CardBattlePanel has no HUD presenter.");
            }

            Transform previous = panel.transform.Find("CardModeDemoRoot");
            if (previous != null)
            {
                UnityEngine.Object.DestroyImmediate(previous.gameObject);
            }

            Image panelBackground = panel.GetComponent<Image>();
            if (panelBackground != null)
            {
                panelBackground.color = new Color32(15, 20, 31, 238);
            }

            GameObject demoRoot = Ui("CardModeDemoRoot", panel.transform);
            Stretch(demoRoot.GetComponent<RectTransform>());
            for (int index = panel.transform.childCount - 1; index >= 0; index--)
            {
                Transform child = panel.transform.GetChild(index);
                if (child != demoRoot.transform)
                {
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                }
            }
            BuildDemoHierarchy(panel, demoRoot, hud);
            panel.SetActive(false);

            BattleModeController mode = FindComponent<BattleModeController>(scene);
            CardDuelRunner duel = FindComponent<CardDuelRunner>(scene);
            ActionHudPresenter actionHud = FindComponent<ActionHudPresenter>(scene);
            SetPrivate(mode, "_cardBattleHud", hud);
            SetPrivate(mode, "_cardModePanel", panel);
            SetPrivate(mode, "_actionHud", actionHud);
            SetPrivate(duel, "_hud", hud);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[CardModeDemoSceneBuilder] Dev_CardGame card-mode demo UI is ready.");
        }

        /// <summary>
        /// Builds the shared modern card HUD under an arbitrary development panel.
        /// The caller owns scene saving and any scene-specific controllers.
        /// </summary>
        public static CardBattleHudPresenter BuildSharedDemoHierarchy(
            GameObject panel)
        {
            if (panel == null)
            {
                throw new ArgumentNullException(nameof(panel));
            }

            CardBattleHudPresenter hud =
                panel.GetComponent<CardBattleHudPresenter>()
                ?? panel.AddComponent<CardBattleHudPresenter>();
            for (int index = panel.transform.childCount - 1; index >= 0; index--)
            {
                UnityEngine.Object.DestroyImmediate(
                    panel.transform.GetChild(index).gameObject);
            }

            Image panelBackground = panel.GetComponent<Image>()
                ?? panel.AddComponent<Image>();
            panelBackground.color = new Color32(15, 20, 31, 238);

            GameObject demoRoot = Ui("CardModeDemoRoot", panel.transform);
            Stretch(demoRoot.GetComponent<RectTransform>());
            BuildDemoHierarchy(panel, demoRoot, hud);
            return hud;
        }

        /// <summary>
        /// Returns the shared modern card prefab without replacing an existing asset.
        /// The full card demo builder remains the authority that creates or upgrades it.
        /// </summary>
        public static GameObject RequireSharedCardViewPrefab()
        {
            GameObject prefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(CardViewPrefabPath);
            CardView view = prefab == null ? null : prefab.GetComponent<CardView>();
            if (view == null)
            {
                throw new InvalidOperationException(
                    "Build the shared card-mode demo assets before Dev_CoreCard. "
                    + "Core005 never replaces CardView.prefab.");
            }

            var serialized = new SerializedObject(view);
            string[] required =
            {
                "playButton",
                "artworkImage",
                "demoCostText",
                "demoNameText",
                "demoDescriptionText",
                "statusCatalog"
            };
            for (int index = 0; index < required.Length; index++)
            {
                SerializedProperty property = serialized.FindProperty(required[index]);
                if (property == null || property.objectReferenceValue == null)
                {
                    throw new InvalidOperationException(
                        "CardView.prefab is not the shared modern card prefab. "
                        + "Rebuild the card-mode demo assets first.");
                }
            }

            return prefab;
        }

        private static void BuildDemoHierarchy(
            GameObject legacyPanel,
            GameObject root,
            CardBattleHudPresenter hud)
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            StatusEffectPresentationCatalog statusCatalog =
                AssetDatabase.LoadAssetAtPath<StatusEffectPresentationCatalog>(
                    CatalogRoot + "/StatusEffectPresentationCatalog.asset");
            IntentPresentationCatalog intentCatalog =
                AssetDatabase.LoadAssetAtPath<IntentPresentationCatalog>(
                    CatalogRoot + "/IntentPresentationCatalog.asset");
            EnemyCardViewCatalog enemyCatalog =
                AssetDatabase.LoadAssetAtPath<EnemyCardViewCatalog>(
                    CatalogRoot + "/EnemyCardViewCatalog.asset");
            CardModeVisualStyle visualStyle =
                AssetDatabase.LoadAssetAtPath<CardModeVisualStyle>(
                    CatalogRoot + "/CardModeVisualStyle.asset");

            Image vignette = root.AddComponent<Image>();
            vignette.color = new Color32(10, 14, 23, 118);
            vignette.raycastTarget = false;

            TooltipPresenter tooltip = BuildTooltip(root.transform, font);
            CombatantBundle player = BuildCombatant(
                root.transform,
                "Player",
                new Vector2(-570f, 170f),
                font,
                statusCatalog,
                tooltip,
                visualStyle);
            CombatantBundle enemy = BuildCombatant(
                root.transform,
                "Enemy",
                new Vector2(570f, 170f),
                font,
                statusCatalog,
                tooltip,
                visualStyle);

            EnemyIntentHudPresenter intentHud =
                BuildIntent(
                    root.transform,
                    font,
                    intentCatalog,
                    tooltip,
                    visualStyle);
            CardEnemyTurnPresentationCoordinator coordinator =
                root.AddComponent<CardEnemyTurnPresentationCoordinator>();
            var coordinatorSerialized = new SerializedObject(coordinator);
            Set(coordinatorSerialized, "visualStyle", visualStyle);
            coordinatorSerialized.ApplyModifiedPropertiesWithoutUndo();
            BuildActionPopup(root.transform, font, coordinator);

            CardHandPresenter hand = BuildHand(root.transform, font);
            Text currentTurn = LegacyText(
                root.transform,
                "CurrentTurn",
                "현재 턴 1",
                23);
            currentTurn.rectTransform.anchorMin = new Vector2(0f, 1f);
            currentTurn.rectTransform.anchorMax = new Vector2(0f, 1f);
            currentTurn.rectTransform.pivot = new Vector2(0f, 1f);
            currentTurn.rectTransform.anchoredPosition = new Vector2(28f, -24f);
            currentTurn.rectTransform.sizeDelta = new Vector2(260f, 42f);
            currentTurn.alignment = TextAnchor.MiddleLeft;
            currentTurn.color = new Color32(230, 184, 74, 255);

            GameObject energyBadge = Ui("EnergyBadge", root.transform);
            RectTransform energyBadgeRect = energyBadge.GetComponent<RectTransform>();
            energyBadgeRect.anchorMin = new Vector2(0.5f, 1f);
            energyBadgeRect.anchorMax = new Vector2(0.5f, 1f);
            energyBadgeRect.pivot = new Vector2(0.5f, 1f);
            energyBadgeRect.anchoredPosition = new Vector2(0f, -18f);
            energyBadgeRect.sizeDelta = new Vector2(64f, 64f);
            Image energyIcon = energyBadge.AddComponent<Image>();
            energyIcon.sprite = Sprite("Icons/icon_energy.png");
            energyIcon.preserveAspect = true;
            Button energyFocusTarget = energyBadge.AddComponent<Button>();
            energyFocusTarget.targetGraphic = energyIcon;
            energyFocusTarget.transition = Selectable.Transition.None;
            Text energy = LegacyText(energyBadge.transform, "Energy", "0", 23);
            Stretch(energy.rectTransform);
            energy.alignment = TextAnchor.MiddleCenter;
            energy.color = Color.white;
            Outline energyOutline = energy.gameObject.AddComponent<Outline>();
            energyOutline.effectColor = new Color32(20, 24, 34, 230);
            energyOutline.effectDistance = new Vector2(1f, -1f);
            Button endTurn = BuildButton(
                root.transform, "EndTurnButton", "턴 종료",
                new Vector2(650f, -420f), new Vector2(190f, 76f), font);
            Text endTurnStatus = LegacyText(
                root.transform,
                "EndTurnStatus",
                string.Empty,
                16);
            Place(
                endTurnStatus.rectTransform,
                new Vector2(650f, -480f),
                new Vector2(360f, 42f));
            endTurnStatus.alignment = TextAnchor.MiddleCenter;
            endTurnStatus.color = new Color32(255, 196, 92, 255);
            Button actionMode = BuildButton(
                root.transform, "ActionModeButton", "액션 모드",
                new Vector2(650f, -330f), new Vector2(190f, 66f), font);
            Selectable actionModeTooltipTarget = BuildTooltipFocusTarget(actionMode);
            TMP_Text actionModeRequirement = Tmp(
                root.transform,
                "ActionModeRequirement",
                string.Empty,
                15,
                font);
            Place(
                actionModeRequirement.rectTransform,
                new Vector2(650f, -278f),
                new Vector2(340f, 34f));
            Button complete = BuildButton(
                root.transform, "CompleteEnemyTurnButton", string.Empty,
                Vector2.zero, new Vector2(1f, 1f), font);
            complete.gameObject.SetActive(false);

            CardPileModalPresenter modal = BuildPileModal(root.transform, font);
            CardPilePresenter drawPile = BuildPile(
                root.transform, "DrawPile", new Vector2(-815f, -405f),
                CardPileKind.Draw, Sprite("Common/ui_card_back.png"), modal, font);
            CardPilePresenter discardPile = BuildPile(
                root.transform, "DiscardPile", new Vector2(815f, -405f),
                CardPileKind.Discard, Sprite("Common/ui_card_back.png"), modal, font);

            DebugFields debug = BuildDebugRoot(root.transform);
            CardDebugHudTogglePresenter debugToggle =
                root.AddComponent<CardDebugHudTogglePresenter>();
            debugToggle.Initialize(debug.Root, false);

            var serialized = new SerializedObject(hud);
            Set(serialized, "enemyTurnCoordinator", coordinator);
            Set(serialized, "handPresenter", hand);
            Set(serialized, "energyText", energy);
            Set(serialized, "pileText", debug.Piles);
            Set(serialized, "phaseText", debug.Phase);
            Set(serialized, "completedTurnsText", currentTurn);
            Set(serialized, "intentText", debug.Intent);
            Set(serialized, "resultText", debug.Result);
            Set(serialized, "endTurnButton", endTurn);
            Set(serialized, "endTurnStatusText", endTurnStatus);
            Set(serialized, "cardTooltip", tooltip);
            Set(serialized, "completeEnemyTurnButton", complete);
            Set(serialized, "actionModeButton", actionMode);
            Set(serialized, "actionModeTooltipTarget", actionModeTooltipTarget);
            Set(serialized, "actionModeRequirementText", actionModeRequirement);
            Set(serialized, "playerHealthText", debug.PlayerHealth);
            Set(serialized, "playerHealthBar", debug.PlayerHealthBar);
            Set(serialized, "blockText", debug.Block);
            Set(serialized, "enemyHealthText", debug.EnemyHealth);
            Set(serialized, "enemyHealthBar", debug.EnemyHealthBar);
            serialized.FindProperty("requireCombatantHud").boolValue = true;
            Set(serialized, "playerPortrait",
                FirstSprite("Assets/Art/Sprites/Soldier/soldier_idle_side_sheet.png"));
            Set(serialized, "enemyViewCatalog", enemyCatalog);
            Set(serialized, "playerCombatantHud", player.Hud);
            Set(serialized, "enemyCombatantHud", enemy.Hud);
            Set(serialized, "enemyIntentHud", intentHud);
            Set(serialized, "playerStatusHud", player.Status);
            Set(serialized, "enemyStatusHud", enemy.Status);
            Set(serialized, "playerHitFeedback", player.Hit);
            Set(serialized, "enemyHitFeedback", enemy.Hit);
            Set(serialized, "drawPilePresenter", drawPile);
            Set(serialized, "discardPilePresenter", discardPile);
            Set(serialized, "pileModalPresenter", modal);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hud);
        }

        private static CombatantBundle BuildCombatant(
            Transform parent,
            string prefix,
            Vector2 position,
            TMP_FontAsset font,
            StatusEffectPresentationCatalog catalog,
            TooltipPresenter tooltip,
            CardModeVisualStyle visualStyle)
        {
            GameObject root = Ui(prefix + "Combatant", parent);
            Place(root.GetComponent<RectTransform>(), position, new Vector2(420f, 430f));
            Image frame = root.AddComponent<Image>();
            frame.sprite = Sprite("Hud/ui_cardmode_combatant_frame.png");
            frame.type = Image.Type.Sliced;
            frame.color = prefix == "Player"
                ? new Color32(80, 129, 166, 255)
                : new Color32(151, 74, 82, 255);

            GameObject portraitRoot = Ui("PortraitRoot", root.transform);
            Place(portraitRoot.GetComponent<RectTransform>(), new Vector2(0f, 45f), new Vector2(275f, 275f));
            Image portrait = portraitRoot.AddComponent<Image>();
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;

            GameObject blockRoot = Ui("Block", root.transform);
            Place(
                blockRoot.GetComponent<RectTransform>(),
                new Vector2(prefix == "Player" ? 174f : -174f, -122f),
                new Vector2(58f, 58f));
            Image blockImage = blockRoot.AddComponent<Image>();
            blockImage.sprite = visualStyle.BlockShieldSprite;
            blockImage.preserveAspect = true;
            blockImage.raycastTarget = false;
            TMP_Text blockText = Tmp(blockRoot.transform, "Value", "0", 21, font);
            Place(blockText.rectTransform, new Vector2(0f, -43f), new Vector2(70f, 24f));
            blockText.alignment = TextAlignmentOptions.Center;
            BlockHudPresenter block = root.AddComponent<BlockHudPresenter>();
            block.Initialize(blockRoot, blockText, blockImage, visualStyle);

            Slider health = Slider(root.transform, new Vector2(0f, -122f));
            TMP_Text healthText = Tmp(root.transform, "HealthText", "- / -", 22, font);
            Place(healthText.rectTransform, new Vector2(0f, -122f), new Vector2(280f, 38f));
            blockRoot.transform.SetAsLastSibling();

            GameObject statusRootObject = Ui("Statuses", root.transform);
            Place(
                statusRootObject.GetComponent<RectTransform>(),
                new Vector2(0f, -204f),
                new Vector2(320f, 52f));
            HorizontalLayoutGroup statusLayout =
                statusRootObject.AddComponent<HorizontalLayoutGroup>();
            statusLayout.spacing = 6f;
            statusLayout.childAlignment = TextAnchor.MiddleCenter;
            statusLayout.childControlWidth = false;
            statusLayout.childControlHeight = false;
            statusLayout.childForceExpandWidth = false;
            statusLayout.childForceExpandHeight = false;

            StatusEffectIconView template =
                BuildStatusTemplate(statusRootObject.transform, font, tooltip);
            CombatantStatusHudPresenter status =
                root.AddComponent<CombatantStatusHudPresenter>();
            status.Initialize(
                statusRootObject.GetComponent<RectTransform>(),
                template,
                catalog,
                tooltip);

            CardModeCombatantHudPresenter hud =
                root.AddComponent<CardModeCombatantHudPresenter>();
            hud.Initialize(portrait, health, healthText, block);

            GameObject feedbackRoot = Ui("HitFeedbackOverlay", root.transform);
            Place(
                feedbackRoot.GetComponent<RectTransform>(),
                new Vector2(0f, 158f),
                new Vector2(300f, 64f));
            Text blockPopup = LegacyText(
                feedbackRoot.transform, "BlockPopup", string.Empty, 26);
            blockPopup.raycastTarget = false;
            Place(
                blockPopup.rectTransform,
                new Vector2(-66f, 0f),
                new Vector2(132f, 52f));
            Text healthPopup = LegacyText(
                feedbackRoot.transform, "HealthPopup", string.Empty, 26);
            healthPopup.raycastTarget = false;
            Place(
                healthPopup.rectTransform,
                new Vector2(66f, 0f),
                new Vector2(132f, 52f));
            feedbackRoot.transform.SetAsLastSibling();
            CombatHitFeedbackPresenter hit =
                root.AddComponent<CombatHitFeedbackPresenter>();
            var hitSerialized = new SerializedObject(hit);
            Set(hitSerialized, "spriteRoot", portraitRoot.GetComponent<RectTransform>());
            Set(hitSerialized, "tintGraphic", portrait);
            Set(hitSerialized, "blockPopup", blockPopup);
            Set(hitSerialized, "healthPopup", healthPopup);
            Set(hitSerialized, "visualStyle", visualStyle);
            hitSerialized.ApplyModifiedPropertiesWithoutUndo();

            return new CombatantBundle(root, hud, status, hit);
        }

        private static EnemyIntentHudPresenter BuildIntent(
            Transform parent,
            TMP_FontAsset font,
            IntentPresentationCatalog catalog,
            TooltipPresenter tooltip,
            CardModeVisualStyle visualStyle)
        {
            GameObject intentRoot = Ui("EnemyIntent", parent);
            Place(intentRoot.GetComponent<RectTransform>(), new Vector2(535f, 445f), new Vector2(250f, 82f));
            Image panel = intentRoot.AddComponent<Image>();
            panel.sprite = Sprite("Common/ui_action_popup_panel.png");
            panel.type = Image.Type.Sliced;
            Image icon = Ui("Icon", intentRoot.transform).AddComponent<Image>();
            Place(icon.rectTransform, new Vector2(-92f, 0f), new Vector2(52f, 52f));
            icon.preserveAspect = true;
            TMP_Text displayName = Tmp(
                intentRoot.transform,
                "ActionName",
                string.Empty,
                20,
                font);
            Place(
                displayName.rectTransform,
                new Vector2(20f, 17f),
                new Vector2(150f, 28f));
            displayName.textWrappingMode = TextWrappingModes.NoWrap;
            displayName.overflowMode = TextOverflowModes.Ellipsis;
            displayName.enableAutoSizing = true;
            displayName.fontSizeMin = 13f;
            displayName.fontSizeMax = 20f;
            TMP_Text value = Tmp(intentRoot.transform, "Value", string.Empty, 23, font);
            Place(value.rectTransform, new Vector2(-28f, -18f), new Vector2(76f, 28f));
            value.textWrappingMode = TextWrappingModes.NoWrap;
            value.overflowMode = TextOverflowModes.Ellipsis;
            value.enableAutoSizing = true;
            value.fontSizeMin = 16f;
            value.fontSizeMax = 23f;
            Image secondaryIcon = Ui("SecondaryIcon", intentRoot.transform)
                .AddComponent<Image>();
            Place(secondaryIcon.rectTransform, new Vector2(42f, 0f), new Vector2(42f, 42f));
            secondaryIcon.preserveAspect = true;
            TMP_Text secondaryValue = Tmp(
                intentRoot.transform,
                "SecondaryValue",
                string.Empty,
                18,
                font);
            Place(
                secondaryValue.rectTransform,
                new Vector2(89f, 0f),
                new Vector2(54f, 58f));
            secondaryValue.textWrappingMode = TextWrappingModes.NoWrap;
            secondaryValue.overflowMode = TextOverflowModes.Ellipsis;
            secondaryValue.enableAutoSizing = true;
            secondaryValue.fontSizeMin = 12f;
            secondaryValue.fontSizeMax = 18f;
            // Host pointer handlers on the intent rectangle itself. A CanvasGroup
            // hides the self-hosted visuals after impact without disabling the
            // Presenter and dropping its next-turn subscriptions.
            EnemyIntentHudPresenter presenter =
                intentRoot.AddComponent<EnemyIntentHudPresenter>();
            presenter.Initialize(
                intentRoot,
                icon,
                value,
                catalog,
                tooltip,
                visualStyle,
                secondaryIcon,
                secondaryValue,
                displayName);
            return presenter;
        }

        private static Selectable BuildTooltipFocusTarget(Button owner)
        {
            GameObject target = Ui("TooltipFocusTarget", owner.transform);
            Stretch(target.GetComponent<RectTransform>());
            Image image = target.AddComponent<Image>();
            image.color = Color.clear;
            Button button = target.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            return button;
        }

        private static EnemyActionPopupPresenter BuildActionPopup(
            Transform parent,
            TMP_FontAsset font,
            CardEnemyTurnPresentationCoordinator coordinator)
        {
            GameObject popup = Ui("EnemyActionPopup", parent);
            Place(popup.GetComponent<RectTransform>(), new Vector2(0f, 285f), new Vector2(340f, 84f));
            Image image = popup.AddComponent<Image>();
            image.sprite = Sprite("Common/ui_action_popup_panel.png");
            image.type = Image.Type.Sliced;
            TMP_Text text = Tmp(popup.transform, "Text", string.Empty, 22, font);
            Stretch(text.rectTransform);
            EnemyActionPopupPresenter presenter =
                parent.gameObject.AddComponent<EnemyActionPopupPresenter>();
            presenter.Initialize(popup, text);
            presenter.Bind(coordinator);
            return presenter;
        }

        private static TooltipPresenter BuildTooltip(Transform parent, TMP_FontAsset font)
        {
            GameObject root = Ui("Tooltip", parent);
            Place(root.GetComponent<RectTransform>(), Vector2.zero, new Vector2(360f, 150f));
            Image image = root.AddComponent<Image>();
            image.sprite = Sprite("Common/ui_tooltip_panel.png");
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            TMP_Text text = Tmp(root.transform, "Text", string.Empty, 18, font);
            text.raycastTarget = false;
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(18f, 14f);
            text.rectTransform.offsetMax = new Vector2(-18f, -14f);
            text.alignment = TextAlignmentOptions.Center;
            TooltipPresenter tooltip = parent.gameObject.AddComponent<TooltipPresenter>();
            tooltip.Initialize(root.GetComponent<RectTransform>(), text);
            return tooltip;
        }

        private static StatusEffectIconView BuildStatusTemplate(
            Transform parent,
            TMP_FontAsset font,
            TooltipPresenter tooltip)
        {
            GameObject root = Ui("StatusTemplate", parent);
            Place(root.GetComponent<RectTransform>(), Vector2.zero, new Vector2(52f, 52f));
            Image icon = root.AddComponent<Image>();
            icon.preserveAspect = true;
            TMP_Text counter = Tmp(root.transform, "Counter", string.Empty, 13, font);
            counter.alignment = TextAlignmentOptions.BottomRight;
            Stretch(counter.rectTransform);
            StatusEffectIconView view = root.AddComponent<StatusEffectIconView>();
            view.Initialize(icon, counter, tooltip);
            root.SetActive(false);
            return view;
        }

        private static CardPilePresenter BuildPile(
            Transform parent,
            string name,
            Vector2 position,
            CardPileKind kind,
            Sprite populated,
            CardPileModalPresenter modal,
            TMP_FontAsset font)
        {
            GameObject root = Ui(name, parent);
            Place(root.GetComponent<RectTransform>(), position, new Vector2(118f, 154f));
            Image image = root.AddComponent<Image>();
            image.sprite = populated;
            image.preserveAspect = true;
            Button button = root.AddComponent<Button>();
            button.targetGraphic = image;
            TMP_Text count = Tmp(root.transform, "Count", "0", 22, font);
            Place(count.rectTransform, new Vector2(38f, -54f), new Vector2(52f, 38f));
            GameObject tooltipRoot = Ui("Tooltip", root.transform);
            Place(tooltipRoot.GetComponent<RectTransform>(), new Vector2(0f, 100f), new Vector2(190f, 50f));
            Image tooltipImage = tooltipRoot.AddComponent<Image>();
            tooltipImage.sprite = Sprite("Common/ui_tooltip_panel.png");
            tooltipImage.type = Image.Type.Sliced;
            tooltipImage.raycastTarget = false;
            TMP_Text tooltipText = Tmp(
                tooltipRoot.transform,
                "Text",
                string.Empty,
                15,
                font);
            Stretch(tooltipText.rectTransform);
            tooltipText.raycastTarget = false;
            CardPilePresenter presenter = root.AddComponent<CardPilePresenter>();
            var serialized = new SerializedObject(presenter);
            serialized.FindProperty("pileKind").enumValueIndex = (int)kind;
            Set(serialized, "openButton", button);
            Set(serialized, "pileImage", image);
            Set(serialized, "countText", count);
            Set(serialized, "tooltipRoot", tooltipRoot);
            Set(serialized, "tooltipText", tooltipText);
            Set(serialized, "populatedSprite", populated);
            Set(serialized, "emptySprite", Sprite("Common/ui_pile_empty.png"));
            serialized.ApplyModifiedPropertiesWithoutUndo();
            tooltipRoot.SetActive(false);
            return presenter;
        }

        private static CardPileModalPresenter BuildPileModal(
            Transform parent,
            TMP_FontAsset font)
        {
            GameObject modal = Ui("PileModal", parent);
            Stretch(modal.GetComponent<RectTransform>());
            Image backdropImage = modal.AddComponent<Image>();
            backdropImage.color = new Color(0f, 0f, 0f, 0.72f);
            Button backdrop = modal.AddComponent<Button>();
            backdrop.targetGraphic = backdropImage;

            GameObject panel = Ui("Panel", modal.transform);
            Place(panel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(760f, 720f));
            Image panelImage = panel.AddComponent<Image>();
            panelImage.sprite = Sprite("Common/ui_modal_panel.png");
            panelImage.type = Image.Type.Sliced;
            TMP_Text title = Tmp(panel.transform, "Title", "카드 더미", 26, font);
            Place(title.rectTransform, new Vector2(0f, 310f), new Vector2(600f, 52f));
            Button close = Ui("Close", panel.transform).AddComponent<Button>();
            Image closeImage = close.gameObject.AddComponent<Image>();
            closeImage.sprite = Sprite("Common/icon_modal_close.png");
            close.targetGraphic = closeImage;
            Place(close.GetComponent<RectTransform>(), new Vector2(325f, 315f), new Vector2(44f, 44f));

            GameObject scrollRoot = Ui("ScrollRect", panel.transform);
            Place(
                scrollRoot.GetComponent<RectTransform>(),
                new Vector2(0f, -25f),
                new Vector2(650f, 590f));
            ScrollRect scrollRect = scrollRoot.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 28f;

            GameObject viewport = Ui("Viewport", scrollRoot.transform);
            RectTransform viewportRect = viewport.GetComponent<RectTransform>();
            Stretch(viewportRect);
            Image viewportImage = viewport.AddComponent<Image>();
            viewportImage.color = new Color(1f, 1f, 1f, 0f);
            viewport.AddComponent<RectMask2D>();

            GameObject content = Ui("Content", viewport.transform);
            RectTransform contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0.5f, 1f);
            contentRect.anchorMax = new Vector2(0.5f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(620f, 0f);
            VerticalLayoutGroup layout = content.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.UpperCenter;
            ContentSizeFitter fitter = content.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject scrollbarRoot = Ui("VerticalScrollbar", scrollRoot.transform);
            RectTransform scrollbarRect = scrollbarRoot.GetComponent<RectTransform>();
            scrollbarRect.anchorMin = new Vector2(1f, 0f);
            scrollbarRect.anchorMax = new Vector2(1f, 1f);
            scrollbarRect.pivot = new Vector2(1f, 0.5f);
            scrollbarRect.offsetMin = new Vector2(-18f, 0f);
            scrollbarRect.offsetMax = Vector2.zero;
            Image scrollbarImage = scrollbarRoot.AddComponent<Image>();
            scrollbarImage.sprite = Sprite("Common/ui_scroll_track.png");
            scrollbarImage.type = Image.Type.Sliced;
            scrollbarImage.color = Color.white;
            Scrollbar scrollbar = scrollbarRoot.AddComponent<Scrollbar>();
            GameObject slidingArea = Ui("SlidingArea", scrollbarRoot.transform);
            Stretch(slidingArea.GetComponent<RectTransform>());
            GameObject handle = Ui("Handle", slidingArea.transform);
            Stretch(handle.GetComponent<RectTransform>());
            Image handleImage = handle.AddComponent<Image>();
            handleImage.sprite = Sprite("Common/ui_scroll_thumb.png");
            handleImage.type = Image.Type.Sliced;
            handleImage.color = Color.white;
            scrollbar.targetGraphic = handleImage;
            scrollbar.handleRect = handle.GetComponent<RectTransform>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;

            TMP_Text emptyState = Tmp(
                viewport.transform,
                "EmptyState",
                "카드 없음",
                22,
                font);
            Stretch(emptyState.rectTransform);
            emptyState.alignment = TextAlignmentOptions.Center;
            emptyState.raycastTarget = false;

            scrollRect.content = contentRect;
            scrollRect.viewport = viewportRect;
            scrollRect.verticalScrollbar = scrollbar;
            scrollRect.verticalScrollbarVisibility =
                ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;

            CardPileModalEntryView template = BuildModalEntry(content.transform, font);
            CardPileModalPresenter presenter =
                parent.gameObject.AddComponent<CardPileModalPresenter>();
            presenter.Initialize(
                modal,
                content.GetComponent<RectTransform>(),
                template,
                close,
                backdrop,
                title,
                scrollRect,
                emptyState.gameObject);
            return presenter;
        }

        private static CardPileModalEntryView BuildModalEntry(
            Transform parent,
            TMP_FontAsset font)
        {
            GameObject root = Ui("EntryTemplate", parent);
            Place(root.GetComponent<RectTransform>(), Vector2.zero, new Vector2(620f, 112f));
            Image panel = root.AddComponent<Image>();
            panel.color = new Color32(40, 50, 68, 255);
            Image artwork = Ui("Artwork", root.transform).AddComponent<Image>();
            Place(artwork.rectTransform, new Vector2(-245f, 0f), new Vector2(128f, 84f));
            artwork.preserveAspect = true;
            TMP_Text name = Tmp(root.transform, "Name", string.Empty, 20, font);
            Place(name.rectTransform, new Vector2(-45f, 18f), new Vector2(260f, 38f));
            TMP_Text cost = Tmp(root.transform, "Cost", string.Empty, 20, font);
            Place(cost.rectTransform, new Vector2(145f, 18f), new Vector2(70f, 38f));
            TMP_Text count = Tmp(root.transform, "Count", string.Empty, 20, font);
            Place(count.rectTransform, new Vector2(230f, 18f), new Vector2(90f, 38f));
            CardPileModalEntryView view = root.AddComponent<CardPileModalEntryView>();
            var serialized = new SerializedObject(view);
            Set(serialized, "artwork", artwork);
            Set(serialized, "cardName", name);
            Set(serialized, "cost", cost);
            Set(serialized, "count", count);
            Set(serialized, "missingArtwork", Sprite("Cards/Artwork/art_card_missing.png"));
            serialized.ApplyModifiedPropertiesWithoutUndo();
            root.SetActive(false);
            return view;
        }

        private static DebugFields BuildDebugRoot(Transform parent)
        {
            GameObject debug = Ui("DebugHudRoot", parent);
            RectTransform rect = debug.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(16f, -16f);
            rect.sizeDelta = new Vector2(620f, 250f);
            Image image = debug.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0.75f);
            Text playerHealth = DebugText(debug.transform, "PlayerHealth", 95f);
            Slider playerBar = Slider(debug.transform, new Vector2(-140f, 62f));
            playerBar.gameObject.name = "PlayerHealthBar";
            Place(playerBar.GetComponent<RectTransform>(), new Vector2(-140f, 62f), new Vector2(260f, 16f));
            Text block = DebugText(debug.transform, "Block", 35f);
            Text enemyHealth = DebugText(debug.transform, "EnemyHealth", 5f);
            Slider enemyBar = Slider(debug.transform, new Vector2(140f, -28f));
            enemyBar.gameObject.name = "EnemyHealthBar";
            Place(enemyBar.GetComponent<RectTransform>(), new Vector2(140f, -28f), new Vector2(260f, 16f));
            Text piles = DebugText(debug.transform, "Piles", -58f);
            Text phase = DebugText(debug.transform, "Phase", -88f);
            Text turns = DebugText(debug.transform, "CompletedTurns", -118f);
            Text intent = DebugText(debug.transform, "Intent", -148f);
            Text result = DebugText(debug.transform, "Result", -178f);
            return new DebugFields(
                debug,
                playerHealth,
                playerBar,
                block,
                enemyHealth,
                enemyBar,
                piles,
                phase,
                turns,
                intent,
                result);
        }

        private static Text DebugText(Transform parent, string name, float y)
        {
            Text text = LegacyText(parent, name, name + ": -", 14);
            Place(text.rectTransform, new Vector2(0f, y), new Vector2(580f, 28f));
            text.alignment = TextAnchor.MiddleLeft;
            return text;
        }

        private static CardHandPresenter BuildHand(
            Transform parent,
            TMP_FontAsset font)
        {
            GameObject container = Ui("CardHand", parent);
            RectTransform rect = container.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 30f);
            rect.sizeDelta = new Vector2(1120f, 440f);
            TMP_Text empty = Tmp(
                container.transform,
                "EmptyHand",
                "손패가 없습니다",
                18,
                font);
            Place(empty.rectTransform, new Vector2(0f, 150f), new Vector2(320f, 42f));
            CardHandPresenter hand = container.AddComponent<CardHandPresenter>();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CardViewPrefabPath);
            var serialized = new SerializedObject(hand);
            Set(serialized, "cardContainer", rect);
            Set(serialized, "cardViewPrefab", prefab);
            Set(serialized, "emptyHandTmpText", empty);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return hand;
        }

        private static Button BuildButton(
            Transform parent,
            string name,
            string label,
            Vector2 position,
            Vector2 size,
            TMP_FontAsset font)
        {
            GameObject root = Ui(name, parent);
            Place(root.GetComponent<RectTransform>(), position, size);
            Image image = root.AddComponent<Image>();
            image.sprite = Sprite("Common/ui_turn_end_button.png");
            image.type = Image.Type.Sliced;
            Button button = root.AddComponent<Button>();
            button.targetGraphic = image;
            TMP_Text text = Tmp(root.transform, "Label", label, 23, font);
            Stretch(text.rectTransform);
            return button;
        }

        private static void BuildCardViewPrefab()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            StatusEffectPresentationCatalog catalog =
                AssetDatabase.LoadAssetAtPath<StatusEffectPresentationCatalog>(
                    CatalogRoot + "/StatusEffectPresentationCatalog.asset");
            GameObject root = Ui("CardView", null);
            Place(root.GetComponent<RectTransform>(), Vector2.zero, new Vector2(224f, 336f));
            Image frame = root.AddComponent<Image>();
            frame.sprite = Sprite("Cards/ui_card_frame_common.png");
            frame.type = Image.Type.Sliced;
            Button button = root.AddComponent<Button>();
            button.targetGraphic = frame;

            TMP_Text name = Tmp(root.transform, "Name", string.Empty, 20, font);
            Place(name.rectTransform, new Vector2(0f, 138f), new Vector2(170f, 38f));
            Image artwork = Ui("Artwork", root.transform).AddComponent<Image>();
            Place(artwork.rectTransform, new Vector2(0f, 45f), new Vector2(194f, 126f));
            artwork.preserveAspect = false;
            Image descriptionPanel = Ui("DescriptionPanel", root.transform).AddComponent<Image>();
            Place(descriptionPanel.rectTransform, new Vector2(0f, -88f), new Vector2(192f, 104f));
            descriptionPanel.sprite = Sprite("Cards/ui_card_description_panel.png");
            descriptionPanel.type = Image.Type.Sliced;
            TMP_Text description = Tmp(descriptionPanel.transform, "Description", string.Empty, 12, font);
            description.spriteAsset =
                AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(
                    "Assets/Art/UI/CardMode/Icons/CardModeInlineStatus.asset");
            Stretch(description.rectTransform);
            description.rectTransform.offsetMin = new Vector2(10f, 8f);
            description.rectTransform.offsetMax = new Vector2(-10f, -8f);
            description.alignment = TextAlignmentOptions.Center;
            description.richText = true;
            description.textWrappingMode = TextWrappingModes.Normal;
            description.overflowMode = TextOverflowModes.Ellipsis;
            Image costBadge = Ui("CostBadge", root.transform).AddComponent<Image>();
            Place(costBadge.rectTransform, new Vector2(-88f, 142f), new Vector2(52f, 52f));
            costBadge.sprite = Sprite("Cards/ui_card_cost_badge.png");
            TMP_Text cost = Tmp(costBadge.transform, "Cost", string.Empty, 22, font);
            Stretch(cost.rectTransform);
            Image unavailable = Ui("Unavailable", root.transform).AddComponent<Image>();
            Stretch(unavailable.rectTransform);
            unavailable.color = new Color(0f, 0f, 0f, 0.56f);
            unavailable.raycastTarget = false;
            Image combatPreviewStatusIcon =
                Ui("CombatPreviewStatusIcon", root.transform).AddComponent<Image>();
            Place(
                combatPreviewStatusIcon.rectTransform,
                new Vector2(86f, 112f),
                new Vector2(34f, 34f));
            combatPreviewStatusIcon.preserveAspect = true;
            combatPreviewStatusIcon.raycastTarget = false;
            combatPreviewStatusIcon.gameObject.SetActive(false);

            CardView view = root.AddComponent<CardView>();
            view.InitializeDemo(button, artwork, cost, name, description, catalog);
            var serialized = new SerializedObject(view);
            Set(serialized, "unavailableOverlay", unavailable);
            Set(serialized, "missingArtwork", Sprite("Cards/Artwork/art_card_missing.png"));
            Set(serialized, "combatPreviewStatusIcon", combatPreviewStatusIcon);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, CardViewPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static Slider Slider(Transform parent, Vector2 position)
        {
            GameObject root = Ui("HealthBar", parent);
            Place(root.GetComponent<RectTransform>(), position, new Vector2(320f, 40f));
            Image background = root.AddComponent<Image>();
            background.sprite = Sprite("Hud/ui_cardmode_health_bg.png");
            background.type = Image.Type.Sliced;
            GameObject fillArea = Ui("FillArea", root.transform);
            Stretch(fillArea.GetComponent<RectTransform>());
            fillArea.GetComponent<RectTransform>().offsetMin = new Vector2(8f, 8f);
            fillArea.GetComponent<RectTransform>().offsetMax = new Vector2(-8f, -8f);
            Image fill = Ui("Fill", fillArea.transform).AddComponent<Image>();
            Stretch(fill.rectTransform);
            fill.sprite = Sprite("Hud/ui_cardmode_health_fill.png");
            fill.type = Image.Type.Sliced;
            Slider slider = root.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.targetGraphic = background;
            slider.interactable = false;
            return slider;
        }

        private static TMP_Text Tmp(
            Transform parent,
            string name,
            string value,
            float size,
            TMP_FontAsset font)
        {
            GameObject root = Ui(name, parent);
            TextMeshProUGUI text = root.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = size;
            text.font = font;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static Text LegacyText(Transform parent, string name, string value, int size)
        {
            GameObject root = Ui(name, parent);
            Text text = root.AddComponent<Text>();
            text.font = KoreanFontUtility.LoadLegacyKoreanFont();
            text.text = value;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static GameObject Ui(string name, Transform parent)
        {
            GameObject result = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            if (parent != null) result.transform.SetParent(parent, false);
            return result;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Sprite Sprite(string relativePath)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(AssetRoot + "/" + relativePath);
        }

        private static Sprite FirstSprite(string path)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int index = 0; index < assets.Length; index++)
                if (assets[index] is Sprite sprite) return sprite;
            return null;
        }

        private static GameObject Find(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child.gameObject;
            return null;
        }

        private static T FindComponent<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T result = root.GetComponentInChildren<T>(true);
                if (result != null) return result;
            }
            return null;
        }

        private static void Set(SerializedObject serialized, string property, UnityEngine.Object value)
        {
            SerializedProperty field = serialized.FindProperty(property);
            if (field == null) throw new MissingFieldException(serialized.targetObject.GetType().Name, property);
            field.objectReferenceValue = value;
        }

        private static void SetPrivate(Component component, string name, object value)
        {
            if (component == null) return;
            FieldInfo field = component.GetType().GetField(
                name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null) throw new MissingFieldException(component.GetType().Name, name);
            field.SetValue(component, value);
            EditorUtility.SetDirty(component);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int split = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, split));
            AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
        }

        private readonly struct CombatantBundle
        {
            public CombatantBundle(
                GameObject root,
                CardModeCombatantHudPresenter hud,
                CombatantStatusHudPresenter status,
                CombatHitFeedbackPresenter hit)
            {
                Root = root;
                Hud = hud;
                Status = status;
                Hit = hit;
            }

            public GameObject Root { get; }
            public CardModeCombatantHudPresenter Hud { get; }
            public CombatantStatusHudPresenter Status { get; }
            public CombatHitFeedbackPresenter Hit { get; }
        }

        private readonly struct DebugFields
        {
            public DebugFields(
                GameObject root,
                Text playerHealth,
                Slider playerHealthBar,
                Text block,
                Text enemyHealth,
                Slider enemyHealthBar,
                Text piles,
                Text phase,
                Text turns,
                Text intent,
                Text result)
            {
                Root = root;
                PlayerHealth = playerHealth;
                PlayerHealthBar = playerHealthBar;
                Block = block;
                EnemyHealth = enemyHealth;
                EnemyHealthBar = enemyHealthBar;
                Piles = piles;
                Phase = phase;
                Turns = turns;
                Intent = intent;
                Result = result;
            }

            public GameObject Root { get; }
            public Text PlayerHealth { get; }
            public Slider PlayerHealthBar { get; }
            public Text Block { get; }
            public Text EnemyHealth { get; }
            public Slider EnemyHealthBar { get; }
            public Text Piles { get; }
            public Text Phase { get; }
            public Text Turns { get; }
            public Text Intent { get; }
            public Text Result { get; }
        }
    }
}
