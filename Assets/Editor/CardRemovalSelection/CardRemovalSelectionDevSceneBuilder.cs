using System;
using System.IO;
using Game.Cards;
using Game.Development;
using Game.UI.Rewards;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    public static class CardRemovalSelectionDevSceneBuilder
    {
        public const string ScenePath =
            "Assets/Scenes/Development/Dev_CardRemovalSelection.unity";

        private const string OverlayPrefabPath =
            "Assets/Prefabs/UI/CardRemovalOverlay.prefab";
        private static readonly string[] SampleCardIds =
        {
            BasicAttackCardCatalog.SlotCardId,
            "card.basic_defense",
            "card.basic_defense",
            "card.extra_draw",
            "card.extra_draw",
            "card.slow",
            "card.slow",
            "card.ignite",
            "card.ignite",
            "card.incendiary_round",
            "card.incendiary_round",
            "card.shield_bash",
            "card.shield_bash",
            "card.flame_shield",
            "card.fuel_injection",
            "card.snipe",
            "card.incinerate",
            "card.shield_throw",
            "card.titanium_shield",
            "card.ballistic_plate_upgrade"
        };

        [MenuItem("Game/Development/Build Card Removal Selection Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            GameObject overlayPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                OverlayPrefabPath);
            if (overlayPrefab == null
                || overlayPrefab.GetComponent<CardRemovalPanelPresenter>() == null)
            {
                throw new InvalidOperationException(
                    "Production card-removal overlay prefab is missing or invalid: "
                    + OverlayPrefabPath);
            }

            Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                NewSceneMode.Single);
            CardData[] sampleDeck = LoadSampleDeck();

            Camera camera = CreateCamera();
            Canvas canvas = CreateCanvas(camera);
            CreateEventSystem();

            GameObject overlay = PrefabUtility.InstantiatePrefab(
                overlayPrefab,
                canvas.transform) as GameObject;
            if (overlay == null)
            {
                throw new InvalidOperationException(
                    "Production card-removal overlay could not be instantiated.");
            }

            overlay.name = "CardRemovalOverlay";
            RectTransform overlayRect = overlay.GetComponent<RectTransform>();
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;

            GameObject controllerObject = new GameObject(
                "CardRemovalSelectionDevController");
            var controller =
                controllerObject.AddComponent<CardRemovalSelectionDevController>();
            if (!controller.Initialize(
                    overlay.GetComponent<CardRemovalPanelPresenter>(),
                    sampleDeck))
            {
                throw new InvalidOperationException(
                    "Card-removal development controller could not be initialized.");
            }

            string directory = Path.GetDirectoryName(ScenePath);
            if (!AssetDatabase.IsValidFolder(directory))
            {
                throw new InvalidOperationException(
                    "Development scene directory is missing: " + directory);
            }

            if (!EditorSceneManager.SaveScene(scene, ScenePath, false))
            {
                throw new InvalidOperationException(
                    "Card-removal development scene could not be saved.");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log(
                "[CardRemovalSelectionDevSceneBuilder] Ready: " + ScenePath);
        }

        private static CardData[] LoadSampleDeck()
        {
            var cards = new CardData[SampleCardIds.Length];
            for (int index = 0; index < SampleCardIds.Length; index++)
            {
                string id = SampleCardIds[index];
                cards[index] = WeaponBasicAttackContentBuilder.LoadCard(id);
                if (cards[index] == null)
                {
                    throw new InvalidOperationException(
                        "Sample card is missing: " + id);
                }
            }

            return cards;
        }

        private static Camera CreateCamera()
        {
            GameObject cameraObject = new GameObject("Main Camera");
            Camera camera = cameraObject.AddComponent<Camera>();
            cameraObject.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(7, 13, 21, 255);
            camera.orthographic = true;
            return camera;
        }

        private static Canvas CreateCanvas(Camera camera)
        {
            GameObject canvasObject = new GameObject(
                "Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 10f;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        private static void CreateEventSystem()
        {
            new GameObject(
                "EventSystem",
                typeof(EventSystem),
                typeof(InputSystemUIInputModule));
        }
    }
}
