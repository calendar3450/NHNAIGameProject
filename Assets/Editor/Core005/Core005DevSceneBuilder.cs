using Game.Development;
using Game.UI;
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
        private const string ScenePath = DevelopmentFolder + "/Dev_CoreCard.unity";
        private const string MenuPath = "Tools/NHNAI/CORE-005/Create Dev Core Card Scene";

        [MenuItem(MenuPath)]
        public static void CreateScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null
                && !EditorUtility.DisplayDialog(
                    "Replace Dev_CoreCard?",
                    ScenePath + " already exists. Replace it with the CORE-005 verification scene?",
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

            Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                NewSceneMode.Single);

            CreateCamera();
            CreateEventSystem();

            Canvas canvas = CreateCanvas();
            HealthHudPresenter playerHud = CreateHealthHud(
                canvas.transform,
                "Player Health",
                new Vector2(0f, 170f));
            HealthHudPresenter enemyHud = CreateHealthHud(
                canvas.transform,
                "Enemy Health",
                new Vector2(0f, 65f));

            Button cardDamage = CreateButton(
                canvas.transform,
                "Card Damage 40",
                new Vector2(-250f, -65f));
            Button projectileDamage = CreateButton(
                canvas.transform,
                "Projectile Damage 10",
                new Vector2(0f, -65f));
            Button playerDamage = CreateButton(
                canvas.transform,
                "Player Damage 10",
                new Vector2(250f, -65f));
            Button playerHeal = CreateButton(
                canvas.transform,
                "Player Heal 10",
                new Vector2(-125f, -135f));
            Button reset = CreateButton(
                canvas.transform,
                "Reset Battle",
                new Vector2(125f, -135f));

            var controllerObject = new GameObject("Core005HudDemoController");
            Core005HudDemoController controller =
                controllerObject.AddComponent<Core005HudDemoController>();

            var serializedController = new SerializedObject(controller);
            serializedController.FindProperty("playerHealthHud").objectReferenceValue = playerHud;
            serializedController.FindProperty("enemyHealthHud").objectReferenceValue = enemyHud;
            serializedController.FindProperty("cardDamageButton").objectReferenceValue = cardDamage;
            serializedController.FindProperty("projectileDamageButton").objectReferenceValue = projectileDamage;
            serializedController.FindProperty("playerDamageButton").objectReferenceValue = playerDamage;
            serializedController.FindProperty("playerHealButton").objectReferenceValue = playerHeal;
            serializedController.FindProperty("resetBattleButton").objectReferenceValue = reset;
            serializedController.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError(
                    "Failed to save the CORE-005 verification scene at "
                    + ScenePath
                    + ".");
                return;
            }

            AssetDatabase.SaveAssets();
            Selection.activeGameObject = controllerObject;

            Debug.Log("CORE-005 verification scene created at " + ScenePath + ".");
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
