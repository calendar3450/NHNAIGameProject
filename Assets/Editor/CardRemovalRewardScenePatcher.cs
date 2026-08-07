using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Rewards;
using Game.UI.Rewards;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Idempotently authors the card-removal reward overlay in the deployed Game
    /// scene. Nothing is saved until the explicit menu command is executed.
    /// </summary>
    public static class CardRemovalRewardScenePatcher
    {
        public const string GameScenePath = "Assets/Scenes/Game.unity";
        public const string MenuPath =
            "Game/Setup/21. Patch Card Removal Reward in Game Scene";
        public const string RemovalPolicyAssetPath =
            "Assets/ScriptableObjects/Rewards/RewardRemovalPolicy.asset";
        public const string OverlayPrefabPath =
            "Assets/Prefabs/UI/CardRemovalOverlay.prefab";

        private const string OverlayName = "CardRemovalOverlay";
        private const int EntryCapacity = 24;

        [MenuItem(MenuPath)]
        public static void PatchGameScene()
        {
            EnsureNoDirtyLoadedScenes();
            Scene scene = OpenGameScene();
            RewardFlowController controller = FindSingle<RewardFlowController>(scene);
            RewardPanelPresenter rewardPanel = FindSingle<RewardPanelPresenter>(scene);
            RewardSlotView[] rewardSlots = ReadPrivateField<RewardSlotView[]>(
                rewardPanel,
                "_slots");
            if (rewardSlots == null || rewardSlots.Length != 5)
            {
                throw new InvalidOperationException(
                    "Game RewardPanelPresenter must keep its existing five reward slots.");
            }

            RewardRemovalPolicyData policy = LoadOrCreateRemovalPolicy();
            CardRemovalPanelPresenter removalPanel = LoadOrCreateOverlay(
                rewardPanel.transform.parent);
            SetPrivateField(controller, "_removalPolicy", policy);
            SetPrivateField(controller, "_cardRemovalPanel", removalPanel);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, GameScenePath, false))
            {
                throw new InvalidOperationException(
                    "Could not save card-removal reward wiring: " + GameScenePath);
            }

            ScheduleFinalSceneSave();
            Debug.Log(
                "[CardRemovalRewardScenePatcher] Game.unity 카드 제거 보상 UI와 정책 배선 완료.");
        }

        private static void ScheduleFinalSceneSave()
        {
            EditorApplication.delayCall += () =>
            {
                Scene scene = SceneManager.GetSceneByPath(GameScenePath);
                if (!scene.IsValid() || !scene.isLoaded || !scene.isDirty)
                {
                    return;
                }

                if (!EditorSceneManager.SaveScene(scene, GameScenePath, false))
                {
                    Debug.LogError(
                        "Could not finalize card-removal reward wiring: "
                        + GameScenePath);
                }
            };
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
                    "Card-removal patching was refused because loaded Scene changes "
                    + "must be saved or discarded first: "
                    + string.Join(", ", dirtyScenes));
            }
        }

        private static RewardRemovalPolicyData LoadOrCreateRemovalPolicy()
        {
            RewardRemovalPolicyData policy =
                AssetDatabase.LoadAssetAtPath<RewardRemovalPolicyData>(
                    RemovalPolicyAssetPath);
            if (policy == null)
            {
                policy = ScriptableObject.CreateInstance<RewardRemovalPolicyData>();
                policy.name = "RewardRemovalPolicy";
                AssetDatabase.CreateAsset(policy, RemovalPolicyAssetPath);
            }

            policy.NormalCombatProbability = 0.15f;
            policy.BossCombatProbability = 1f;
            policy.SafeChestProbability = 0.5f;
            if (!policy.TryValidate(out string error))
            {
                throw new InvalidOperationException(
                    "Reward removal policy is invalid: " + error);
            }

            EditorUtility.SetDirty(policy);
            return policy;
        }

        private static CardRemovalPanelPresenter LoadOrCreateOverlay(
            Transform parent)
        {
            Transform existing = parent.Find(OverlayName);
            if (existing != null
                && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(
                    existing.gameObject) == OverlayPrefabPath)
            {
                CardRemovalPanelPresenter existingPresenter =
                    existing.GetComponent<CardRemovalPanelPresenter>();
                if (existingPresenter == null)
                {
                    throw new InvalidOperationException(
                        "Card removal overlay prefab instance has no presenter: "
                        + OverlayPrefabPath);
                }

                existing.SetAsLastSibling();
                return existingPresenter;
            }

            CardRemovalPanelPresenter presenter = EnsureOverlay(parent);
            GameObject sceneInstance = presenter.gameObject;
            GameObject overlayPrefab = PrefabUtility.SaveAsPrefabAssetAndConnect(
                sceneInstance,
                OverlayPrefabPath,
                InteractionMode.AutomatedAction);
            if (overlayPrefab == null
                || !sceneInstance.TryGetComponent(out presenter))
            {
                throw new InvalidOperationException(
                    "Card removal overlay prefab could not be saved: "
                    + OverlayPrefabPath);
            }

            return presenter;
        }

        private static CardRemovalPanelPresenter EnsureOverlay(Transform parent)
        {
            Transform existing = parent.Find(OverlayName);
            GameObject root = existing != null
                ? existing.gameObject
                : CreateUiObject(OverlayName, parent);
            root.transform.SetAsLastSibling();
            Stretch((RectTransform)root.transform);
            CardRemovalPanelPresenter presenter =
                GetOrAdd<CardRemovalPanelPresenter>(root);

            GameObject selectionPanel = EnsureUiObject(root.transform, "SelectionPanel");
            Stretch((RectTransform)selectionPanel.transform);
            Image selectionBlocker = GetOrAdd<Image>(selectionPanel);
            selectionBlocker.color = new Color(0.025f, 0.035f, 0.055f, 0.96f);
            selectionBlocker.raycastTarget = true;
            CreateOrUpdateText(
                selectionPanel.transform,
                "Title",
                "영구 제거할 카드 선택",
                new Vector2(0f, -36f),
                new Vector2(900f, 52f),
                30,
                TextAnchor.MiddleCenter,
                new Color(0.94f, 0.91f, 0.82f, 1f));

            GameObject scrollObject = EnsureUiObject(
                selectionPanel.transform,
                "CardRemovalScrollView");
            RectTransform scrollRectTransform = (RectTransform)scrollObject.transform;
            scrollRectTransform.anchorMin = new Vector2(0.08f, 0.16f);
            scrollRectTransform.anchorMax = new Vector2(0.92f, 0.86f);
            scrollRectTransform.offsetMin = Vector2.zero;
            scrollRectTransform.offsetMax = Vector2.zero;
            Image scrollBackground = GetOrAdd<Image>(scrollObject);
            scrollBackground.color = new Color(0.08f, 0.11f, 0.16f, 0.98f);

            GameObject viewportObject = EnsureUiObject(scrollObject.transform, "Viewport");
            RectTransform viewport = (RectTransform)viewportObject.transform;
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(12f, 12f);
            viewport.offsetMax = new Vector2(-34f, -12f);
            Image viewportImage = GetOrAdd<Image>(viewportObject);
            viewportImage.color = new Color(1f, 1f, 1f, 0.01f);
            GetOrAdd<Mask>(viewportObject).showMaskGraphic = false;

            GameObject contentObject = EnsureUiObject(viewportObject.transform, "Content");
            RectTransform content = (RectTransform)contentObject.transform;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            Scrollbar scrollbar = EnsureScrollbar(scrollObject.transform);
            ScrollRect scrollRect = GetOrAdd<ScrollRect>(scrollObject);
            scrollRect.viewport = viewport;
            scrollRect.content = content;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 28f;
            scrollRect.verticalScrollbar = scrollbar;
            scrollRect.verticalScrollbarVisibility =
                ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;

            CardRemovalEntryView[] entries = EnsureEntries(content);
            Button selectionCancel = EnsureButton(
                selectionPanel.transform,
                "SelectionCancelButton",
                "돌아가기",
                new Vector2(0f, 48f),
                new Vector2(220f, 52f),
                new Vector2(0.5f, 0f));

            GameObject confirmationPanel = EnsureUiObject(
                root.transform,
                "ConfirmationPanel");
            Stretch((RectTransform)confirmationPanel.transform);
            Image confirmationBlocker = GetOrAdd<Image>(confirmationPanel);
            confirmationBlocker.color = new Color(0.025f, 0.035f, 0.055f, 0.96f);
            confirmationBlocker.raycastTarget = true;
            Text confirmationText = CreateOrUpdateText(
                confirmationPanel.transform,
                "ConfirmationText",
                "선택한 카드를 영구 제거하시겠습니까?",
                new Vector2(0f, 72f),
                new Vector2(900f, 120f),
                30,
                TextAnchor.MiddleCenter,
                Color.white);
            Button confirmButton = EnsureButton(
                confirmationPanel.transform,
                "ConfirmRemovalButton",
                "영구 제거",
                new Vector2(-130f, -48f),
                new Vector2(230f, 58f),
                new Vector2(0.5f, 0.5f));
            Button confirmationCancel = EnsureButton(
                confirmationPanel.transform,
                "ConfirmationCancelButton",
                "취소",
                new Vector2(130f, -48f),
                new Vector2(230f, 58f),
                new Vector2(0.5f, 0.5f));

            GameObject failureBanner = EnsureUiObject(root.transform, "FailureBanner");
            RectTransform failureRect = (RectTransform)failureBanner.transform;
            failureRect.anchorMin = new Vector2(0.18f, 1f);
            failureRect.anchorMax = new Vector2(0.82f, 1f);
            failureRect.pivot = new Vector2(0.5f, 1f);
            failureRect.anchoredPosition = new Vector2(0f, -24f);
            failureRect.sizeDelta = new Vector2(0f, 58f);
            Image failureBackground = GetOrAdd<Image>(failureBanner);
            failureBackground.color = new Color(0.48f, 0.18f, 0.12f, 0.96f);
            failureBackground.raycastTarget = false;
            Text failureText = CreateOrUpdateText(
                failureBanner.transform,
                "FailureText",
                string.Empty,
                Vector2.zero,
                new Vector2(-24f, -10f),
                19,
                TextAnchor.MiddleCenter,
                Color.white);
            Stretch((RectTransform)failureText.transform);

            if (!presenter.Initialize(
                    selectionPanel,
                    scrollRect,
                    content,
                    entries,
                    selectionCancel,
                    confirmationPanel,
                    confirmationText,
                    confirmButton,
                    confirmationCancel,
                    failureBanner,
                    failureText))
            {
                throw new InvalidOperationException(
                    "CardRemovalPanelPresenter could not be initialized.");
            }

            EditorUtility.SetDirty(presenter);
            return presenter;
        }

        private static CardRemovalEntryView[] EnsureEntries(RectTransform content)
        {
            var entries = new CardRemovalEntryView[EntryCapacity];
            for (int index = 0; index < EntryCapacity; index++)
            {
                string name = $"CardRemovalEntry_{index:00}";
                GameObject row = EnsureUiObject(content, name);
                Image background = GetOrAdd<Image>(row);
                background.color = index % 2 == 0
                    ? new Color(0.12f, 0.16f, 0.22f, 1f)
                    : new Color(0.10f, 0.14f, 0.20f, 1f);
                Button button = GetOrAdd<Button>(row);
                button.targetGraphic = background;

                Text cardName = CreateAnchoredText(
                    row.transform, "Name", new Vector2(0f, 0f), new Vector2(0.02f, 0f),
                    new Vector2(0.25f, 1f), 22, TextAnchor.MiddleLeft);
                Text cost = CreateAnchoredText(
                    row.transform, "Cost", Vector2.zero, new Vector2(0.26f, 0f),
                    new Vector2(0.37f, 1f), 17, TextAnchor.MiddleCenter);
                Text type = CreateAnchoredText(
                    row.transform, "Type", Vector2.zero, new Vector2(0.38f, 0f),
                    new Vector2(0.52f, 1f), 17, TextAnchor.MiddleCenter);
                Text description = CreateAnchoredText(
                    row.transform, "Description", Vector2.zero, new Vector2(0.53f, 0.08f),
                    new Vector2(0.98f, 0.66f), 17, TextAnchor.MiddleLeft);
                Text reason = CreateAnchoredText(
                    row.transform, "DisabledReason", Vector2.zero, new Vector2(0.53f, 0.66f),
                    new Vector2(0.98f, 0.96f), 15, TextAnchor.MiddleLeft);
                reason.color = new Color(1f, 0.62f, 0.48f, 1f);

                CardRemovalEntryView view = GetOrAdd<CardRemovalEntryView>(row);
                if (!view.Initialize(button, cardName, cost, type, description, reason))
                {
                    throw new InvalidOperationException(
                        "Card removal row could not be initialized: " + name);
                }

                EditorUtility.SetDirty(view);
                entries[index] = view;
            }

            return entries;
        }

        private static Scrollbar EnsureScrollbar(Transform parent)
        {
            GameObject scrollbarObject = EnsureUiObject(parent, "ScrollbarVertical");
            RectTransform rect = (RectTransform)scrollbarObject.transform;
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.one;
            rect.offsetMin = new Vector2(-24f, 8f);
            rect.offsetMax = new Vector2(-8f, -8f);
            Image background = GetOrAdd<Image>(scrollbarObject);
            background.color = new Color(0.05f, 0.07f, 0.10f, 1f);
            Scrollbar scrollbar = GetOrAdd<Scrollbar>(scrollbarObject);
            scrollbar.direction = Scrollbar.Direction.BottomToTop;

            GameObject slidingArea = EnsureUiObject(scrollbarObject.transform, "SlidingArea");
            Stretch((RectTransform)slidingArea.transform);
            GameObject handleObject = EnsureUiObject(slidingArea.transform, "Handle");
            Stretch((RectTransform)handleObject.transform);
            Image handle = GetOrAdd<Image>(handleObject);
            handle.color = new Color(0.52f, 0.62f, 0.72f, 1f);
            scrollbar.handleRect = (RectTransform)handleObject.transform;
            scrollbar.targetGraphic = handle;
            return scrollbar;
        }

        private static Button EnsureButton(
            Transform parent,
            string name,
            string caption,
            Vector2 anchoredPosition,
            Vector2 size,
            Vector2 anchor)
        {
            GameObject buttonObject = EnsureUiObject(parent, name);
            RectTransform rect = (RectTransform)buttonObject.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            Image image = GetOrAdd<Image>(buttonObject);
            image.color = new Color(0.22f, 0.38f, 0.58f, 1f);
            Button button = GetOrAdd<Button>(buttonObject);
            button.targetGraphic = image;
            Text label = CreateOrUpdateText(
                buttonObject.transform,
                "Label",
                caption,
                Vector2.zero,
                Vector2.zero,
                20,
                TextAnchor.MiddleCenter,
                Color.white);
            Stretch((RectTransform)label.transform);
            return button;
        }

        private static Text CreateAnchoredText(
            Transform parent,
            string name,
            Vector2 anchoredPosition,
            Vector2 anchorMin,
            Vector2 anchorMax,
            int fontSize,
            TextAnchor alignment)
        {
            Text text = CreateOrUpdateText(
                parent,
                name,
                string.Empty,
                anchoredPosition,
                Vector2.zero,
                fontSize,
                alignment,
                Color.white);
            RectTransform rect = (RectTransform)text.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return text;
        }

        private static Text CreateOrUpdateText(
            Transform parent,
            string name,
            string value,
            Vector2 anchoredPosition,
            Vector2 size,
            int fontSize,
            TextAnchor alignment,
            Color color)
        {
            GameObject textObject = EnsureUiObject(parent, name);
            RectTransform rect = (RectTransform)textObject.transform;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            Text text = GetOrAdd<Text>(textObject);
            text.font = KoreanFontUtility.LoadLegacyKoreanFont();
            text.fontSize = fontSize;
            text.text = value;
            text.alignment = alignment;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        private static GameObject EnsureUiObject(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            return existing != null
                ? existing.gameObject
                : CreateUiObject(name, parent);
        }

        private static GameObject CreateUiObject(string name, Transform parent)
        {
            var created = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(created, "Create " + name);
            created.transform.SetParent(parent, false);
            created.layer = LayerMask.NameToLayer("UI");
            return created;
        }

        private static T GetOrAdd<T>(GameObject target) where T : Component
        {
            T component = target.GetComponent<T>();
            return component != null ? component : Undo.AddComponent<T>(target);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Scene OpenGameScene()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.path == GameScenePath)
            {
                return active;
            }

            return EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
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
                    $"Expected one {typeof(T).Name}, found {matches.Count} in {scene.path}.");
            }

            return matches[0];
        }

        private static T ReadPrivateField<T>(Component target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null)
            {
                throw new InvalidOperationException(
                    $"{target.GetType().Name} has no field '{fieldName}'.");
            }

            return (T)field.GetValue(target);
        }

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

            Undo.RecordObject(target, "Wire card removal reward");
            field.SetValue(target, value);
            EditorUtility.SetDirty(target);
        }
    }
}
