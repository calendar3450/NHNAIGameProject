using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Battle;
using Game.GameFlow;
using Game.Infrastructure;
using Game.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// 일시정지 메뉴 배선 패처 — HUD 캔버스에 일시정지 패널(오버레이 + 계속하기·메인
    /// 메뉴 버튼)을 만들고 PauseMenuController를 배선한다. TutorialScenePatcher와 같은
    /// 델타 전용 패처 — 기존 오브젝트는 재생성하지 않으며, 반복 실행해도 안전하다(멱등).
    /// 배포 씬(Tutorial·Game)과 개발 원본(Dev_Integration)을 한 번에 패치한다.
    /// </summary>
    public static class PauseMenuSceneSetup
    {
        private const string TutorialScenePath = "Assets/Scenes/Tutorial.unity";
        private const string GameScenePath = "Assets/Scenes/Game.unity";
        private const string IntegrationScenePath =
            "Assets/Scenes/Development/Dev_Integration.unity";

        private const string KoreanFontAssetPath = "Assets/Art/Fonts/NanumGothic SDF.asset";
        private const string InputActionsAssetPath =
            "Assets/Settings/Input/GameControls.inputactions";
        private const string PanelName = "PauseMenuPanel";
        private const string ControllerName = "PauseMenuController";

        [MenuItem("Game/Setup/18. Add Pause Menu (Tutorial + Game + Integration)")]
        public static void PatchAllScenes()
        {
            PatchScene(TutorialScenePath);
            PatchScene(GameScenePath);
            PatchScene(IntegrationScenePath);
        }

        /// <summary>배치 실행용 진입점 (-executeMethod).</summary>
        public static void PatchAllScenesBatch()
        {
            PatchAllScenes();
        }

        private static void PatchScene(string scenePath)
        {
            Scene scene = OpenScene(scenePath);

            GameObject hudCanvas = FindSingle<ActionHudPresenter>(scene).gameObject;
            TimeScaleController timeScale = FindSingle<TimeScaleController>(scene);
            ActionBattleController battle = FindSingle<ActionBattleController>(scene);
            InputActionAsset inputActions = ResolveInputActions(scene);

            PauseMenuPanelPresenter panel = EnsurePanel(hudCanvas);
            PauseMenuController controller = EnsureController(scene);
            SetPrivateField(controller, "_timeScale", timeScale);
            SetPrivateField(controller, "_panel", panel);
            SetPrivateField(controller, "_inputActions", inputActions);
            SetPrivateField(controller, "_battle", battle);

            SaveScene(scene, scenePath);
            Debug.Log($"[PauseMenuSceneSetup] {scenePath} 일시정지 메뉴 배선 완료 "
                + "(ESC·포커스 손실 → 계속하기/메인 메뉴)");
        }

        /// <summary>
        /// BattleModeController가 실제로 쓰는 입력 에셋을 그대로 읽는다 — 일시정지가
        /// 다른 에셋을 꺼봐야 소용이 없다. 못 찾으면 표준 경로에서 로드한다.
        /// </summary>
        private static InputActionAsset ResolveInputActions(Scene scene)
        {
            List<BattleModeController> modes = FindComponents<BattleModeController>(scene);
            if (modes.Count == 1)
            {
                FieldInfo field = typeof(BattleModeController).GetField(
                    "_inputActions", BindingFlags.Instance | BindingFlags.NonPublic);
                if (field?.GetValue(modes[0]) is InputActionAsset wired && wired != null)
                {
                    return wired;
                }
            }

            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsAssetPath);
            if (asset == null)
            {
                throw new InvalidOperationException(
                    "Missing input actions asset: " + InputActionsAssetPath);
            }

            return asset;
        }

        /// <summary>일시정지 패널: 반투명 오버레이 + 타이틀 + 계속하기·메인 메뉴 버튼.</summary>
        private static PauseMenuPanelPresenter EnsurePanel(GameObject hudCanvas)
        {
            Transform stale = hudCanvas.transform.Find(PanelName);
            if (stale != null)
            {
                UnityEngine.Object.DestroyImmediate(stale.gameObject);
            }

            GameObject panel = CreateUiObject(PanelName, hudCanvas.transform);
            panel.transform.SetAsLastSibling();
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            // 뒤의 멈춘 화면이 살짝 비치는 선에서 최대한 어둡게 — 밝은 카드 UI 위에서도
            // 패널이 또렷이 읽혀야 한다 (PauseMenuPanelPresenter.MinOverlayAlpha와 동일 값).
            // raycastTarget이 아래 HUD·카드 UI로의 클릭을 막는다.
            var overlay = panel.AddComponent<Image>();
            overlay.color = new Color(0.03f, 0.04f, 0.08f, 0.88f);

            TMP_FontAsset koreanFont =
                AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(KoreanFontAssetPath);
            TMP_Text title = CreateTmpText(panel.transform, "PauseTitle", koreanFont,
                new Vector2(0f, 110f), new Vector2(800f, 80f), 56f, "일시정지");
            title.color = new Color(0.93f, 0.90f, 0.82f, 1f);

            TMP_Text subtitle = CreateTmpText(panel.transform, "PauseSubtitle", koreanFont,
                new Vector2(0f, 56f), new Vector2(800f, 36f), 22f, "ESC 키로도 계속할 수 있습니다");
            subtitle.color = new Color(0.68f, 0.66f, 0.62f, 1f);

            Button resumeButton = CreateLegacyButton(panel.transform, "계속하기", new Vector2(0f, -20f));
            Button mainMenuButton = CreateLegacyButton(panel.transform, "메인 메뉴", new Vector2(0f, -90f));

            var presenter = panel.AddComponent<PauseMenuPanelPresenter>();
            SetPrivateField(presenter, "_resumeButton", resumeButton);
            SetPrivateField(presenter, "_mainMenuButton", mainMenuButton);

            panel.SetActive(false);
            return presenter;
        }

        private static PauseMenuController EnsureController(Scene scene)
        {
            List<PauseMenuController> found = FindComponents<PauseMenuController>(scene);
            if (found.Count > 1)
            {
                throw new InvalidOperationException(
                    $"Expected at most one PauseMenuController, found {found.Count}.");
            }

            if (found.Count == 1)
            {
                return found[0];
            }

            var controllerGo = new GameObject(ControllerName);
            SceneManager.MoveGameObjectToScene(controllerGo, scene);
            return controllerGo.AddComponent<PauseMenuController>();
        }

        private static TMP_Text CreateTmpText(
            Transform parent,
            string name,
            TMP_FontAsset koreanFont,
            Vector2 anchoredPosition,
            Vector2 size,
            float fontSize,
            string value)
        {
            GameObject go = CreateUiObject(name, parent);
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;

            var text = go.AddComponent<TextMeshProUGUI>();
            if (koreanFont != null)
            {
                text.font = koreanFont;   // 한글 지원 폰트 명시 지정
            }

            text.text = value;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }

        private static Button CreateLegacyButton(Transform parent, string caption, Vector2 anchoredPosition)
        {
            var go = new GameObject(caption.Replace(" ", string.Empty) + "Button",
                typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.layer = LayerMask.NameToLayer("UI");
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(220f, 52f);

            var image = go.GetComponent<Image>();
            image.color = new Color(0.20f, 0.34f, 0.58f, 1f);
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;

            var labelGo = new GameObject("Label",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            labelGo.transform.SetParent(go.transform, false);
            labelGo.layer = LayerMask.NameToLayer("UI");
            var labelRect = labelGo.GetComponent<RectTransform>();
            labelRect.anchoredPosition = Vector2.zero;
            labelRect.sizeDelta = new Vector2(210f, 48f);

            var label = labelGo.GetComponent<Text>();
            label.font = KoreanFontUtility.LoadLegacyKoreanFont();
            label.fontSize = 20;
            label.text = caption;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.raycastTarget = false;
            return button;
        }

        private static GameObject CreateUiObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, worldPositionStays: false);
            go.layer = LayerMask.NameToLayer("UI");
            return go;
        }

        private static Scene OpenScene(string scenePath)
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.path == scenePath)
            {
                return active;
            }

            return EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        }

        private static void SaveScene(Scene scene, string scenePath)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, scenePath, false))
            {
                throw new InvalidOperationException(
                    $"Could not save the patched scene: {scenePath}");
            }
        }

        private static List<T> FindComponents<T>(Scene scene) where T : Component
        {
            var result = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                result.AddRange(root.GetComponentsInChildren<T>(true));
            }

            return result;
        }

        private static T FindSingle<T>(Scene scene) where T : Component
        {
            List<T> matches = FindComponents<T>(scene);
            if (matches.Count != 1)
            {
                throw new InvalidOperationException(
                    $"Expected one {typeof(T).Name}, found {matches.Count} in {scene.path}.");
            }

            return matches[0];
        }

        /// <summary>
        /// [SerializeField] private 필드에 직접 대입하고 dirty 표시한다.
        /// SerializedObject 방식은 씬 전환 직후 에셋 참조가 조용히 null로 저장되는 문제가 있어 사용하지 않는다.
        /// </summary>
        private static void SetPrivateField(Component component, string fieldName, object value)
        {
            FieldInfo field = component.GetType().GetField(
                fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null)
            {
                throw new InvalidOperationException(
                    $"{component.GetType().Name} has no field '{fieldName}'.");
            }

            field.SetValue(component, value);
            EditorUtility.SetDirty(component);
        }
    }
}
