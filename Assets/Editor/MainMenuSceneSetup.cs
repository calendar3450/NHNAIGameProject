using System.Collections.Generic;
using System.Reflection;
using Game.GameFlow;
using TMPro;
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
    /// 메인 메뉴(타이틀) 씬을 자동 구성한다 (TECH 27.2 — Editor Script 방식).
    /// 구성: 배경 + 타이틀 + 게임 시작·종료 버튼. '게임 시작'은 Tutorial을 로드해
    /// 새 런을 시작하고(튜토리얼 완료 유저는 Game으로 바로), 게임 오버 패널의
    /// '메인 메뉴' 버튼이 이 씬으로 돌아온다.
    /// 생성한 씬은 빌드 설정에도 등록해 이름 기반 씬 로드가 동작하게 한다. 멱등이다.
    /// </summary>
    public static class MainMenuSceneSetup
    {
        public const string ScenePath = "Assets/Scenes/MainMenu.unity";
        private const string KoreanFontAssetPath = "Assets/Art/Fonts/NanumGothic SDF.asset";

        [MenuItem("Game/Setup/15. Create MainMenu Scene", false, 1015)]
        public static void CreateMainMenuScene()
        {
            Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Camera camera = Camera.main;
            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.04f, 0.05f, 0.07f, 1f);
            }

            var uiRoot = new GameObject("UI");

            // UI 클릭에 필수 — 없으면 모든 UI 입력이 무시된다
            var eventSystemGo = new GameObject(
                "EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystemGo.transform.SetParent(uiRoot.transform, false);
            var inputModule = eventSystemGo.GetComponent<InputSystemUIInputModule>();
            inputModule.AssignDefaultActions();
            EditorUtility.SetDirty(inputModule);

            GameObject canvasGo = CreateCanvas(uiRoot.transform);
            CreateBackground(canvasGo.transform);

            TMP_Text title = CreateTmpText(
                canvasGo, "TitleText", new Vector2(0f, 160f), "NHN AI Game Project");
            title.rectTransform.sizeDelta = new Vector2(1200f, 110f);
            title.fontSize = 72f;
            title.color = new Color(0.92f, 0.86f, 0.72f, 1f);

            TMP_Text subtitle = CreateTmpText(
                canvasGo, "SubtitleText", new Vector2(0f, 84f), "로그라이크 액션");
            subtitle.rectTransform.sizeDelta = new Vector2(800f, 44f);
            subtitle.fontSize = 28f;
            subtitle.color = new Color(0.62f, 0.60f, 0.55f, 1f);

            Button startButton = CreateButton(canvasGo.transform, "게임 시작", new Vector2(0f, -60f));
            Button quitButton = CreateButton(canvasGo.transform, "종료", new Vector2(0f, -130f));

            var controllerGo = new GameObject("MainMenuController");
            controllerGo.transform.SetParent(uiRoot.transform, false);
            var controller = controllerGo.AddComponent<MainMenuController>();
            SetPrivateField(controller, "_startButton", startButton);
            SetPrivateField(controller, "_quitButton", quitButton);

            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterSceneInBuildSettings(ScenePath);

            bool wiringValid = CheckField(controller, "_startButton")
                & CheckField(controller, "_quitButton");
            if (wiringValid)
            {
                Debug.Log($"[MainMenuSceneSetup] {ScenePath} 생성 완료 — Play로 검증하세요 (게임 시작 → Tutorial 로드)");
            }
            else
            {
                Debug.LogError("[MainMenuSceneSetup] 배선 검증 실패 — 위 로그를 확인하세요");
            }
        }

        private static GameObject CreateCanvas(Transform parent)
        {
            var canvasGo = new GameObject("MainMenuCanvas");
            canvasGo.transform.SetParent(parent, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            return canvasGo;
        }

        private static void CreateBackground(Transform parent)
        {
            var backgroundGo = new GameObject(
                "Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            backgroundGo.transform.SetParent(parent, false);
            var rect = backgroundGo.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = backgroundGo.GetComponent<Image>();
            image.color = new Color(0.05f, 0.06f, 0.09f, 1f);
            image.raycastTarget = false;
        }

        private static TMP_Text CreateTmpText(
            GameObject parent, string name, Vector2 anchoredPosition, string value)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var text = go.AddComponent<TextMeshProUGUI>();
            var koreanFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(KoreanFontAssetPath);
            if (koreanFont != null)
            {
                text.font = koreanFont;   // 한글 지원 폰트 명시 지정
            }

            text.text = value;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;

            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            return text;
        }

        private static Button CreateButton(Transform parent, string caption, Vector2 anchoredPosition)
        {
            var go = new GameObject(
                caption.Replace(" ", string.Empty) + "Button",
                typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(260f, 56f);

            var image = go.GetComponent<Image>();
            image.color = new Color(0.20f, 0.34f, 0.58f, 1f);
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            labelGo.transform.SetParent(go.transform, false);
            var labelRect = labelGo.GetComponent<RectTransform>();
            labelRect.sizeDelta = new Vector2(250f, 50f);
            var label = labelGo.GetComponent<Text>();
            label.font = KoreanFontUtility.LoadLegacyKoreanFont();
            label.fontSize = 22;
            label.text = caption;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            return button;
        }

        /// <summary>씬을 빌드 설정에 등록한다 (이미 있으면 유지) — 이름 기반 씬 로드용.</summary>
        private static void RegisterSceneInBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == scenePath)
                {
                    scenes[i].enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                    return;
                }
            }

            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log($"[MainMenuSceneSetup] 빌드 설정에 씬 등록: {scenePath}");
        }

        private static void SetPrivateField(Component component, string fieldName, object value)
        {
            FieldInfo field = component.GetType().GetField(
                fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field == null)
            {
                Debug.LogError($"[MainMenuSceneSetup] {component.GetType().Name}에 {fieldName} 필드가 없습니다", component);
                return;
            }

            field.SetValue(component, value);
            EditorUtility.SetDirty(component);
        }

        private static bool CheckField(Component component, string fieldName)
        {
            FieldInfo field = component.GetType().GetField(
                fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            object value = field?.GetValue(component);
            bool isSet = value is Object unityObject ? unityObject != null : value != null;
            if (!isSet)
            {
                Debug.LogError($"[MainMenuSceneSetup] 배선 누락: {component.GetType().Name}.{fieldName}", component);
            }

            return isSet;
        }
    }
}
