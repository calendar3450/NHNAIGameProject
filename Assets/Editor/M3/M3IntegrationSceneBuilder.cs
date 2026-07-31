using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Battle;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.GameFlow;
using Game.UI.Cards;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Creates the persistent M3 starter-deck assets and the integration-only
    /// development scene. The source action scene is deliberately reused so the
    /// development composition exercises the same action input, room, enemies,
    /// pools, and HUD as the action loop.
    /// </summary>
    public static class M3IntegrationSceneBuilder
    {
        private const string CardsFolder = "Assets/ScriptableObjects/Cards";
        private const string EffectsFolder = "Assets/ScriptableObjects/CardEffects";
        private const string SourceScenePath = "Assets/Scenes/Development/Dev_ActionEnemy.unity";
        private const string ScenePath = "Assets/Scenes/Development/Dev_Integration.unity";
        private const string CardViewPrefabPath = "Assets/Prefabs/UI/CardView.prefab";
        private const string InputAssetPath = "Assets/Settings/Input/GameControls.inputactions";

        private static readonly CardDefinition[] Definitions =
        {
            new CardDefinition("card.basic_defense", "Basic Defense", "Gain 5 block.", 1,
                CardType.Defense, CardTargetType.Self, CardEffectType.GainBlock,
                CardTargetRule.Self, 5),
            new CardDefinition("card.extra_draw", "Extra Draw", "Draw 2 cards.", 1,
                CardType.Utility, CardTargetType.Self, CardEffectType.Draw,
                CardTargetRule.Self, 2),
            new CardDefinition("card.slow", "Slow", "Weaken enemy attacks and bullets by 25% for 2 turns.", 1,
                CardType.Debuff, CardTargetType.SingleEnemy, CardEffectType.ApplyStatus,
                CardTargetRule.SelectedTarget, 0, StatusEffects.SlowId, 2f)
        };

        // Permanent deck: attack slot 4 / defense 4 / draw 2 / slow 2.
        private static readonly string[] StarterDeckCardIds =
        {
            BasicAttackCardCatalog.SlotCardId,
            BasicAttackCardCatalog.SlotCardId,
            BasicAttackCardCatalog.SlotCardId,
            BasicAttackCardCatalog.SlotCardId,
            "card.basic_defense",
            "card.basic_defense",
            "card.basic_defense",
            "card.basic_defense",
            "card.extra_draw",
            "card.extra_draw",
            "card.slow",
            "card.slow"
        };

        [MenuItem("Game/Setup/3. Create M3 Integration Content and Dev Scene")]
        public static void CreateContentAndScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            EnsureCardAssets();
            EnsureActionSourceScene();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CardViewPrefabPath) == null)
            {
                throw new InvalidOperationException(
                    "The CardView prefab is required before creating Dev_Integration. "
                    + "Run Tools/NHNAI/CARD-008/Create Card UI Dev Scene first.");
            }

            Scene scene = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Single);
            BuildIntegrationScene(scene);
            // The source scene may have been regenerated from collision-only geometry.
            // Applying the complete visual pass here makes the integration output
            // independent from the source scene's previous presentation state.
            DevelopmentSceneVisualSetup.ApplyToActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath, saveAsCopy: false))
            {
                throw new InvalidOperationException("Could not save " + ScenePath + ".");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ValidateGeneratedAssetsAndScene();
            Debug.Log("[M3IntegrationSceneBuilder] Created persistent card assets and " + ScenePath + ".");
        }

        /// <summary>
        /// Materializes the checked-in development composition when Unity first
        /// compiles this tranche. It only runs while the target scene is absent,
        /// so it never rewrites a developer's edited integration scene or affects
        /// Game.unity.
        /// </summary>
        [InitializeOnLoadMethod]
        private static void ScheduleMissingSceneCreation()
        {
            EditorApplication.delayCall += CreateMissingSceneAfterCompilation;
        }

        private static void CreateMissingSceneAfterCompilation()
        {
            if (Application.isPlaying
                || EditorApplication.isPlayingOrWillChangePlaymode
                || AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                return;
            }

            try
            {
                CreateContentAndScene();
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    "[M3IntegrationSceneBuilder] Automatic Dev_Integration creation failed. "
                    + "Use Game/Setup/3. Create M3 Integration Content and Dev Scene after resolving the Console error.\n"
                    + exception);
            }
        }

        public static IReadOnlyList<CardData> LoadStarterDeck()
        {
            var cards = new List<CardData>(StarterDeckCardIds.Length);
            for (int index = 0; index < StarterDeckCardIds.Length; index++)
            {
                string cardId = StarterDeckCardIds[index];
                CardData card = AssetDatabase.LoadAssetAtPath<CardData>(CardPath(cardId));
                if (card == null)
                {
                    throw new InvalidOperationException("Missing card asset: " + cardId + ".");
                }

                cards.Add(card);
            }

            return cards;
        }

        private static void EnsureCardAssets()
        {
            for (int index = 0; index < Definitions.Length; index++)
            {
                CardDefinition definition = Definitions[index];
                WeaponBasicAttackContentBuilder.EnsureSharedPersistentCard(
                    definition.Id,
                    definition.DisplayName,
                    definition.Description,
                    definition.CardType,
                    definition.TargetType,
                    definition.EffectType,
                    definition.TargetRule,
                    definition.Value,
                    definition.StatusEffectId,
                    definition.Duration);
            }

            WeaponBasicAttackContentBuilder.EnsureContent();
            AssetDatabase.SaveAssets();
        }

        private static void EnsureActionSourceScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SourceScenePath) != null)
            {
                return;
            }

            DevActionEnemySceneSetup.CreateDataAssets();
            DevActionEnemySceneSetup.CreateDevScene();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SourceScenePath) == null)
            {
                throw new InvalidOperationException("Failed to create the action-scene source.");
            }
        }

        private static void BuildIntegrationScene(Scene scene)
        {
            BattleModeController modeController = FindComponent<BattleModeController>(scene);
            if (modeController == null)
            {
                throw new InvalidOperationException("Dev_ActionEnemy has no BattleModeController.");
            }

            GameObject canvasObject = FindGameObject(scene, "ActionHUD");
            if (canvasObject == null || canvasObject.GetComponent<Canvas>() == null)
            {
                throw new InvalidOperationException("Dev_ActionEnemy has no ActionHUD canvas.");
            }

            ConfigureHudCanvasScaler(canvasObject);
            EnsureEventSystem(scene);
            GameObject panel = FindGameObject(scene, "M3CardBattlePanel");
            if (panel != null && !HasRequiredCombatantHudReferences(panel))
            {
                UnityEngine.Object.DestroyImmediate(panel);
                panel = null;
            }

            if (panel == null)
            {
                panel = CreateCardBattlePanel(canvasObject.transform);
            }

            panel.SetActive(false);
            CardBattleHudPresenter cardHud = panel.GetComponent<CardBattleHudPresenter>();
            if (cardHud == null)
            {
                throw new InvalidOperationException("M3 card panel is missing CardBattleHudPresenter.");
            }

            CardData[] starterDeck = LoadStarterDeckArray();
            BasicAttackCardCatalog catalog =
                WeaponBasicAttackContentBuilder.EnsureContent();
            SetPrivateField(modeController, "_starterDeck", starterDeck);
            SetPrivateField(modeController, "_basicAttackCardCatalog", catalog);
            SetPrivateField(modeController, "_cardBattleHud", cardHud);
            SetPrivateField(modeController, "_cardModePanel", panel);
            SetPrivateField(modeController, "_actionSecondsBeforeCardMode", 20f);

            CardDuelRunner cardDuel = FindComponent<CardDuelRunner>(scene);
            if (cardDuel != null)
            {
                SetPrivateField(cardDuel, "_hud", cardHud);
                SetPrivateField(cardDuel, "_deckComposition", starterDeck);
            }

            GameObject oldPanel = FindGameObject(scene, "CardModePanel");
            if (oldPanel != null && oldPanel != panel)
            {
                oldPanel.name = "LegacyCardModePanel";
                oldPanel.SetActive(false);
            }
        }

        private static CardData[] LoadStarterDeckArray()
        {
            IReadOnlyList<CardData> cards = LoadStarterDeck();
            var result = new CardData[cards.Count];
            for (int index = 0; index < cards.Count; index++)
            {
                result[index] = cards[index];
            }

            return result;
        }

        private static GameObject CreateCardBattlePanel(Transform parent)
        {
            GameObject panel = CreateUiObject("M3CardBattlePanel", parent);
            Image background = panel.AddComponent<Image>();
            background.color = new Color(0.035f, 0.045f, 0.09f, 1f);
            Stretch(panel.GetComponent<RectTransform>());

            Text title = CreateText(panel.transform, "Title", "CARD BATTLE", new Vector2(0f, 405f), new Vector2(700f, 44f), 30, TextAnchor.MiddleCenter);
            title.color = new Color(0.55f, 0.82f, 1f, 1f);
            Text playerHealth = CreateText(panel.transform, "PlayerHealth", "Player HP: 0 / 0", new Vector2(-500f, 342f), new Vector2(380f, 32f), 21, TextAnchor.MiddleLeft);
            Slider playerHealthBar = CreateHealthSlider(panel.transform, "PlayerHealthBar", new Vector2(-500f, 310f), new Color(0.2f, 0.78f, 0.4f, 1f));
            Text block = CreateText(panel.transform, "Block", "Block: 0", new Vector2(-500f, 278f), new Vector2(380f, 32f), 21, TextAnchor.MiddleLeft);
            Text enemyHealth = CreateText(panel.transform, "EnemyHealth", "Enemy HP: 0 / 0", new Vector2(500f, 342f), new Vector2(380f, 32f), 21, TextAnchor.MiddleRight);
            Slider enemyHealthBar = CreateHealthSlider(panel.transform, "EnemyHealthBar", new Vector2(500f, 310f), new Color(0.88f, 0.24f, 0.24f, 1f));
            Text energy = CreateText(panel.transform, "Energy", "Energy: 3 / 3", new Vector2(500f, 278f), new Vector2(380f, 32f), 21, TextAnchor.MiddleRight);
            Text piles = CreateText(panel.transform, "Piles", "Total 0 | Draw 0 | Hand 0 | Discard 0", new Vector2(0f, 242f), new Vector2(860f, 34f), 20, TextAnchor.MiddleCenter);
            Text phase = CreateText(panel.transform, "Phase", "Phase: NotStarted", new Vector2(-410f, 202f), new Vector2(440f, 34f), 20, TextAnchor.MiddleLeft);
            Text turns = CreateText(panel.transform, "CompletedTurns", "Completed Turns: 0", new Vector2(410f, 202f), new Vector2(440f, 34f), 20, TextAnchor.MiddleRight);
            Text intent = CreateText(panel.transform, "Intent", "Intent: -", new Vector2(0f, 162f), new Vector2(760f, 38f), 22, TextAnchor.MiddleCenter);
            Text result = CreateText(panel.transform, "Result", "Result: -", new Vector2(0f, -315f), new Vector2(1000f, 40f), 20, TextAnchor.MiddleCenter);
            result.color = new Color(0.55f, 0.82f, 1f, 1f);
            Text handLabel = CreateText(panel.transform, "HandLabel", "HAND", new Vector2(0f, 112f), new Vector2(300f, 32f), 20, TextAnchor.MiddleCenter);
            handLabel.color = new Color(0.72f, 0.78f, 0.95f, 1f);
            Text emptyHand = CreateText(panel.transform, "EmptyHand", "No cards in hand", new Vector2(0f, -15f), new Vector2(420f, 40f), 20, TextAnchor.MiddleCenter);

            GameObject container = CreateUiObject("CardContainer", panel.transform);
            RectTransform containerRect = container.GetComponent<RectTransform>();
            containerRect.anchorMin = new Vector2(0f, 0.5f);
            containerRect.anchorMax = new Vector2(1f, 0.5f);
            containerRect.pivot = new Vector2(0.5f, 0.5f);
            containerRect.anchoredPosition = new Vector2(0f, -80f);
            // Stretch to the panel width while reserving 32px at either side.
            // CardHandPresenter scales cards only when this width is insufficient.
            containerRect.sizeDelta = new Vector2(-64f, 220f);
            HorizontalLayoutGroup layout = container.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childScaleWidth = true;
            layout.childScaleHeight = true;

            CardHandPresenter hand = container.AddComponent<CardHandPresenter>();
            GameObject cardViewPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CardViewPrefabPath);
            var serializedHand = new SerializedObject(hand);
            serializedHand.FindProperty("cardContainer").objectReferenceValue = containerRect;
            serializedHand.FindProperty("cardViewPrefab").objectReferenceValue = cardViewPrefab;
            serializedHand.FindProperty("emptyHandText").objectReferenceValue = emptyHand;
            serializedHand.ApplyModifiedPropertiesWithoutUndo();

            Button endTurn = CreateButton(panel.transform, "EndTurnButton", "End Turn", new Vector2(-145f, -245f));
            Button completeEnemyTurn = CreateButton(panel.transform, "CompleteEnemyTurnButton", "Complete Enemy Turn", new Vector2(145f, -245f));
            completeEnemyTurn.GetComponent<RectTransform>().sizeDelta = new Vector2(250f, 52f);
            CardBattleHudPresenter hud = panel.AddComponent<CardBattleHudPresenter>();
            var serializedHud = new SerializedObject(hud);
            serializedHud.FindProperty("handPresenter").objectReferenceValue = hand;
            serializedHud.FindProperty("playerHealthText").objectReferenceValue = playerHealth;
            serializedHud.FindProperty("playerHealthBar").objectReferenceValue = playerHealthBar;
            serializedHud.FindProperty("blockText").objectReferenceValue = block;
            serializedHud.FindProperty("enemyHealthText").objectReferenceValue = enemyHealth;
            serializedHud.FindProperty("enemyHealthBar").objectReferenceValue = enemyHealthBar;
            serializedHud.FindProperty("requireCombatantHud").boolValue = true;
            serializedHud.FindProperty("energyText").objectReferenceValue = energy;
            serializedHud.FindProperty("pileText").objectReferenceValue = piles;
            serializedHud.FindProperty("phaseText").objectReferenceValue = phase;
            serializedHud.FindProperty("completedTurnsText").objectReferenceValue = turns;
            serializedHud.FindProperty("intentText").objectReferenceValue = intent;
            serializedHud.FindProperty("resultText").objectReferenceValue = result;
            serializedHud.FindProperty("endTurnButton").objectReferenceValue = endTurn;
            serializedHud.FindProperty("completeEnemyTurnButton").objectReferenceValue = completeEnemyTurn;
            serializedHud.ApplyModifiedPropertiesWithoutUndo();
            return panel;
        }

        private static Slider CreateHealthSlider(
            Transform parent,
            string name,
            Vector2 position,
            Color fillColor)
        {
            GameObject sliderObject = CreateUiObject(name, parent);
            RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
            sliderRect.anchorMin = new Vector2(0.5f, 0.5f);
            sliderRect.anchorMax = new Vector2(0.5f, 0.5f);
            sliderRect.pivot = new Vector2(0.5f, 0.5f);
            sliderRect.anchoredPosition = position;
            sliderRect.sizeDelta = new Vector2(380f, 18f);

            Image background = sliderObject.AddComponent<Image>();
            background.color = new Color(0.08f, 0.1f, 0.16f, 1f);

            GameObject fillArea = CreateUiObject("Fill Area", sliderObject.transform);
            RectTransform fillAreaRect = fillArea.GetComponent<RectTransform>();
            Stretch(fillAreaRect);
            fillAreaRect.offsetMin = new Vector2(3f, 3f);
            fillAreaRect.offsetMax = new Vector2(-3f, -3f);

            GameObject fillObject = CreateUiObject("Fill", fillArea.transform);
            RectTransform fillRect = fillObject.GetComponent<RectTransform>();
            Stretch(fillRect);
            Image fill = fillObject.AddComponent<Image>();
            fill.color = fillColor;

            Slider slider = sliderObject.AddComponent<Slider>();
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            slider.fillRect = fillRect;
            slider.targetGraphic = background;
            return slider;
        }

        private static void ConfigureHudCanvasScaler(GameObject canvasObject)
        {
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                scaler = canvasObject.AddComponent<CanvasScaler>();
            }

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }

        private static bool HasRequiredCombatantHudReferences(GameObject panel)
        {
            CardBattleHudPresenter hud = panel.GetComponent<CardBattleHudPresenter>();
            if (hud == null)
            {
                return false;
            }

            var serializedHud = new SerializedObject(hud);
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
                SerializedProperty reference = serializedHud.FindProperty(requiredHudReferences[index]);
                if (reference == null || reference.objectReferenceValue == null)
                {
                    return false;
                }
            }

            SerializedProperty requiresCombatants = serializedHud.FindProperty("requireCombatantHud");
            return requiresCombatants != null && requiresCombatants.boolValue;
        }

        private static void EnsureEventSystem(Scene scene)
        {
            if (FindComponent<EventSystem>(scene) != null)
            {
                return;
            }

            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            SceneManager.MoveGameObjectToScene(eventSystem, scene);
            var inputModule = eventSystem.GetComponent<InputSystemUIInputModule>();
            inputModule.AssignDefaultActions();
            EditorUtility.SetDirty(inputModule);
        }

        private static Text CreateText(Transform parent, string name, string value, Vector2 position, Vector2 size, int fontSize, TextAnchor alignment)
        {
            GameObject textObject = CreateUiObject(name, parent);
            Text text = textObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = value;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = Color.white;
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return text;
        }

        private static Button CreateButton(Transform parent, string name, string label, Vector2 position)
        {
            GameObject buttonObject = CreateUiObject(name, parent);
            Image image = buttonObject.AddComponent<Image>();
            image.color = new Color(0.18f, 0.32f, 0.56f, 1f);
            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(240f, 52f);
            Text text = CreateText(buttonObject.transform, "Label", label, Vector2.zero, new Vector2(220f, 42f), 19, TextAnchor.MiddleCenter);
            text.raycastTarget = false;
            return button;
        }

        private static GameObject CreateUiObject(string name, Transform parent)
        {
            GameObject result = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            result.transform.SetParent(parent, false);
            return result;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void ValidateGeneratedAssetsAndScene()
        {
            IReadOnlyList<CardData> cards = LoadStarterDeck();
            if (cards.Count != StarterDeckCardIds.Length)
            {
                throw new InvalidOperationException("Starter deck count is incorrect.");
            }

            var ids = new HashSet<string>();
            for (int index = 0; index < cards.Count; index++)
            {
                CardData card = cards[index];
                ids.Add(card.Id);

                if (!card.TryValidate(out string error))
                {
                    throw new InvalidOperationException("Invalid starter card: " + error);
                }
            }

            if (ids.Count != Definitions.Length + 1)
            {
                throw new InvalidOperationException(
                    "Starter deck must include every persistent card definition.");
            }

            Scene preview = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                GameObject panel = FindGameObject(preview, "M3CardBattlePanel");
                CardBattleHudPresenter hud = panel == null
                    ? null
                    : panel.GetComponent<CardBattleHudPresenter>();
                Room room2 = FindGameObject(preview, "Room2")?.GetComponent<Room>();
                Room room3 = FindGameObject(preview, "Room3")?.GetComponent<Room>();
                Room room4 = FindGameObject(preview, "Room4")?.GetComponent<Room>();
                ActionBattleController battle = FindComponent<ActionBattleController>(preview);
                BattleModeController mode = FindComponent<BattleModeController>(preview);
                CardDuelRunner cardDuel = FindComponent<CardDuelRunner>(preview);
                if (FindComponents<EnemySpawnPoint>(preview).Count != 8
                    || hud == null
                    || FindComponent<EventSystem>(preview) == null
                    || mode == null
                    || cardDuel == null
                    || battle == null
                    || panel == null
                    || room2 == null
                    || room3 == null
                    || room4 == null)
                {
                    throw new InvalidOperationException("Dev_Integration wiring validation failed.");
                }

                BasicAttackCardCatalog catalog =
                    (BasicAttackCardCatalog)GetField(
                        mode,
                        "_basicAttackCardCatalog").GetValue(mode);
                if (catalog == null)
                {
                    throw new InvalidOperationException(
                        "Dev_Integration basic attack catalog is missing.");
                }

                if (!catalog.TryValidate(out string catalogError))
                {
                    throw new InvalidOperationException(
                        "Dev_Integration basic attack catalog is invalid: "
                        + catalogError);
                }

                CardBattleHudPresenter modeHud =
                    (CardBattleHudPresenter)GetField(mode, "_cardBattleHud").GetValue(mode);
                CardBattleHudPresenter duelHud =
                    (CardBattleHudPresenter)GetField(cardDuel, "_hud").GetValue(cardDuel);
                if (modeHud != hud || duelHud != hud)
                {
                    throw new InvalidOperationException(
                        "BattleModeController and CardDuelRunner must use the visible M3 card HUD.");
                }

                ValidateRoomEnemies(
                    room2,
                    3,
                    "enemy-normal-1",
                    "enemy-normal-1",
                    "enemy-territory-1");
                ValidateRoomEnemies(
                    room3,
                    3,
                    "enemy-sentinel-1",
                    "enemy-wisp-1",
                    "enemy-wisp-1");
                ValidateRoomEnemies(room4, 2, "enemy-chaser-1", "enemy-sentinel-1");
                Room[] configuredRooms = (Room[])GetField(battle, "_rooms").GetValue(battle);
                if (configuredRooms == null
                    || configuredRooms.Length != 3
                    || configuredRooms[0] != room2
                    || configuredRooms[1] != room3
                    || configuredRooms[2] != room4)
                {
                    throw new InvalidOperationException(
                        "Dev_Integration must configure Room2, Room3, then Room4 on ActionBattleController.");
                }

                var serializedHud = new SerializedObject(hud);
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
                    if (serializedHud.FindProperty(propertyName).objectReferenceValue == null)
                    {
                        throw new InvalidOperationException(
                            "Dev_Integration card HUD is missing " + propertyName + ".");
                    }
                }

                if (!serializedHud.FindProperty("requireCombatantHud").boolValue)
                {
                    throw new InvalidOperationException(
                        "Dev_Integration must require combatant HUD references.");
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static string CardPath(string id) => CardsFolder + "/" + id + ".asset";
        private static string EffectPath(string id) => EffectsFolder + "/" + id + ".asset";

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int split = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, split));
            AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
        }

        private static void SetPrivateField(Component component, string fieldName, object value)
        {
            FieldInfo field = GetField(component, fieldName);
            if (field == null)
            {
                throw new InvalidOperationException(component.GetType().Name + " is missing field " + fieldName + ".");
            }

            field.SetValue(component, value);
            EditorUtility.SetDirty(component);
        }

        private static void ValidateRoomEnemies(Room room, int expectedCount, params string[] requiredEnemyIds)
        {
            // Enemies are spawn-only: the room holds EnemySpawnPoints whose prefabs
            // define the combatants, so validation inspects the prefab wiring.
            var spawnPoints = (EnemySpawnPoint[])GetField(room, "_spawnPoints").GetValue(room);
            if (spawnPoints == null || spawnPoints.Length != expectedCount)
            {
                throw new InvalidOperationException(
                    room.name + " has an unexpected spawn point count.");
            }

            var counts = new Dictionary<string, int>();
            for (int index = 0; index < spawnPoints.Length; index++)
            {
                EnemyController prefab = spawnPoints[index] != null
                    ? spawnPoints[index].EnemyPrefab
                    : null;
                if (prefab == null || prefab.Data == null)
                {
                    throw new InvalidOperationException(
                        room.name + " has an unconfigured enemy spawn point.");
                }

                if (!counts.ContainsKey(prefab.Data.Id))
                {
                    counts.Add(prefab.Data.Id, 0);
                }

                counts[prefab.Data.Id]++;
            }

            for (int index = 0; index < requiredEnemyIds.Length; index++)
            {
                string requiredId = requiredEnemyIds[index];
                if (!counts.TryGetValue(requiredId, out int count) || count == 0)
                {
                    throw new InvalidOperationException(
                        room.name + " is missing " + requiredId + ".");
                }

                counts[requiredId]--;
            }
        }

        private static FieldInfo GetField(Component component, string fieldName)
        {
            Type type = component.GetType();
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null)
                {
                    return field;
                }

                type = type.BaseType;
            }

            return null;
        }

        private static T FindComponent<T>(Scene scene) where T : Component
        {
            List<T> components = FindComponents<T>(scene);
            return components.Count == 0 ? null : components[0];
        }

        private static List<T> FindComponents<T>(Scene scene) where T : Component
        {
            var result = new List<T>();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                result.AddRange(roots[index].GetComponentsInChildren<T>(true));
            }

            return result;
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

        private readonly struct CardDefinition
        {
            public CardDefinition(string id, string displayName, string description, int cost, CardType cardType, CardTargetType targetType, CardEffectType effectType, CardTargetRule targetRule, int value, string statusEffectId = null, float duration = 0f)
            {
                Id = id;
                DisplayName = displayName;
                Description = description;
                Cost = cost;
                CardType = cardType;
                TargetType = targetType;
                EffectType = effectType;
                TargetRule = targetRule;
                Value = value;
                StatusEffectId = statusEffectId;
                Duration = duration;
            }

            public string Id { get; }
            public string DisplayName { get; }
            public string Description { get; }
            public int Cost { get; }
            public CardType CardType { get; }
            public CardTargetType TargetType { get; }
            public CardEffectType EffectType { get; }
            public CardTargetRule TargetRule { get; }
            public int Value { get; }
            public string StatusEffectId { get; }
            public float Duration { get; }
        }
    }
}
