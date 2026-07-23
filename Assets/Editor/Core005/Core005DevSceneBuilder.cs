using System;
using Game.Development;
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
        private const string ScenePath = DevelopmentFolder + "/Dev_CoreCard.unity";
        private const string MenuPath =
            "Tools/NHNAI/CARD-008/Create Card UI Dev Scene";

        [MenuItem(MenuPath)]
        public static void CreateScene()
        {
            bool sceneExists =
                AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null;
            bool prefabExists =
                AssetDatabase.LoadAssetAtPath<GameObject>(CardViewPrefabPath) != null;
            if ((sceneExists || prefabExists)
                && !EditorUtility.DisplayDialog(
                    "Replace CARD-008 assets?",
                    "The CardView prefab or Dev_CoreCard scene already exists. "
                    + "Replace the generated CARD-008 assets?",
                    "Replace",
                    "Cancel"))
            {
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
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
                GameObject cardViewPrefab = CreateCardViewPrefab();
                scene = EditorSceneManager.NewScene(
                    NewSceneSetup.EmptyScene,
                    NewSceneMode.Single);

                CreateCamera();
                CreateEventSystem();

            Canvas canvas = CreateCanvas();
            HealthHudPresenter playerHud = CreateHealthHud(
                canvas.transform,
                "Player Health",
                new Vector2(0f, 405f));
            HealthHudPresenter enemyHud = CreateHealthHud(
                canvas.transform,
                "Enemy Health",
                new Vector2(0f, 305f));

            Text blockText = CreateText(
                canvas.transform,
                "Block: 0",
                new Vector2(-600f, 225f),
                new Vector2(300f, 40f),
                TextAnchor.MiddleLeft);
            Text energyText = CreateText(
                canvas.transform,
                "Energy: 3 / 3",
                new Vector2(600f, 225f),
                new Vector2(300f, 40f),
                TextAnchor.MiddleRight);
            Text pileText = CreateText(
                canvas.transform,
                "Total 12 | Draw 7 | Hand 5 | Discard 0 | Exhaust 0",
                new Vector2(0f, 225f),
                new Vector2(650f, 40f),
                TextAnchor.MiddleCenter);
            Text handText = CreateText(
                canvas.transform,
                "Hand: (empty)",
                new Vector2(0f, -460f),
                new Vector2(1450f, 48f),
                TextAnchor.MiddleCenter);
            handText.gameObject.SetActive(false);
            Text resultText = CreateText(
                canvas.transform,
                "Result: Session reset.",
                new Vector2(0f, -390f),
                new Vector2(1450f, 48f),
                TextAnchor.MiddleCenter);

            blockText.fontSize = 25;
            energyText.fontSize = 25;
            pileText.fontSize = 23;
            handText.fontSize = 21;
            resultText.fontSize = 21;
            resultText.color = new Color(0.42f, 0.85f, 1f, 1f);

            Text phaseText = CreateText(
                canvas.transform,
                "Phase: NotStarted",
                new Vector2(-430f, 175f),
                new Vector2(360f, 40f),
                TextAnchor.MiddleLeft);
            Text turnsText = CreateText(
                canvas.transform,
                "Completed Turns: 0",
                new Vector2(430f, 175f),
                new Vector2(360f, 40f),
                TextAnchor.MiddleRight);
            Text intentText = CreateText(
                canvas.transform,
                "Intent: -",
                new Vector2(0f, 135f),
                new Vector2(700f, 40f),
                TextAnchor.MiddleCenter);
            phaseText.fontSize = 22;
            turnsText.fontSize = 22;
            intentText.fontSize = 24;
            intentText.color = new Color(1f, 0.72f, 0.32f, 1f);

            Text handLabel = CreateText(
                canvas.transform,
                "HAND",
                new Vector2(0f, 112f),
                new Vector2(240f, 32f),
                TextAnchor.MiddleCenter);
            handLabel.fontSize = 22;
            handLabel.color = new Color(0.72f, 0.78f, 0.95f, 1f);
            Text emptyHandText = CreateText(
                canvas.transform,
                "No cards in hand",
                new Vector2(0f, -15f),
                new Vector2(400f, 40f),
                TextAnchor.MiddleCenter);
            emptyHandText.fontSize = 20;
            emptyHandText.color = new Color(0.58f, 0.62f, 0.72f, 1f);

            CardHandPresenter handPresenter = CreateCardHand(
                canvas.transform,
                cardViewPrefab,
                emptyHandText,
                new Vector2(0f, -15f));
            emptyHandText.transform.SetAsLastSibling();

            Button endTurn = CreateButton(
                canvas.transform,
                "End Turn",
                new Vector2(-130f, -150f));
            Button completeEnemyTurn = CreateButton(
                canvas.transform,
                "Complete Enemy Turn",
                new Vector2(130f, -150f));
            SetRect(
                completeEnemyTurn.GetComponent<RectTransform>(),
                new Vector2(130f, -150f),
                new Vector2(250f, 52f));

            var battleHudObject = new GameObject("CardBattleHudPresenter");
            battleHudObject.transform.SetParent(canvas.transform, false);
            CardBattleHudPresenter battleHud =
                battleHudObject.AddComponent<CardBattleHudPresenter>();
            var serializedBattleHud = new SerializedObject(battleHud);
            serializedBattleHud.FindProperty("handPresenter").objectReferenceValue =
                handPresenter;
            serializedBattleHud.FindProperty("energyText").objectReferenceValue =
                energyText;
            serializedBattleHud.FindProperty("pileText").objectReferenceValue =
                pileText;
            serializedBattleHud.FindProperty("phaseText").objectReferenceValue =
                phaseText;
            serializedBattleHud.FindProperty("completedTurnsText").objectReferenceValue =
                turnsText;
            serializedBattleHud.FindProperty("intentText").objectReferenceValue =
                intentText;
            serializedBattleHud.FindProperty("resultText").objectReferenceValue =
                resultText;
            serializedBattleHud.FindProperty("endTurnButton").objectReferenceValue =
                endTurn;
            serializedBattleHud.FindProperty("completeEnemyTurnButton").objectReferenceValue =
                completeEnemyTurn;
            serializedBattleHud.ApplyModifiedPropertiesWithoutUndo();

            Button reset = CreateButton(canvas.transform, "Reset", new Vector2(-480f, -235f));
            Button shuffle = CreateButton(canvas.transform, "Shuffle", new Vector2(-240f, -235f));
            Button draw = CreateButton(canvas.transform, "Draw 5", new Vector2(0f, -235f));
            Button discardHand = CreateButton(
                canvas.transform,
                "Discard Hand",
                new Vector2(240f, -235f));
            Button refreshEnergy = CreateButton(
                canvas.transform,
                "Refresh Energy",
                new Vector2(480f, -235f));
            Text debugLabel = CreateText(
                canvas.transform,
                "DEBUG CONTROLS",
                new Vector2(0f, -198f),
                new Vector2(300f, 28f),
                TextAnchor.MiddleCenter);
            debugLabel.fontSize = 17;
            debugLabel.color = new Color(0.55f, 0.59f, 0.68f, 1f);

            Button playAttack = CreateButton(
                canvas.transform,
                "Play Attack",
                new Vector2(-360f, -305f));
            Button playDefense = CreateButton(
                canvas.transform,
                "Play Defense",
                new Vector2(-120f, -305f));
            playAttack.gameObject.SetActive(false);
            playDefense.gameObject.SetActive(false);
            Button damagePlayer = CreateButton(
                canvas.transform,
                "Enemy Damage 8",
                new Vector2(120f, -305f));
            Button damageEnemy = CreateButton(
                canvas.transform,
                "Projectile Damage 10",
                new Vector2(360f, -305f));

            Text instructions = CreateText(
                canvas.transform,
                "Click cards -> End Turn -> Complete Enemy Turn -> verify refreshed energy, hand, and intent",
                new Vector2(0f, -345f),
                new Vector2(1500f, 60f),
                TextAnchor.MiddleCenter);
            instructions.fontSize = 20;
            instructions.color = new Color(0.72f, 0.75f, 0.82f, 1f);

            var controllerObject = new GameObject("CardRuntimeDemoController");
            CardRuntimeDemoController controller =
                controllerObject.AddComponent<CardRuntimeDemoController>();

            var serializedController = new SerializedObject(controller);
            serializedController.FindProperty("playerHealthHud").objectReferenceValue = playerHud;
            serializedController.FindProperty("enemyHealthHud").objectReferenceValue = enemyHud;
            serializedController.FindProperty("blockText").objectReferenceValue = blockText;
            serializedController.FindProperty("energyText").objectReferenceValue = energyText;
            serializedController.FindProperty("pileText").objectReferenceValue = pileText;
            serializedController.FindProperty("handText").objectReferenceValue = handText;
            serializedController.FindProperty("resultText").objectReferenceValue = resultText;
            serializedController.FindProperty("resetButton").objectReferenceValue = reset;
            serializedController.FindProperty("shuffleButton").objectReferenceValue = shuffle;
            serializedController.FindProperty("drawButton").objectReferenceValue = draw;
            serializedController.FindProperty("playAttackButton").objectReferenceValue = playAttack;
            serializedController.FindProperty("playDefenseButton").objectReferenceValue = playDefense;
            serializedController.FindProperty("discardHandButton").objectReferenceValue = discardHand;
            serializedController.FindProperty("refreshEnergyButton").objectReferenceValue = refreshEnergy;
            serializedController.FindProperty("damagePlayerButton").objectReferenceValue = damagePlayer;
            serializedController.FindProperty("damageEnemyButton").objectReferenceValue = damageEnemy;
            serializedController.FindProperty("cardBattleHud").objectReferenceValue = battleHud;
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
                ValidateGeneratedScene(cardViewPrefab);
                Selection.activeGameObject =
                    GameObject.Find("CardRuntimeDemoController");

                Debug.Log(
                    "CARD-008 CardView prefab and card UI verification scene created at "
                    + CardViewPrefabPath
                    + " and "
                    + ScenePath
                    + ".");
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
                EditorUtility.DisplayDialog(
                    "CARD-008 scene generation failed",
                    "The existing scene was preserved. Check the Console for the "
                    + "generation error before trying again.",
                    "OK");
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

        private static void ValidateGeneratedScene(GameObject cardViewPrefab)
        {
            GameObject handObject = GameObject.Find("CardHand");
            GameObject hudObject = GameObject.Find("CardBattleHudPresenter");
            GameObject controllerObject =
                GameObject.Find("CardRuntimeDemoController");
            if (handObject == null || hudObject == null || controllerObject == null)
            {
                throw new InvalidOperationException(
                    "The saved CARD-008 scene is missing a required presenter or controller.");
            }

            CardHandPresenter hand =
                handObject.GetComponent<CardHandPresenter>();
            CardBattleHudPresenter hud =
                hudObject.GetComponent<CardBattleHudPresenter>();
            CardRuntimeDemoController controller =
                controllerObject.GetComponent<CardRuntimeDemoController>();
            var serializedHand = new SerializedObject(hand);
            var serializedHud = new SerializedObject(hud);
            var serializedController = new SerializedObject(controller);
            if (serializedHand.FindProperty("cardContainer").objectReferenceValue
                    == null
                || serializedHand.FindProperty("cardViewPrefab")
                    .objectReferenceValue != cardViewPrefab
                || serializedHand.FindProperty("emptyHandText")
                    .objectReferenceValue == null
                || serializedHud.FindProperty("handPresenter")
                    .objectReferenceValue != hand
                || serializedController.FindProperty("cardBattleHud")
                    .objectReferenceValue != hud)
            {
                throw new InvalidOperationException(
                    "The saved CARD-008 scene did not retain its required serialized references.");
            }

            string[] requiredButtons =
            {
                "EndTurnButton",
                "CompleteEnemyTurnButton",
                "Draw5Button",
                "ResetButton"
            };
            for (int index = 0; index < requiredButtons.Length; index++)
            {
                GameObject buttonObject = GameObject.Find(requiredButtons[index]);
                if (buttonObject == null
                    || buttonObject.GetComponent<Button>() == null)
                {
                    throw new InvalidOperationException(
                        $"The saved CARD-008 scene is missing {requiredButtons[index]}.");
                }
            }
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
