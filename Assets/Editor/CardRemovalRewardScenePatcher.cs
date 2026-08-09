using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Cards;
using Game.Rewards;
using Game.UI.Cards;
using Game.UI.Rewards;
using TMPro;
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
        public const string OverlayPrefabMenuPath =
            "Game/Setup/20.5. Rebuild Card Removal Overlay Prefab";
        public const string RemovalPolicyAssetPath =
            "Assets/ScriptableObjects/Rewards/RewardRemovalPolicy.asset";
        public const string OverlayPrefabPath =
            "Assets/Prefabs/UI/CardRemovalOverlay.prefab";
        public const string RemovalCardPrefabPath =
            "Assets/Prefabs/UI/CardRemovalCardView.prefab";
        public const string RemovalButtonSpritePath =
            "Assets/Art/UI/CardMode/Common/ui_card_removal_button.png";

        private const string CardViewPrefabPath = "Assets/Prefabs/UI/CardView.prefab";
        private const string MissingArtworkPath =
            "Assets/Art/UI/CardMode/Cards/Artwork/art_card_missing.png";
        private const string OverlayName = "CardRemovalOverlay";
        private const int EntryCapacity = 24;

        [MenuItem(MenuPath)]
        public static void PatchGameScene()
        {
            EnsureNoDirtyLoadedScenes();
            Scene scene = OpenGameScene();
            RewardFlowController controller = FindSingle<RewardFlowController>(scene);
            RewardPanelPresenter rewardPanel = FindSingle<RewardPanelPresenter>(scene);
            RewardCandidateSlotAuthoring.EnsurePrefab();
            bool sceneChanged = RewardCandidateSlotAuthoring.EnsureGameSlots(
                rewardPanel,
                5);
            RewardSlotView[] rewardSlots = ReadPrivateField<RewardSlotView[]>(
                rewardPanel,
                "_slots");
            if (rewardSlots == null || rewardSlots.Length != 5)
            {
                throw new InvalidOperationException(
                    "Game RewardPanelPresenter must keep its existing five reward slots.");
            }

            RewardRemovalPolicyData policy = LoadOrCreateRemovalPolicy();
            EnsureBasicAttackSlotArtwork();
            CardRemovalPanelPresenter removalPanel = LoadOrCreateOverlay(
                rewardPanel.transform.parent,
                out bool overlayChanged);
            sceneChanged |= overlayChanged;
            sceneChanged |= SetPrivateField(controller, "_removalPolicy", policy);
            sceneChanged |= SetPrivateField(controller, "_cardRemovalPanel", removalPanel);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (sceneChanged)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene, GameScenePath, false))
                {
                    throw new InvalidOperationException(
                        "Could not save card-removal reward wiring: " + GameScenePath);
                }

                ScheduleFinalSceneSave();
            }

            Debug.Log(
                "[CardRemovalRewardScenePatcher] Game.unity 카드 제거 보상 UI와 정책 배선 완료.");
        }

        [MenuItem(OverlayPrefabMenuPath)]
        public static void RebuildOverlayPrefab()
        {
            ConfigureRemovalButtonSpriteImporter();
            EnsureOverlayPrefab();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log(
                "[CardRemovalRewardScenePatcher] 카드 제거 오버레이 Prefab 재생성 완료.");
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

        private static void EnsureBasicAttackSlotArtwork()
        {
            CardData slot = WeaponBasicAttackContentBuilder.LoadCard(
                BasicAttackCardCatalog.SlotCardId);
            CardData handgun = WeaponBasicAttackContentBuilder.LoadCard(
                BasicAttackCardCatalog.HandgunCardId);
            if (slot == null || handgun == null || handgun.Artwork == null)
            {
                throw new InvalidOperationException(
                    "Basic attack slot and handgun artwork assets are required.");
            }

            if (slot.Artwork == handgun.Artwork)
            {
                return;
            }

            slot.Artwork = handgun.Artwork;
            EditorUtility.SetDirty(slot);
            AssetDatabase.SaveAssetIfDirty(slot);
        }

        private static CardRemovalPanelPresenter LoadOrCreateOverlay(
            Transform parent,
            out bool sceneChanged)
        {
            EnsureRemovalCardPrefab();
            EnsureOverlayPrefab();

            Transform existing = parent.Find(OverlayName);
            if (existing != null
                && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(
                    existing.gameObject) == OverlayPrefabPath)
            {
                sceneChanged = false;
                if (PrefabUtility.HasPrefabInstanceAnyOverrides(
                        existing.gameObject,
                        includeDefaultOverrides: false))
                {
                    PrefabUtility.RevertPrefabInstance(
                        existing.gameObject,
                        InteractionMode.AutomatedAction);
                    sceneChanged = true;
                }

                if (existing.GetSiblingIndex() != parent.childCount - 1)
                {
                    existing.SetAsLastSibling();
                    sceneChanged = true;
                }

                CardRemovalPanelPresenter existingPresenter =
                    existing.GetComponent<CardRemovalPanelPresenter>();
                if (existingPresenter != null)
                {
                    return existingPresenter;
                }
            }

            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OverlayPrefabPath);
            GameObject instance = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (instance == null
                || !instance.TryGetComponent(out CardRemovalPanelPresenter presenter))
            {
                throw new InvalidOperationException(
                    "Card removal overlay prefab could not be instantiated: "
                    + OverlayPrefabPath);
            }

            instance.name = OverlayName;
            instance.transform.SetAsLastSibling();
            sceneChanged = true;
            return presenter;
        }

        private static void EnsureOverlayPrefab()
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(OverlayPrefabPath);
            GameObject root = existing != null
                ? PrefabUtility.LoadPrefabContents(OverlayPrefabPath)
                : new GameObject(OverlayName, typeof(RectTransform));
            try
            {
                root.name = OverlayName;
                EnsureOverlay(root);
                if (PrefabUtility.SaveAsPrefabAsset(root, OverlayPrefabPath) == null)
                {
                    throw new InvalidOperationException(
                        "Card removal overlay prefab could not be saved: "
                        + OverlayPrefabPath);
                }
            }
            finally
            {
                if (existing != null)
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        private static CardRemovalPanelPresenter EnsureOverlay(GameObject root)
        {
            Stretch((RectTransform)root.transform);
            CardRemovalPanelPresenter presenter =
                GetOrAdd<CardRemovalPanelPresenter>(root);

            GameObject selectionPanel = EnsureUiObject(root.transform, "SelectionPanel");
            Stretch((RectTransform)selectionPanel.transform);
            Image selectionBlocker = GetOrAdd<Image>(selectionPanel);
            selectionBlocker.color = new Color(0.025f, 0.035f, 0.055f, 0.40f);
            selectionBlocker.raycastTarget = true;
            Text title = CreateOrUpdateText(
                selectionPanel.transform,
                "Title",
                "영구 제거할 카드 선택",
                new Vector2(0f, -24f),
                new Vector2(900f, 52f),
                30,
                TextAnchor.MiddleCenter,
                new Color(0.94f, 0.91f, 0.82f, 1f));
            RectTransform titleRect = (RectTransform)title.transform;
            titleRect.anchorMin = new Vector2(0.5f, 1f);
            titleRect.anchorMax = new Vector2(0.5f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);

            GameObject scrollObject = EnsureUiObject(
                selectionPanel.transform,
                "CardRemovalScrollView");
            RectTransform scrollRectTransform = (RectTransform)scrollObject.transform;
            scrollRectTransform.anchorMin = new Vector2(0.08f, 0.16f);
            scrollRectTransform.anchorMax = new Vector2(0.92f, 0.86f);
            scrollRectTransform.offsetMin = Vector2.zero;
            scrollRectTransform.offsetMax = Vector2.zero;
            Image scrollBackground = GetOrAdd<Image>(scrollObject);
            scrollBackground.color = new Color(0.08f, 0.11f, 0.16f, 0.65f);
            scrollBackground.raycastTarget = true;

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
            GameObject cardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                RemovalCardPrefabPath);
            if (cardPrefab == null)
            {
                throw new InvalidOperationException(
                    "Missing removal card prefab: " + RemovalCardPrefabPath);
            }

            var entries = new CardRemovalEntryView[EntryCapacity];
            for (int index = 0; index < EntryCapacity; index++)
            {
                string name = $"CardRemovalEntry_{index:00}";
                Transform existing = content.Find(name);
                GameObject card = existing != null ? existing.gameObject : null;
                if (card == null
                    || PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(card)
                        != RemovalCardPrefabPath)
                {
                    if (card != null)
                    {
                        UnityEngine.Object.DestroyImmediate(card);
                    }

                    card = PrefabUtility.InstantiatePrefab(cardPrefab, content) as GameObject;
                    if (card == null)
                    {
                        throw new InvalidOperationException(
                            "Card removal entry could not be instantiated: " + name);
                    }
                }

                card.name = name;
                RectTransform rect = (RectTransform)card.transform;
                rect.sizeDelta = new Vector2(224f, 336f);
                CardRemovalEntryView view = card.GetComponent<CardRemovalEntryView>();
                if (view == null)
                {
                    throw new InvalidOperationException(
                        "Removal card prefab has no entry view: " + name);
                }

                entries[index] = view;
            }

            return entries;
        }

        private static void EnsureRemovalCardPrefab()
        {
            GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                CardViewPrefabPath);
            if (basePrefab == null)
            {
                throw new InvalidOperationException(
                    "Missing production card prefab: " + CardViewPrefabPath);
            }

            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(
                RemovalCardPrefabPath);
            Scene previewScene = default;
            GameObject root;
            if (existing != null)
            {
                root = PrefabUtility.LoadPrefabContents(RemovalCardPrefabPath);
            }
            else
            {
                previewScene = EditorSceneManager.NewPreviewScene();
                root = PrefabUtility.InstantiatePrefab(basePrefab, previewScene)
                    as GameObject;
            }
            if (root == null)
            {
                throw new InvalidOperationException(
                    "Removal card prefab contents could not be created.");
            }

            try
            {
                root.name = "CardRemovalCardView";
                CardView combatView = root.GetComponent<CardView>();
                if (combatView == null)
                {
                    throw new InvalidOperationException(
                        "Production CardView component is required on the base prefab.");
                }

                combatView.enabled = false;
                Button button = root.GetComponent<Button>();
                if (button == null)
                {
                    throw new InvalidOperationException(
                        "Production CardView requires a Button component.");
                }

                button.transition = Selectable.Transition.None;
                Image artwork = FindNamedComponent<Image>(root, "Artwork");
                TMP_Text name = FindNamedComponent<TMP_Text>(root, "Name");
                TMP_Text cost = FindNamedComponent<TMP_Text>(root, "Cost");
                TMP_Text description = FindNamedComponent<TMP_Text>(root, "Description");
                Sprite missingArtwork = AssetDatabase.LoadAssetAtPath<Sprite>(
                    MissingArtworkPath);

                GameObject disabledOverlay = EnsureUiObject(
                    root.transform,
                    "RemovalDisabledOverlay");
                Stretch((RectTransform)disabledOverlay.transform);
                Image disabledBackground = GetOrAdd<Image>(disabledOverlay);
                disabledBackground.color = new Color(0.03f, 0.02f, 0.04f, 0.78f);
                disabledBackground.raycastTarget = false;
                TMP_Text disabledReason = EnsureTmpText(
                    disabledOverlay.transform,
                    "DisabledReason",
                    name != null ? name.font : null,
                    18f,
                    new Color(1f, 0.72f, 0.55f, 1f));
                RectTransform disabledReasonRect = (RectTransform)disabledReason.transform;
                disabledReasonRect.anchorMin = new Vector2(0.08f, 0.22f);
                disabledReasonRect.anchorMax = new Vector2(0.92f, 0.78f);
                disabledReasonRect.offsetMin = Vector2.zero;
                disabledReasonRect.offsetMax = Vector2.zero;

                GameObject focusFrame = EnsureUiObject(root.transform, "RemovalFocusFrame");
                Stretch((RectTransform)focusFrame.transform);
                RemoveComponent<Image>(focusFrame);
                RemoveComponent<Outline>(focusFrame);
                Color focusColor = new Color(1f, 0.72f, 0.22f, 1f);
                EnsureFocusBorderEdge(
                    focusFrame.transform,
                    "Top",
                    new Vector2(0f, 1f),
                    new Vector2(1f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, 4f),
                    focusColor);
                EnsureFocusBorderEdge(
                    focusFrame.transform,
                    "Bottom",
                    Vector2.zero,
                    new Vector2(1f, 0f),
                    new Vector2(0.5f, 0f),
                    new Vector2(0f, 4f),
                    focusColor);
                EnsureFocusBorderEdge(
                    focusFrame.transform,
                    "Left",
                    Vector2.zero,
                    new Vector2(0f, 1f),
                    new Vector2(0f, 0.5f),
                    new Vector2(4f, 0f),
                    focusColor);
                EnsureFocusBorderEdge(
                    focusFrame.transform,
                    "Right",
                    new Vector2(1f, 0f),
                    Vector2.one,
                    new Vector2(1f, 0.5f),
                    new Vector2(4f, 0f),
                    focusColor);
                focusFrame.SetActive(false);

                disabledOverlay.transform.SetAsLastSibling();
                focusFrame.transform.SetAsLastSibling();
                CardRemovalEntryView entry = GetOrAdd<CardRemovalEntryView>(root);
                if (!entry.Initialize(
                        button,
                        artwork,
                        name,
                        cost,
                        description,
                        disabledOverlay,
                        disabledReason,
                        focusFrame,
                        missingArtwork))
                {
                    throw new InvalidOperationException(
                        "Removal card prefab could not be initialized.");
                }

                EditorUtility.SetDirty(combatView);
                EditorUtility.SetDirty(entry);
                if (PrefabUtility.SaveAsPrefabAsset(root, RemovalCardPrefabPath) == null)
                {
                    throw new InvalidOperationException(
                        "Removal card prefab could not be saved: "
                        + RemovalCardPrefabPath);
                }
            }
            finally
            {
                if (existing != null)
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
                else if (previewScene.IsValid())
                {
                    EditorSceneManager.ClosePreviewScene(previewScene);
                }
            }
        }

        private static T FindNamedComponent<T>(GameObject root, string name)
            where T : Component
        {
            foreach (T component in root.GetComponentsInChildren<T>(true))
            {
                if (component.name == name)
                {
                    return component;
                }
            }

            throw new InvalidOperationException(
                $"{root.name} has no {typeof(T).Name} named '{name}'.");
        }

        private static TMP_Text EnsureTmpText(
            Transform parent,
            string name,
            TMP_FontAsset font,
            float fontSize,
            Color color)
        {
            GameObject textObject = EnsureUiObject(parent, name);
            TMP_Text text = GetOrAdd<TextMeshProUGUI>(textObject);
            text.font = font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Truncate;
            text.raycastTarget = false;
            return text;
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
            Sprite buttonSprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                RemovalButtonSpritePath);
            if (buttonSprite == null)
            {
                throw new InvalidOperationException(
                    "Card removal button sprite is required: "
                    + RemovalButtonSpritePath);
            }

            image.sprite = buttonSprite;
            image.type = Image.Type.Sliced;
            image.color = Color.white;
            Button button = GetOrAdd<Button>(buttonObject);
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.72f, 0.82f, 0.95f, 1f);
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.48f, 0.68f, 0.88f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.35f, 0.40f, 0.50f, 0.60f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.06f;
            button.colors = colors;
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

        private static void ConfigureRemovalButtonSpriteImporter()
        {
            AssetDatabase.ImportAsset(
                RemovalButtonSpritePath,
                ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(RemovalButtonSpritePath)
                as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException(
                    "Card removal button texture importer is required: "
                    + RemovalButtonSpritePath);
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.spriteBorder = new Vector4(32f, 20f, 32f, 20f);
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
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

        private static void RemoveComponent<T>(GameObject target)
            where T : Component
        {
            T component = target.GetComponent<T>();
            if (component != null)
            {
                UnityEngine.Object.DestroyImmediate(component, true);
            }
        }

        private static void EnsureFocusBorderEdge(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 sizeDelta,
            Color color)
        {
            GameObject edgeObject = EnsureUiObject(parent, name);
            RectTransform rect = (RectTransform)edgeObject.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = sizeDelta;
            Image image = GetOrAdd<Image>(edgeObject);
            image.color = color;
            image.raycastTarget = false;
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

        private static bool SetPrivateField(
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

            object current = field.GetValue(target);
            if (Equals(current, value))
            {
                return false;
            }

            Undo.RecordObject(target, "Wire card removal reward");
            field.SetValue(target, value);
            EditorUtility.SetDirty(target);
            return true;
        }
    }
}
