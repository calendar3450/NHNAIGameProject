using System;
using System.Linq;
using Game.ActionMode;
using Game.GameFlow;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    public static class EndlessFloorTransitionValidationSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Dev_EndlessFloorTransition.unity";
        private const string BalanceAssetPath =
            "Assets/ScriptableObjects/GameFlow/EndlessRunBalanceSettings.asset";
        private const string FontPath = "Assets/Art/Fonts/NanumGothic SDF.asset";
        private const string WalkSheetPath = "Assets/Art/Sprites/Soldier/soldier_walk_side_sheet.png";
        private const string PlayerSheetPath = "Assets/Art/Sprites/Soldier/soldier_idle_side_sheet.png";

        [MenuItem("Tools/NHNAI/Create Endless Floor Transition Validation Scene")]
        public static void Build()
        {
            EndlessRunBalanceSettings balance =
                AssetDatabase.LoadAssetAtPath<EndlessRunBalanceSettings>(BalanceAssetPath)
                ?? throw new InvalidOperationException($"Missing balance asset: {BalanceAssetPath}");
            Sprite[] walkFrames = LoadFrames(WalkSheetPath);
            Sprite[] playerFrames = LoadFrames(PlayerSheetPath);
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath)
                ?? throw new InvalidOperationException($"Missing font asset: {FontPath}");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera();
            CreateBackdrop();
            FloorTransitionPresenter presenter = CreateTransitionCanvas(font, walkFrames);
            CreateValidationWorld(balance, presenter, font, playerFrames);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new InvalidOperationException($"Could not save validation scene: {ScenePath}");
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[EndlessFloorTransitionValidationSceneBuilder] Created {ScenePath}");
        }

        private static void CreateCamera()
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 6f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.03f, 0.045f);
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
        }

        private static void CreateBackdrop()
        {
            var backdrop = new GameObject("ValidationFloor");
            var renderer = backdrop.AddComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            renderer.color = new Color(0.12f, 0.15f, 0.18f);
            renderer.sortingOrder = -10;
            backdrop.transform.localScale = new Vector3(18f, 10f, 1f);
        }

        private static FloorTransitionPresenter CreateTransitionCanvas(TMP_FontAsset font, Sprite[] walkFrames)
        {
            GameObject canvasObject = CreateCanvas("FloorTransitionCanvas", 32000);
            var presenter = canvasObject.AddComponent<FloorTransitionPresenter>();

            GameObject travel = CreateFullscreen("TravelOverlay", canvasObject.transform);
            var travelGroup = travel.AddComponent<CanvasGroup>();
            Image background = travel.AddComponent<Image>();
            background.color = new Color(0.015f, 0.025f, 0.04f, 1f);

            TMP_Text travelText = CreateText(
                "TravelText",
                travel.transform,
                font,
                "다음 층으로...",
                28f,
                Vector2.zero,
                new Vector2(320f, 56f));
            SetBottomRight(travelText.rectTransform, new Vector2(-108f, 32f));
            travelText.alignment = TextAlignmentOptions.MidlineRight;
            Image walking = CreateImage(
                "WalkingPlayer",
                travel.transform,
                walkFrames[0],
                Vector2.zero,
                new Vector2(72f, 72f));
            SetBottomRight(walking.rectTransform, new Vector2(-24f, 24f));
            walking.preserveAspect = true;

            GameObject titleRoot = CreateFullscreen("FloorTitleOverlay", canvasObject.transform);
            var titleGroup = titleRoot.AddComponent<CanvasGroup>();
            TMP_Text floorTitle = CreateText(
                "FloorTitle",
                titleRoot.transform,
                font,
                "1층",
                82f,
                new Vector2(0f, 170f),
                new Vector2(800f, 140f));
            floorTitle.fontStyle = FontStyles.Bold;
            floorTitle.color = new Color(0.88f, 0.97f, 1f);

            var serialized = new SerializedObject(presenter);
            SetReference(serialized, "_travelGroup", travelGroup);
            SetReference(serialized, "_travelText", travelText);
            SetReference(serialized, "_walkingImage", walking);
            SetSpriteArray(serialized.FindProperty("_walkingFrames"), walkFrames);
            SetReference(serialized, "_floorTitleGroup", titleGroup);
            SetReference(serialized, "_floorTitleText", floorTitle);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return presenter;
        }

        private static void CreateValidationWorld(
            EndlessRunBalanceSettings balance,
            FloorTransitionPresenter presenter,
            TMP_FontAsset font,
            Sprite[] playerFrames)
        {
            var player = new GameObject("ValidationPlayer");
            player.transform.position = new Vector3(-4f, 0f, 0f);
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            player.AddComponent<CircleCollider2D>().radius = 0.35f;
            var binder = player.AddComponent<CombatantBinder>();
            var playerRenderer = player.AddComponent<SpriteRenderer>();
            playerRenderer.sprite = playerFrames[0];
            playerRenderer.sortingOrder = 10;
            player.transform.localScale = Vector3.one * 2.4f;

            var portalObject = new GameObject("ValidationFloorPortal");
            portalObject.transform.position = new Vector3(4f, 0f, 0f);
            var portalCollider = portalObject.AddComponent<CircleCollider2D>();
            portalCollider.radius = 0.75f;
            portalCollider.isTrigger = true;
            var portalRenderer = portalObject.AddComponent<SpriteRenderer>();
            portalRenderer.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            portalRenderer.color = new Color(0.2f, 1f, 0.82f);
            portalRenderer.sortingOrder = 2;
            portalObject.transform.localScale = Vector3.one * 2.5f;
            var portal = portalObject.AddComponent<FloorPortal>();

            GameObject hudCanvas = CreateCanvas("ValidationHUD", 10);
            TMP_Text instructions = CreateText(
                "Instructions",
                hudCanvas.transform,
                font,
                "WASD로 청록색 포털에 들어가 층 전환을 검증하세요",
                30f,
                new Vector2(0f, 270f),
                new Vector2(1200f, 80f));
            instructions.color = new Color(0.82f, 0.9f, 0.94f);
            TMP_Text score = CreateText(
                "ScoreSummary",
                hudCanvas.transform,
                font,
                string.Empty,
                28f,
                new Vector2(-560f, 190f),
                new Vector2(520f, 220f));
            score.alignment = TextAlignmentOptions.TopLeft;

            var controller = new GameObject("FloorTransitionValidationController")
                .AddComponent<FloorTransitionValidationController>();
            var serialized = new SerializedObject(controller);
            SetReference(serialized, "_balanceSettings", balance);
            SetReference(serialized, "_portal", portal);
            SetReference(serialized, "_playerBinder", binder);
            SetReference(serialized, "_playerBody", body);
            SetReference(serialized, "_playerRenderer", playerRenderer);
            SetSpriteArray(serialized.FindProperty("_walkFrames"), playerFrames);
            SetReference(serialized, "_scoreSummary", score);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            _ = presenter;
        }

        private static GameObject CreateCanvas(string name, int sortingOrder)
        {
            var canvasObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvasObject;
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
            float size,
            Vector2 position,
            Vector2 dimensions)
        {
            var gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            gameObject.transform.SetParent(parent, false);
            TMP_Text text = gameObject.GetComponent<TMP_Text>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;
            return text;
        }

        private static Image CreateImage(
            string name,
            Transform parent,
            Sprite sprite,
            Vector2 position,
            Vector2 dimensions)
        {
            var gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gameObject.transform.SetParent(parent, false);
            Image image = gameObject.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;
            return image;
        }

        private static void SetBottomRight(RectTransform rect, Vector2 inset)
        {
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = inset;
        }

        private static Sprite[] LoadFrames(string path)
        {
            AssetDatabase.ImportAsset(path);
            Sprite[] frames = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .OrderBy(sprite => sprite.name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            return frames.Length > 0
                ? frames
                : throw new InvalidOperationException($"No sprite frames found: {path}");
        }

        private static void SetReference(SerializedObject serialized, string propertyName, UnityEngine.Object value)
        {
            serialized.FindProperty(propertyName).objectReferenceValue = value;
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
