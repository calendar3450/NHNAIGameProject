using System;
using System.Linq;
using Game.GameFlow;
using Game.Infrastructure;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    public static class FloorTransitionSceneSetup
    {
        public const string GameScenePath = "Assets/Scenes/Game.unity";
        public const string TutorialScenePath = "Assets/Scenes/Tutorial.unity";
        public const string WalkSheetPath =
            "Assets/Art/Sprites/Soldier/soldier_walk_side_sheet.png";

        private const string FontPath = "Assets/Art/Fonts/NanumGothic SDF.asset";
        private const string BalanceAssetPath =
            "Assets/ScriptableObjects/GameFlow/EndlessRunBalanceSettings.asset";
        private const string CanvasName = "FloorTransitionCanvas";

        [MenuItem("Tools/NHNAI/Apply Floor Transition Integration (Game + Tutorial)")]
        public static void Apply()
        {
            ConfigureScene(GameScenePath);
            ConfigureScene(TutorialScenePath);
            EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            Debug.Log("[FloorTransitionSceneSetup] Game과 Tutorial 층 전환 UI 배선 완료.");
        }

        private static void ConfigureScene(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            if (scene.isDirty)
            {
                throw new InvalidOperationException(
                    $"{scenePath} has unsaved changes. Save or discard them before applying the transition UI.");
            }

            FloorTransitionPresenter existing = UnityEngine.Object.FindFirstObjectByType<FloorTransitionPresenter>(
                FindObjectsInactive.Include);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            GameObject staleRoot = GameObject.Find(CanvasName);
            if (staleRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(staleRoot);
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath)
                ?? throw new InvalidOperationException($"Missing font asset: {FontPath}");
            Sprite[] walkFrames = AssetDatabase.LoadAllAssetsAtPath(WalkSheetPath)
                .OfType<Sprite>()
                .OrderBy(sprite => sprite.name, StringComparer.Ordinal)
                .ToArray();
            if (walkFrames.Length < 2)
            {
                throw new InvalidOperationException($"Walking sheet needs at least two frames: {WalkSheetPath}");
            }

            CreateTransitionCanvas(font, walkFrames);
            if (scenePath == TutorialScenePath)
            {
                ConfigureTutorialRunFlow();
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, scenePath, false))
            {
                throw new InvalidOperationException($"Could not save transition UI scene: {scenePath}");
            }
        }

        private static void ConfigureTutorialRunFlow()
        {
            Transform systems = (GameObject.Find("Systems") ?? GameObject.Find("SystemsRoot"))?.transform;
            TimeScaleController timeScale = UnityEngine.Object.FindFirstObjectByType<TimeScaleController>();
            EndlessRunBalanceSettings balance =
                AssetDatabase.LoadAssetAtPath<EndlessRunBalanceSettings>(BalanceAssetPath);
            if (systems == null || timeScale == null || balance == null)
            {
                throw new InvalidOperationException(
                    "Tutorial scene is missing Systems, TimeScaleController, or EndlessRunBalanceSettings.");
            }

            EndlessRunFlowController flow =
                UnityEngine.Object.FindFirstObjectByType<EndlessRunFlowController>(FindObjectsInactive.Include);
            if (flow == null)
            {
                var flowObject = new GameObject("EndlessRunFlowController");
                flowObject.transform.SetParent(systems, false);
                flow = flowObject.AddComponent<EndlessRunFlowController>();
            }

            var serialized = new SerializedObject(flow);
            serialized.FindProperty("_balanceSettings").objectReferenceValue = balance;
            serialized.FindProperty("_timeScaleController").objectReferenceValue = timeScale;
            serialized.FindProperty("_beginAtTutorialFloorOnAwake").boolValue = true;
            serialized.FindProperty("_commitPlayableFloorOnAwake").boolValue = true;
            serialized.FindProperty("_trackActiveTime").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateTransitionCanvas(TMP_FontAsset font, Sprite[] walkFrames)
        {
            var canvasObject = new GameObject(
                CanvasName,
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32000;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            FloorTransitionPresenter presenter = canvasObject.AddComponent<FloorTransitionPresenter>();
            GameObject travel = CreateFullscreen("TravelOverlay", canvasObject.transform);
            CanvasGroup travelGroup = travel.AddComponent<CanvasGroup>();
            Image background = travel.AddComponent<Image>();
            background.color = new Color(0.015f, 0.025f, 0.04f, 1f);

            TMP_Text travelText = CreateText(
                "TravelText",
                travel.transform,
                font,
                "다음 층으로...",
                28f,
                new Vector2(320f, 56f));
            SetBottomRight(travelText.rectTransform, new Vector2(-108f, 32f));
            travelText.alignment = TextAlignmentOptions.MidlineRight;

            Image walking = CreateImage(
                "WalkingPlayer",
                travel.transform,
                walkFrames[0],
                new Vector2(72f, 72f));
            SetBottomRight(walking.rectTransform, new Vector2(-24f, 24f));
            walking.preserveAspect = true;

            GameObject titleRoot = CreateFullscreen("FloorTitleOverlay", canvasObject.transform);
            CanvasGroup titleGroup = titleRoot.AddComponent<CanvasGroup>();
            TMP_Text floorTitle = CreateText(
                "FloorTitle",
                titleRoot.transform,
                font,
                "1층",
                82f,
                new Vector2(800f, 140f));
            floorTitle.rectTransform.anchoredPosition = new Vector2(0f, 170f);
            floorTitle.fontStyle = FontStyles.Bold;
            floorTitle.color = new Color(0.88f, 0.97f, 1f);

            var serialized = new SerializedObject(presenter);
            SetReference(serialized, "_travelGroup", travelGroup);
            SetReference(serialized, "_travelText", travelText);
            SetReference(serialized, "_walkingImage", walking);
            SetSpriteArray(serialized.FindProperty("_walkingFrames"), walkFrames);
            SetReference(serialized, "_floorTitleGroup", titleGroup);
            SetReference(serialized, "_floorTitleText", floorTitle);
            serialized.FindProperty("_walkFramesPerSecond").floatValue = 6f;
            serialized.FindProperty("_travelFadeSeconds").floatValue = 0.6f;
            serialized.FindProperty("_minimumTravelSeconds").floatValue = 2.1f;
            serialized.FindProperty("_floorTitleFadeInSeconds").floatValue = 0.2f;
            serialized.FindProperty("_floorTitleHoldSeconds").floatValue = 1f;
            serialized.FindProperty("_floorTitleFadeOutSeconds").floatValue = 0.6f;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            travelGroup.alpha = 0f;
            travelGroup.blocksRaycasts = false;
            travelGroup.interactable = false;
            titleGroup.alpha = 0f;
            titleGroup.blocksRaycasts = false;
            titleGroup.interactable = false;
            travel.SetActive(false);
            titleRoot.SetActive(false);
        }

        private static GameObject CreateFullscreen(string name, Transform parent)
        {
            var gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            gameObject.transform.SetParent(parent, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return gameObject;
        }

        private static TMP_Text CreateText(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string value,
            float fontSize,
            Vector2 size)
        {
            var gameObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            gameObject.transform.SetParent(parent, false);
            TMP_Text text = gameObject.GetComponent<TMP_Text>();
            text.font = font;
            text.text = value;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
            return text;
        }

        private static Image CreateImage(string name, Transform parent, Sprite sprite, Vector2 size)
        {
            var gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gameObject.transform.SetParent(parent, false);
            Image image = gameObject.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
            return image;
        }

        private static void SetBottomRight(RectTransform rect, Vector2 inset)
        {
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = inset;
        }

        private static void SetReference(SerializedObject serialized, string name, UnityEngine.Object value)
        {
            serialized.FindProperty(name).objectReferenceValue = value;
        }

        private static void SetSpriteArray(SerializedProperty property, Sprite[] sprites)
        {
            property.arraySize = sprites.Length;
            for (int index = 0; index < sprites.Length; index++)
            {
                property.GetArrayElementAtIndex(index).objectReferenceValue = sprites[index];
            }
        }
    }
}
