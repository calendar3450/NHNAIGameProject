using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Development;
using Game.EditorTools;
using Game.Enemies;
using Game.UI;
using Game.UI.Cards;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Editor.Core005
{
    public static class Core005DevSceneBuilder
    {
        private const string DevelopmentFolder = "Assets/Scenes/Development";
        private const string PrefabFolder = "Assets/Prefabs/UI";
        private const string CardViewPrefabPath = PrefabFolder + "/CardView.prefab";
        private const string CommonStarterDeckProfilePath =
            "Assets/ScriptableObjects/CardDeckProfiles/deck.starter.common.asset";
        private const string BasicAttackCardCatalogPath =
            "Assets/ScriptableObjects/Cards/BasicAttackCardCatalog.asset";
        private const string ScenePath = DevelopmentFolder + "/Dev_CoreCard.unity";
        private const string MenuPath =
            "Tools/NHNAI/CARD-008/Create Card UI Dev Scene";

        [MenuItem(MenuPath)]
        public static void CreateScene()
        {
            CreateScene(promptForReplace: true);
        }

        public static void RebuildSceneForAutomation()
        {
            CreateScene(promptForReplace: false);
        }

        private static void CreateScene(bool promptForReplace)
        {
            bool sceneExists =
                AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null;
            if (sceneExists
                && promptForReplace
                && !EditorUtility.DisplayDialog(
                    "Replace Dev_CoreCard?",
                    "The Dev_CoreCard scene already exists. Replace the generated scene? "
                    + "The shared CardView prefab will not be replaced.",
                    "Replace",
                    "Cancel"))
            {
                return;
            }

            if (promptForReplace
                && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            EnsureDevelopmentFolder();
            EnsurePrefabFolder();
            Scene previousScene = SceneManager.GetActiveScene();
            string previousScenePath = previousScene.path;
            Scene scene = default;

            try
            {
                CardModeDemoAssetBuilder.Build();
                BasicAttackCardCatalog catalog =
                    WeaponBasicAttackContentBuilder.EnsureContent();
                MvpDeckProfileContentBuilder.EnsureContent();
                IReadOnlyList<EnemyData> enemies =
                    NormalEnemyCardPatternContentBuilder.EnsureContent();
                var enemyAssetPaths = new string[enemies.Count];
                for (int index = 0; index < enemies.Count; index++)
                {
                    enemyAssetPaths[index] = AssetDatabase.GetAssetPath(enemies[index]);
                }
                GameObject cardViewPrefab =
                    CardModeDemoSceneBuilder.RequireSharedCardViewPrefab();
                scene = EditorSceneManager.NewScene(
                    NewSceneSetup.EmptyScene,
                    NewSceneMode.Single);

                // Reload persistent content after replacing the active scene so the
                // generated scene never serializes transient builder references.
                CardDeckProfileData commonStarterDeckProfile =
                    AssetDatabase.LoadAssetAtPath<CardDeckProfileData>(
                        CommonStarterDeckProfilePath);
                catalog = AssetDatabase.LoadAssetAtPath<BasicAttackCardCatalog>(
                    BasicAttackCardCatalogPath);
                var reloadedEnemies = new EnemyData[enemyAssetPaths.Length];
                for (int index = 0; index < enemyAssetPaths.Length; index++)
                {
                    reloadedEnemies[index] =
                        AssetDatabase.LoadAssetAtPath<EnemyData>(
                            enemyAssetPaths[index]);
                    if (reloadedEnemies[index] == null)
                    {
                        throw new InvalidOperationException(
                            "A normal enemy asset could not be reloaded: "
                            + enemyAssetPaths[index]);
                    }
                }
                enemies = reloadedEnemies;
                if (commonStarterDeckProfile == null || catalog == null)
                {
                    throw new InvalidOperationException(
                        "The common deck profile or basic attack catalog could not be reloaded.");
                }

                CreateCamera();
                CreateEventSystem();
                Canvas canvas = CreateCanvas();
                GameObject panel = new GameObject(
                    "CoreCardBattlePanel",
                    typeof(RectTransform),
                    typeof(Image));
                panel.transform.SetParent(canvas.transform, false);
                RectTransform panelRect = panel.GetComponent<RectTransform>();
                panelRect.anchorMin = Vector2.zero;
                panelRect.anchorMax = Vector2.one;
                panelRect.offsetMin = Vector2.zero;
                panelRect.offsetMax = Vector2.zero;
                CardBattleHudPresenter battleHud =
                    CardModeDemoSceneBuilder.BuildSharedDemoHierarchy(panel);
                var serializedBattleHud = new SerializedObject(battleHud);
                Button actionMode = ReadReference<Button>(
                    serializedBattleHud,
                    "actionModeButton");
                actionMode?.gameObject.SetActive(false);

                GameObject controls = new GameObject("CorePatternControls", typeof(RectTransform));
                controls.transform.SetParent(canvas.transform, false);
                SetRect(
                    controls.GetComponent<RectTransform>(),
                    new Vector2(0f, 400f),
                    new Vector2(1100f, 70f));
                Text selectedEnemy = CreateText(
                    controls.transform,
                    "Enemy 1/11",
                    Vector2.zero,
                    new Vector2(420f, 52f),
                    TextAnchor.MiddleCenter);
                Button nextEnemy = CreateButton(
                    controls.transform, "Next Enemy", new Vector2(350f, 0f));
                Button reenter = CreateButton(
                    controls.transform, "Re-enter", new Vector2(-350f, 0f));
                Button shieldBreakPreview = CreateButton(
                    controls.transform,
                    "Shield Break Preview",
                    new Vector2(0f, -64f));

                GameObject legacy = new GameObject("LegacyDebugBindings");
                legacy.transform.SetParent(canvas.transform, false);
                CanvasGroup legacyCanvasGroup = legacy.AddComponent<CanvasGroup>();
                legacyCanvasGroup.alpha = 0f;
                legacyCanvasGroup.interactable = false;
                legacyCanvasGroup.blocksRaycasts = false;
                HealthHudPresenter playerHud = CreateHealthHud(
                    legacy.transform, "Player Health", Vector2.zero);
                HealthHudPresenter enemyHud = CreateHealthHud(
                    legacy.transform, "Enemy Health", Vector2.zero);
                Text blockText = CreateText(legacy.transform, "Block: 0", Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
                Text handText = CreateText(legacy.transform, "Hand", Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
                Text energyText = ReadReference<Text>(serializedBattleHud, "energyText");
                Text pileText = ReadReference<Text>(serializedBattleHud, "pileText");
                Text resultText = ReadReference<Text>(serializedBattleHud, "resultText");
                Button reset = CreateButton(legacy.transform, "Reset", Vector2.zero);
                Button shuffle = CreateButton(legacy.transform, "Shuffle", Vector2.zero);
                Button draw = CreateButton(legacy.transform, "Draw 5", Vector2.zero);
                Button discardHand = CreateButton(legacy.transform, "Discard Hand", Vector2.zero);
                Button refreshEnergy = CreateButton(legacy.transform, "Refresh Energy", Vector2.zero);
                Button playAttack = CreateButton(legacy.transform, "Play Attack", Vector2.zero);
                Button playDefense = CreateButton(legacy.transform, "Play Defense", Vector2.zero);
                Button damagePlayer = CreateButton(legacy.transform, "Enemy Damage 8", Vector2.zero);
                Button damageEnemy = CreateButton(legacy.transform, "Projectile Damage 10", Vector2.zero);

                var controllerObject = new GameObject("CardRuntimeDemoController");
                CardRuntimeDemoController controller =
                    controllerObject.AddComponent<CardRuntimeDemoController>();
                var serializedController = new SerializedObject(controller);
                SetReference(serializedController, "playerHealthHud", playerHud);
                SetReference(serializedController, "enemyHealthHud", enemyHud);
                SetReference(serializedController, "blockText", blockText);
                SetReference(serializedController, "energyText", energyText);
                SetReference(serializedController, "pileText", pileText);
                SetReference(serializedController, "handText", handText);
                SetReference(serializedController, "resultText", resultText);
                SetReference(serializedController, "resetButton", reset);
                SetReference(serializedController, "shuffleButton", shuffle);
                SetReference(serializedController, "drawButton", draw);
                SetReference(serializedController, "playAttackButton", playAttack);
                SetReference(serializedController, "playDefenseButton", playDefense);
                SetReference(serializedController, "discardHandButton", discardHand);
                SetReference(serializedController, "refreshEnergyButton", refreshEnergy);
                SetReference(serializedController, "damagePlayerButton", damagePlayer);
                SetReference(serializedController, "damageEnemyButton", damageEnemy);
                SetReference(
                    serializedController,
                    "shieldBreakPreviewButton",
                    shieldBreakPreview);
                SetReference(serializedController, "cardBattleHud", battleHud);
                SetReference(
                    serializedController,
                    "commonStarterDeckProfile",
                    commonStarterDeckProfile);
                SetReference(serializedController, "basicAttackCardCatalog", catalog);
                SetReference(serializedController, "nextEnemyButton", nextEnemy);
                SetReference(serializedController, "reenterCardModeButton", reenter);
                SetReference(serializedController, "selectedEnemyText", selectedEnemy);
                SerializedProperty definitions =
                    serializedController.FindProperty("enemyDefinitions");
                definitions.arraySize = enemies.Count;
                for (int index = 0; index < enemies.Count; index++)
                {
                    definitions.GetArrayElementAtIndex(index).objectReferenceValue =
                        enemies[index];
                }
                serializedController.ApplyModifiedPropertiesWithoutUndo();

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(
                        scene,
                        ScenePath,
                        saveAsCopy: true))
                {
                    throw new InvalidOperationException(
                        "Failed to save the integrated card runtime verification scene at "
                        + ScenePath
                        + ".");
                }

                AssetDatabase.SaveAssets();
                scene = EditorSceneManager.OpenScene(
                    ScenePath,
                    OpenSceneMode.Single);
                ValidateGeneratedScene();
                Selection.activeGameObject =
                    GameObject.Find("CardRuntimeDemoController");

                Debug.Log("Dev_CoreCard common-deck enemy-pattern scene created at " + ScenePath + ".");
            }
            catch (Exception exception)
            {
                if (!string.IsNullOrEmpty(previousScenePath)
                    && AssetDatabase.LoadAssetAtPath<SceneAsset>(
                        previousScenePath) != null)
                {
                    EditorSceneManager.OpenScene(
                        previousScenePath,
                        OpenSceneMode.Single);
                }
                else
                {
                    EditorSceneManager.NewScene(
                        NewSceneSetup.EmptyScene,
                        NewSceneMode.Single);
                }

                Debug.LogException(exception);
                if (promptForReplace)
                {
                    EditorUtility.DisplayDialog(
                        "CARD-008 scene generation failed",
                        "The existing scene was preserved. Check the Console for the "
                        + "generation error before trying again.",
                        "OK");
                }
            }
        }

        private static void EnsureDevelopmentFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
            {
                AssetDatabase.CreateFolder("Assets", "Scenes");
            }

            if (!AssetDatabase.IsValidFolder(DevelopmentFolder))
            {
                AssetDatabase.CreateFolder("Assets/Scenes", "Development");
            }
        }

        private static void EnsurePrefabFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
            {
                AssetDatabase.CreateFolder("Assets", "Prefabs");
            }

            if (!AssetDatabase.IsValidFolder(PrefabFolder))
            {
                AssetDatabase.CreateFolder("Assets/Prefabs", "UI");
            }
        }

        private static GameObject CreateCardViewPrefab()
        {
            var root = new GameObject(
                "CardView",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button),
                typeof(CardView));
            SetRect(
                root.GetComponent<RectTransform>(),
                Vector2.zero,
                new Vector2(230f, 210f));

            Image background = root.GetComponent<Image>();
            background.color = new Color(0.13f, 0.16f, 0.24f, 1f);
            Button button = root.GetComponent<Button>();
            button.targetGraphic = background;

            var artworkObject = new GameObject(
                "Artwork",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            artworkObject.transform.SetParent(root.transform, false);
            SetRect(
                artworkObject.GetComponent<RectTransform>(),
                new Vector2(0f, 30f),
                new Vector2(100f, 72f));
            Image artwork = artworkObject.GetComponent<Image>();
            artwork.color = new Color(0.25f, 0.29f, 0.40f, 1f);
            artwork.raycastTarget = false;

            Text cost = CreateText(
                root.transform,
                "1",
                new Vector2(-88f, 82f),
                new Vector2(38f, 38f),
                TextAnchor.MiddleCenter);
            Text cardName = CreateText(
                root.transform,
                "Card Name",
                new Vector2(12f, 82f),
                new Vector2(170f, 34f),
                TextAnchor.MiddleCenter);
            Text description = CreateText(
                root.transform,
                "Card description",
                new Vector2(0f, -42f),
                new Vector2(205f, 58f),
                TextAnchor.MiddleCenter);
            Text cardType = CreateText(
                root.transform,
                "Type",
                new Vector2(0f, -86f),
                new Vector2(180f, 26f),
                TextAnchor.MiddleCenter);
            cost.fontSize = 25;
            cardName.fontSize = 21;
            description.fontSize = 16;
            description.horizontalOverflow = HorizontalWrapMode.Wrap;
            description.verticalOverflow = VerticalWrapMode.Truncate;
            cardType.fontSize = 16;
            cardType.color = new Color(0.70f, 0.76f, 0.92f, 1f);

            CardView view = root.GetComponent<CardView>();
            var serializedView = new SerializedObject(view);
            serializedView.FindProperty("playButton").objectReferenceValue = button;
            serializedView.FindProperty("artworkImage").objectReferenceValue = artwork;
            serializedView.FindProperty("costText").objectReferenceValue = cost;
            serializedView.FindProperty("nameText").objectReferenceValue = cardName;
            serializedView.FindProperty("descriptionText").objectReferenceValue =
                description;
            serializedView.FindProperty("typeText").objectReferenceValue = cardType;
            serializedView.ApplyModifiedPropertiesWithoutUndo();

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(
                root,
                CardViewPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            if (savedPrefab == null)
            {
                throw new InvalidOperationException(
                    "Failed to create the CARD-008 CardView prefab.");
            }

            AssetDatabase.ImportAsset(
                CardViewPrefabPath,
                ImportAssetOptions.ForceSynchronousImport);
            GameObject persistentPrefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(CardViewPrefabPath);
            CardView persistentView =
                persistentPrefab == null
                    ? null
                    : persistentPrefab.GetComponent<CardView>();
            if (persistentView == null || !EditorUtility.IsPersistent(persistentView))
            {
                throw new InvalidOperationException(
                    "The generated CARD-008 CardView prefab could not be reloaded as a persistent asset.");
            }

            return persistentPrefab;
        }

        private static CardHandPresenter CreateCardHand(
            Transform parent,
            GameObject cardViewPrefab,
            Text emptyHandText,
            Vector2 anchoredPosition)
        {
            if (cardViewPrefab == null
                || !EditorUtility.IsPersistent(cardViewPrefab)
                || cardViewPrefab.GetComponent<CardView>() == null)
            {
                throw new ArgumentException(
                    "Card hand creation requires a persistent CardView prefab asset.",
                    nameof(cardViewPrefab));
            }

            var handObject = new GameObject(
                "CardHand",
                typeof(RectTransform),
                typeof(Image),
                typeof(HorizontalLayoutGroup),
                typeof(CardHandPresenter));
            handObject.transform.SetParent(parent, false);
            RectTransform handRect = handObject.GetComponent<RectTransform>();
            SetRect(handRect, anchoredPosition, new Vector2(1280f, 225f));
            Image handBackground = handObject.GetComponent<Image>();
            handBackground.color =
                new Color(0.11f, 0.13f, 0.20f, 0.98f);
            handBackground.raycastTarget = false;

            HorizontalLayoutGroup layout =
                handObject.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 14f;
            layout.padding = new RectOffset(24, 24, 8, 8);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            CardHandPresenter presenter =
                handObject.GetComponent<CardHandPresenter>();
            CardView prefabView = cardViewPrefab.GetComponent<CardView>();
            if (!presenter.Initialize(handRect, prefabView, emptyHandText))
            {
                throw new InvalidOperationException(
                    "CardHandPresenter rejected the generated CARD-008 UI references.");
            }

            EditorUtility.SetDirty(presenter);
            var serializedPresenter = new SerializedObject(presenter);
            serializedPresenter.Update();
            if (serializedPresenter.FindProperty("cardViewPrefab").objectReferenceValue
                    == null
                || serializedPresenter.FindProperty("emptyHandText")
                    .objectReferenceValue == null)
            {
                throw new InvalidOperationException(
                    "CardHandPresenter did not retain its generated UI references.");
            }

            return presenter;
        }

        private static void ValidateGeneratedScene()
        {
            GameObject handObject = GameObject.Find("CardHand");
            GameObject controllerObject =
                GameObject.Find("CardRuntimeDemoController");
            CardBattleHudPresenter hud =
                UnityEngine.Object.FindFirstObjectByType<CardBattleHudPresenter>();
            if (handObject == null || hud == null || controllerObject == null)
            {
                throw new InvalidOperationException(
                    "The saved CARD-008 scene is missing a required presenter or controller.");
            }

            CardHandPresenter hand =
                handObject.GetComponent<CardHandPresenter>();
            CardRuntimeDemoController controller =
                controllerObject.GetComponent<CardRuntimeDemoController>();
            var serializedHand = new SerializedObject(hand);
            var serializedHud = new SerializedObject(hud);
            var serializedController = new SerializedObject(controller);
            if (serializedHand.FindProperty("cardContainer").objectReferenceValue
                    == null
                || serializedHand.FindProperty("cardViewPrefab")
                    .objectReferenceValue == null
                || AssetDatabase.GetAssetPath(
                       serializedHand.FindProperty("cardViewPrefab")
                           .objectReferenceValue) != CardViewPrefabPath
                || serializedHand.FindProperty("emptyHandTmpText")
                    .objectReferenceValue == null
                || serializedHud.FindProperty("handPresenter")
                    .objectReferenceValue != hand
                || serializedController.FindProperty("cardBattleHud")
                    .objectReferenceValue != hud
                || serializedController.FindProperty("commonStarterDeckProfile")
                    .objectReferenceValue == null
                || serializedController.FindProperty("basicAttackCardCatalog")
                    .objectReferenceValue == null
                || serializedController.FindProperty("enemyDefinitions")
                    .arraySize != 11)
            {
                throw new InvalidOperationException(
                    "The saved CARD-008 scene did not retain its required serialized references.");
            }

            SerializedProperty enemyDefinitions =
                serializedController.FindProperty("enemyDefinitions");
            for (int index = 0; index < enemyDefinitions.arraySize; index++)
            {
                if (enemyDefinitions.GetArrayElementAtIndex(index)
                        .objectReferenceValue == null)
                {
                    throw new InvalidOperationException(
                        $"The saved CARD-008 scene lost enemy definition {index}.");
                }
            }

            string[] requiredButtons =
            {
                "EndTurnButton",
                "CompleteEnemyTurnButton",
                "Draw5Button",
                "ResetButton",
                "NextEnemyButton",
                "Re-enterButton"
            };
            for (int index = 0; index < requiredButtons.Length; index++)
            {
                GameObject buttonObject = FindObjectInActiveScene(
                    requiredButtons[index]);
                if (buttonObject == null
                    || buttonObject.GetComponent<Button>() == null)
                {
                    throw new InvalidOperationException(
                        $"The saved CARD-008 scene is missing {requiredButtons[index]}.");
                }
            }
        }

        private static GameObject FindObjectInActiveScene(string objectName)
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Transform[] descendants =
                    root.GetComponentsInChildren<Transform>(includeInactive: true);
                for (int index = 0; index < descendants.Length; index++)
                {
                    if (descendants[index].name == objectName)
                    {
                        return descendants[index].gameObject;
                    }
                }
            }

            return null;
        }

        private static T ReadReference<T>(
            SerializedObject owner,
            string propertyName)
            where T : UnityEngine.Object
        {
            SerializedProperty property = owner.FindProperty(propertyName);
            T value = property?.objectReferenceValue as T;
            if (value == null)
            {
                throw new InvalidOperationException(
                    $"{owner.targetObject.name}.{propertyName} is not assigned.");
            }

            return value;
        }

        private static void SetReference(
            SerializedObject owner,
            string propertyName,
            UnityEngine.Object value)
        {
            SerializedProperty property = owner.FindProperty(propertyName)
                ?? throw new InvalidOperationException(
                    $"{owner.targetObject.name}.{propertyName} is missing.");
            property.objectReferenceValue = value;
        }

        private static void CreateCamera()
        {
            var cameraObject = new GameObject("Main Camera", typeof(Camera));
            cameraObject.tag = "MainCamera";

            Camera camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.04f, 0.05f, 0.08f, 1f);
            camera.orthographic = true;
        }

        private static void CreateEventSystem()
        {
            new GameObject(
                "EventSystem",
                typeof(EventSystem),
                typeof(InputSystemUIInputModule));
        }

        private static Canvas CreateCanvas()
        {
            var canvasObject = new GameObject(
                "Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            return canvas;
        }

        private static HealthHudPresenter CreateHealthHud(
            Transform parent,
            string title,
            Vector2 anchoredPosition)
        {
            var root = new GameObject(
                title.Replace(" ", string.Empty) + "Hud",
                typeof(RectTransform),
                typeof(Image),
                typeof(HealthHudPresenter));
            root.transform.SetParent(parent, false);
            SetRect(root.GetComponent<RectTransform>(), anchoredPosition, new Vector2(620f, 85f));
            root.GetComponent<Image>().color = new Color(0.10f, 0.12f, 0.17f, 0.96f);

            Text label = CreateText(
                root.transform,
                title,
                new Vector2(-205f, 21f),
                new Vector2(190f, 32f),
                TextAnchor.MiddleLeft);
            label.fontSize = 24;

            Text healthText = CreateText(
                root.transform,
                "0 / 0",
                new Vector2(205f, 21f),
                new Vector2(190f, 32f),
                TextAnchor.MiddleRight);
            healthText.fontSize = 24;

            Slider slider = CreateSlider(
                root.transform,
                new Vector2(0f, -20f),
                new Vector2(540f, 22f));

            HealthHudPresenter presenter = root.GetComponent<HealthHudPresenter>();
            var serializedPresenter = new SerializedObject(presenter);
            serializedPresenter.FindProperty("healthSlider").objectReferenceValue = slider;
            serializedPresenter.FindProperty("healthText").objectReferenceValue = healthText;
            serializedPresenter.ApplyModifiedPropertiesWithoutUndo();

            return presenter;
        }

        private static Slider CreateSlider(
            Transform parent,
            Vector2 anchoredPosition,
            Vector2 size)
        {
            var sliderObject = new GameObject(
                "HealthSlider",
                typeof(RectTransform),
                typeof(Image),
                typeof(Slider));
            sliderObject.transform.SetParent(parent, false);
            SetRect(sliderObject.GetComponent<RectTransform>(), anchoredPosition, size);

            Image background = sliderObject.GetComponent<Image>();
            background.color = new Color(0.18f, 0.20f, 0.25f, 1f);

            var fillObject = new GameObject(
                "Fill",
                typeof(RectTransform),
                typeof(Image));
            fillObject.transform.SetParent(sliderObject.transform, false);
            RectTransform fillRect = fillObject.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = new Vector2(3f, 3f);
            fillRect.offsetMax = new Vector2(-3f, -3f);
            fillObject.GetComponent<Image>().color = new Color(0.82f, 0.18f, 0.22f, 1f);

            Slider slider = sliderObject.GetComponent<Slider>();
            slider.fillRect = fillRect;
            slider.targetGraphic = background;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 100f;
            slider.value = 100f;
            slider.wholeNumbers = true;
            slider.interactable = false;

            return slider;
        }

        private static Button CreateButton(
            Transform parent,
            string caption,
            Vector2 anchoredPosition)
        {
            var buttonObject = new GameObject(
                caption.Replace(" ", string.Empty) + "Button",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            SetRect(
                buttonObject.GetComponent<RectTransform>(),
                anchoredPosition,
                new Vector2(220f, 52f));

            Image image = buttonObject.GetComponent<Image>();
            image.color = new Color(0.20f, 0.34f, 0.58f, 1f);

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;

            Text label = CreateText(
                buttonObject.transform,
                caption,
                Vector2.zero,
                new Vector2(210f, 48f),
                TextAnchor.MiddleCenter);
            label.fontSize = 20;
            label.raycastTarget = false;

            return button;
        }

        private static Text CreateText(
            Transform parent,
            string value,
            Vector2 anchoredPosition,
            Vector2 size,
            TextAnchor alignment)
        {
            var textObject = new GameObject(
                "Text",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Text));
            textObject.transform.SetParent(parent, false);
            SetRect(textObject.GetComponent<RectTransform>(), anchoredPosition, size);

            Text text = textObject.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = value;
            text.alignment = alignment;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;

            return text;
        }

        private static void SetRect(
            RectTransform rectTransform,
            Vector2 anchoredPosition,
            Vector2 size)
        {
            rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rectTransform.anchoredPosition = anchoredPosition;
            rectTransform.sizeDelta = size;
        }
    }
}
