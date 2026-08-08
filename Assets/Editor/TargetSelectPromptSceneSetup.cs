using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Battle;
using Game.GameFlow;
using Game.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// 전투 힌트 UI를 Game·Tutorial 씬에 배선한다.
    /// - 대상 선택 배너(TargetSelectPromptView): 상단 TARGET SELECT 라벨 + 하단 리본(ESC 키캡)
    /// - 액션 모드 힌트 리본(ActionModeHintView): TAB 키캡 + 상태 문구
    /// - PauseMenuController._battleMode: 대상 선택 중 ESC가 일시정지로 새지 않게 배선
    /// 각각 BattleModeController의 필드에 리플렉션으로 주입한다.
    /// 멱등 — 다시 실행하면 기존 오브젝트를 지우고 새로 구성한다.
    /// </summary>
    public static class TargetSelectPromptSceneSetup
    {
        public const string MenuPath =
            "Game/Setup/23. Patch Battle Hint UI (Game + Tutorial)";

        private const string PromptName = "TargetSelectPrompt";
        private const string ActionHintName = "ActionModeHint";
        private const string PauseMenuPanelName = "PauseMenuPanel";
        private const string KoreanFontAssetPath =
            "Assets/Art/Fonts/NanumGothic SDF.asset";
        private const string RoundedSpritePath = "UI/Skin/UISprite.psd";

        private static readonly Color AccentColor =
            new Color(0.910f, 0.706f, 0.290f, 1f);          // #E8B44A
        private static readonly Color MessageColor =
            new Color(0.937f, 0.910f, 0.855f, 1f);          // #EFE8DA
        private static readonly Color SubduedColor =
            new Color(0.541f, 0.514f, 0.471f, 1f);          // #8A8378
        private static readonly Color OrnamentColor =
            new Color(0.353f, 0.329f, 0.294f, 1f);          // #5A544B
        private static readonly Color RibbonBorderColor =
            new Color(0.247f, 0.227f, 0.200f, 1f);          // #3F3A33
        private static readonly Color RibbonFillColor =
            new Color(0.028f, 0.025f, 0.020f, 0.88f);
        private static readonly Color KeycapBorderColor =
            new Color(0.420f, 0.396f, 0.361f, 1f);          // #6B655C
        private static readonly Color KeycapFillColor =
            new Color(0.078f, 0.071f, 0.059f, 1f);
        private static readonly Color KeycapTextColor =
            new Color(0.812f, 0.784f, 0.741f, 1f);          // #CFC8BD

        private static readonly string[] ScenePaths =
        {
            "Assets/Scenes/Game.unity",
            "Assets/Scenes/Tutorial.unity",
        };

        [MenuItem(MenuPath, false, 1023)]
        public static void Patch()
        {
            EnsureNoDirtyLoadedScenes();
            foreach (string scenePath in ScenePaths)
            {
                PatchScene(scenePath);
            }

            Debug.Log(
                "[TargetSelectPromptSceneSetup] 전투 힌트 UI 배선 완료 "
                + "(대상 선택 배너 + 액션 힌트 리본 + ESC 일시정지 가드) — "
                + string.Join(", ", ScenePaths));
        }

        /// <summary>-executeMethod 배치 진입점.</summary>
        public static void PatchBatch()
        {
            Patch();
        }

        private static void PatchScene(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(
                scenePath, OpenSceneMode.Single);
            BattleModeController controller =
                FindSingle<BattleModeController>(scene);
            GameObject hudCanvas =
                FindSingle<ActionHudPresenter>(scene).gameObject;

            // 멱등: 기존 오브젝트는 지우고 새로 만든다
            DestroyStaleChild(hudCanvas, PromptName);
            DestroyStaleChild(hudCanvas, ActionHintName);

            TargetSelectPromptView promptView = BuildPrompt(hudCanvas);
            SetPrivateField(controller, "_targetPrompt", promptView);

            ActionModeHintView actionHintView = BuildActionHint(hudCanvas);
            SetPrivateField(controller, "_actionHint", actionHintView);

            WirePauseMenuGuard(scene, controller);

            EditorUtility.SetDirty(promptView);
            EditorUtility.SetDirty(actionHintView);
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, scenePath, false))
            {
                throw new InvalidOperationException(
                    "Could not save target select prompt wiring: " + scenePath);
            }
        }

        private static TargetSelectPromptView BuildPrompt(GameObject hudCanvas)
        {
            TMP_FontAsset koreanFont =
                AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(KoreanFontAssetPath);
            Sprite rounded =
                AssetDatabase.GetBuiltinExtraResource<Sprite>(RoundedSpritePath);

            GameObject promptGo = CreateUiObject(PromptName, hudCanvas.transform);
            Stretch(promptGo, Vector2.zero, Vector2.zero);
            // 일시정지 오버레이(PauseMenuPanel)보다는 아래에 깔린다
            promptGo.transform.SetAsLastSibling();
            Transform pausePanel = hudCanvas.transform.Find(PauseMenuPanelName);
            if (pausePanel != null)
            {
                promptGo.transform.SetSiblingIndex(pausePanel.GetSiblingIndex());
            }

            var canvasGroup = promptGo.AddComponent<CanvasGroup>();
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            // ── 상단 TARGET SELECT 라벨 ──
            GameObject topLabel = CreateUiObject("TopLabel", promptGo.transform);
            SetRect(topLabel, new Vector2(0.5f, 1f), new Vector2(0f, -46f),
                new Vector2(460f, 36f));

            GameObject labelBackground =
                CreateUiObject("LabelBackground", topLabel.transform);
            SetRect(labelBackground, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(280f, 34f));
            AddSlicedImage(labelBackground, rounded, new Color(0f, 0f, 0f, 0.60f));

            CreateAccentLine(topLabel.transform, "LeftAccent", -196f);
            CreateAccentLine(topLabel.transform, "RightAccent", 196f);

            TMP_Text labelText = CreateTmpText(topLabel.transform, "LabelText",
                koreanFont, Vector2.zero, new Vector2(280f, 34f),
                20f, "TARGET SELECT", AccentColor);
            labelText.characterSpacing = 14f;

            // ── 하단 안내 리본 ──
            GameObject ribbon = CreateUiObject("Ribbon", promptGo.transform);
            SetRect(ribbon, new Vector2(0.5f, 0f), new Vector2(0f, 52f),
                new Vector2(460f, 46f));

            GameObject border = CreateUiObject("Border", ribbon.transform);
            Stretch(border, Vector2.zero, Vector2.zero);
            AddSlicedImage(border, rounded, RibbonBorderColor);

            GameObject fill = CreateUiObject("Fill", ribbon.transform);
            Stretch(fill, new Vector2(2f, 2f), new Vector2(-2f, -2f));
            AddSlicedImage(fill, rounded, RibbonFillColor);

            CreateTmpText(ribbon.transform, "LeftDiamond", koreanFont,
                new Vector2(-196f, 0f), new Vector2(30f, 30f),
                13f, "◆", OrnamentColor);
            CreateTmpText(ribbon.transform, "RightDiamond", koreanFont,
                new Vector2(196f, 0f), new Vector2(30f, 30f),
                13f, "◆", OrnamentColor);
            CreateTmpText(ribbon.transform, "MessageText", koreanFont,
                new Vector2(-60f, 1f), new Vector2(240f, 40f),
                22f, "대상을 선택하세요", MessageColor);
            CreateTmpText(ribbon.transform, "CancelText", koreanFont,
                new Vector2(152f, 1f), new Vector2(70f, 36f),
                17f, "취소", SubduedColor);

            GameObject keycap = CreateUiObject("EscKeycap", ribbon.transform);
            SetRect(keycap, new Vector2(0.5f, 0.5f), new Vector2(100f, 0f),
                new Vector2(46f, 26f));
            GameObject keycapBorder =
                CreateUiObject("KeycapBorder", keycap.transform);
            Stretch(keycapBorder, Vector2.zero, Vector2.zero);
            AddSlicedImage(keycapBorder, rounded, KeycapBorderColor);
            GameObject keycapFill = CreateUiObject("KeycapFill", keycap.transform);
            Stretch(keycapFill, new Vector2(1.5f, 1.5f), new Vector2(-1.5f, -1.5f));
            AddSlicedImage(keycapFill, rounded, KeycapFillColor);
            CreateTmpText(keycap.transform, "KeycapText", koreanFont,
                new Vector2(0f, 1f), new Vector2(46f, 24f),
                13f, "ESC", KeycapTextColor);

            var view = promptGo.AddComponent<TargetSelectPromptView>();
            SetPrivateField(view, "_canvasGroup", canvasGroup);
            SetPrivateField(view, "_topLabel",
                topLabel.GetComponent<RectTransform>());
            SetPrivateField(view, "_ribbon",
                ribbon.GetComponent<RectTransform>());

            // 대상 선택 페이즈에서 Show가 켜기 전까지는 꺼져 있어야 한다
            promptGo.SetActive(false);
            return view;
        }

        /// <summary>
        /// 액션 모드 힌트 리본 — TAB 키캡 + 상태 문구. 문구 길이가 상태마다 달라
        /// HorizontalLayoutGroup + ContentSizeFitter로 리본 폭을 내용에 맞춘다.
        /// 배경(테두리·채움)은 ignoreLayout으로 리본 전체에 늘려 붙인다.
        /// </summary>
        private static ActionModeHintView BuildActionHint(GameObject hudCanvas)
        {
            TMP_FontAsset koreanFont =
                AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(KoreanFontAssetPath);
            Sprite rounded =
                AssetDatabase.GetBuiltinExtraResource<Sprite>(RoundedSpritePath);

            GameObject root = CreateUiObject(ActionHintName, hudCanvas.transform);
            SetRect(root, new Vector2(0.5f, 0f), new Vector2(0f, 52f),
                new Vector2(300f, 40f));
            root.transform.SetAsLastSibling();
            Transform pausePanel = hudCanvas.transform.Find(PauseMenuPanelName);
            if (pausePanel != null)
            {
                root.transform.SetSiblingIndex(pausePanel.GetSiblingIndex());
            }

            var layout = root.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(18, 18, 7, 7);
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var fitter = root.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject border = CreateUiObject("Border", root.transform);
            Stretch(border, Vector2.zero, Vector2.zero);
            border.AddComponent<LayoutElement>().ignoreLayout = true;
            AddSlicedImage(border, rounded, RibbonBorderColor);

            GameObject fill = CreateUiObject("Fill", root.transform);
            Stretch(fill, new Vector2(2f, 2f), new Vector2(-2f, -2f));
            fill.AddComponent<LayoutElement>().ignoreLayout = true;
            AddSlicedImage(fill, rounded, RibbonFillColor);

            GameObject keycap = CreateUiObject("TabKeycap", root.transform);
            var keycapLayout = keycap.AddComponent<LayoutElement>();
            keycapLayout.preferredWidth = 48f;
            keycapLayout.preferredHeight = 26f;
            keycapLayout.minWidth = 48f;
            keycapLayout.minHeight = 26f;
            GameObject keycapBorder =
                CreateUiObject("KeycapBorder", keycap.transform);
            Stretch(keycapBorder, Vector2.zero, Vector2.zero);
            AddSlicedImage(keycapBorder, rounded, KeycapBorderColor);
            GameObject keycapFill = CreateUiObject("KeycapFill", keycap.transform);
            Stretch(keycapFill, new Vector2(1.5f, 1.5f), new Vector2(-1.5f, -1.5f));
            AddSlicedImage(keycapFill, rounded, KeycapFillColor);
            CreateTmpText(keycap.transform, "KeycapText", koreanFont,
                new Vector2(0f, 1f), new Vector2(48f, 24f),
                13f, "TAB", KeycapTextColor);

            TMP_Text message = CreateTmpText(root.transform, "MessageText",
                koreanFont, Vector2.zero, new Vector2(200f, 30f),
                20f, "", MessageColor);

            var view = root.AddComponent<ActionModeHintView>();
            SetPrivateField(view, "_keycap", keycap);
            SetPrivateField(view, "_message", message);

            // 액션 페이즈에서 컨트롤러가 첫 갱신으로 켜기 전까지는 꺼져 있는다
            root.SetActive(false);
            return view;
        }

        /// <summary>
        /// 대상 선택 중 ESC가 일시정지까지 여는 충돌 방지 — PauseMenuController가
        /// 씬에 있으면 BattleModeController 참조를 배선한다 (없으면 건너뜀).
        /// </summary>
        private static void WirePauseMenuGuard(
            Scene scene,
            BattleModeController controller)
        {
            var pauseControllers = new List<PauseMenuController>();
            foreach (GameObject sceneRoot in scene.GetRootGameObjects())
            {
                pauseControllers.AddRange(
                    sceneRoot.GetComponentsInChildren<PauseMenuController>(true));
            }

            if (pauseControllers.Count != 1)
            {
                Debug.LogWarning(
                    "[TargetSelectPromptSceneSetup] PauseMenuController "
                    + $"{pauseControllers.Count}개 발견 — ESC 일시정지 가드 배선을 "
                    + $"건너뜁니다: {scene.path}");
                return;
            }

            SetPrivateField(pauseControllers[0], "_battleMode", controller);
        }

        private static void DestroyStaleChild(GameObject parent, string childName)
        {
            Transform stale = parent.transform.Find(childName);
            if (stale != null)
            {
                UnityEngine.Object.DestroyImmediate(stale.gameObject);
            }
        }

        private static void CreateAccentLine(
            Transform parent,
            string name,
            float offsetX)
        {
            GameObject line = CreateUiObject(name, parent);
            SetRect(line, new Vector2(0.5f, 0.5f), new Vector2(offsetX, 0f),
                new Vector2(52f, 2f));
            var image = line.AddComponent<Image>();
            image.color = new Color(
                AccentColor.r, AccentColor.g, AccentColor.b, 0.55f);
            image.raycastTarget = false;
        }

        private static void AddSlicedImage(
            GameObject go,
            Sprite rounded,
            Color color)
        {
            var image = go.AddComponent<Image>();
            image.sprite = rounded;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
        }

        private static TMP_Text CreateTmpText(
            Transform parent,
            string name,
            TMP_FontAsset koreanFont,
            Vector2 anchoredPosition,
            Vector2 size,
            float fontSize,
            string value,
            Color color)
        {
            GameObject go = CreateUiObject(name, parent);
            SetRect(go, new Vector2(0.5f, 0.5f), anchoredPosition, size);

            var text = go.AddComponent<TextMeshProUGUI>();
            if (koreanFont != null)
            {
                text.font = koreanFont;   // 한글 지원 폰트 명시 지정
            }

            text.text = value;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        private static void SetRect(
            GameObject go,
            Vector2 anchor,
            Vector2 anchoredPosition,
            Vector2 size)
        {
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
        }

        private static void Stretch(
            GameObject go,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static GameObject CreateUiObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, worldPositionStays: false);
            go.layer = LayerMask.NameToLayer("UI");
            return go;
        }

        private static void EnsureNoDirtyLoadedScenes()
        {
            var dirtyScenes = new List<string>();
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                Scene loadedScene = SceneManager.GetSceneAt(index);
                if (!loadedScene.IsValid()
                    || !loadedScene.isLoaded
                    || !loadedScene.isDirty)
                {
                    continue;
                }

                string identity = !string.IsNullOrEmpty(loadedScene.path)
                    ? loadedScene.path
                    : !string.IsNullOrEmpty(loadedScene.name)
                        ? loadedScene.name
                        : $"Untitled Scene [{index}]";
                dirtyScenes.Add(identity);
            }

            if (dirtyScenes.Count > 0)
            {
                throw new InvalidOperationException(
                    "Target select prompt patching was refused because loaded "
                    + "Scene changes must be saved or discarded first: "
                    + string.Join(", ", dirtyScenes));
            }
        }

        private static T FindSingle<T>(Scene scene) where T : Component
        {
            var matches = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                matches.AddRange(root.GetComponentsInChildren<T>(true));
            }

            if (matches.Count != 1)
            {
                throw new InvalidOperationException(
                    $"Expected one {typeof(T).Name}, found {matches.Count} "
                    + $"in {scene.path}.");
            }

            return matches[0];
        }

        // SerializedObject 대신 리플렉션 주입 — 씬 전환 직후 에셋 참조가 null로
        // 저장되는 문제 회피 (DevActionEnemySceneSetup.SetPrivateField 주석 참고)
        private static void SetPrivateField(
            Component target,
            string fieldName,
            object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null)
            {
                throw new InvalidOperationException(
                    $"{target.GetType().Name} has no field '{fieldName}'.");
            }

            field.SetValue(target, value);
            EditorUtility.SetDirty(target);
        }
    }
}
