using System;
using System.Collections.Generic;
using Game.Battle;
using Game.Cards;
using Game.Development;
using Game.UI.Cards.Demo;
using Game.Weapons;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Applies only the approved card-mode delta to the authoritative integration
    /// Scene. It never rebuilds action-mode, reward-flow, or selector objects.
    /// </summary>
    public static class CardModeUiScenePatcher
    {
        public const string IntegrationScenePath =
            "Assets/Scenes/Development/Dev_Integration.unity";
        private const string AssetRoot = "Assets/Art/UI/CardMode/Common/";

        [MenuItem("Game/Setup/9. Patch Card UI into Integration Scene")]
        public static void PatchIntegrationScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != IntegrationScenePath)
            {
                throw new InvalidOperationException(
                    "Open Dev_Integration before applying the card UI patch.");
            }

            PreflightPatch(scene);
            PatchCommonStarterDeck(scene);
            PatchPileModal(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, IntegrationScenePath, false))
            {
                throw new InvalidOperationException(
                    "Could not save the patched Dev_Integration scene.");
            }

            Debug.Log(
                "[CardModeUiScenePatcher] Dev_Integration common deck and pile "
                + "modal patched without archetype selector or action-mode rebuild.");
        }

        internal static void PreflightPatch(Scene scene)
        {
            if (FindComponents<CardDeckProfileSelector>(scene).Count != 0)
            {
                throw new InvalidOperationException(
                    "Dev_Integration must not contain CardDeckProfileSelector.");
            }

            LoadCommonStarterDeck();
            LoadSprite("ui_scroll_track.png");
            LoadSprite("ui_scroll_thumb.png");

            BattleModeController mode = FindSingle<BattleModeController>(scene);
            CardDuelRunner runner = FindSingle<CardDuelRunner>(scene);
            CardPileModalPresenter presenter =
                FindSingle<CardPileModalPresenter>(scene);
            RequireArrayProperty(new SerializedObject(mode), "_starterDeck");

            var runnerObject = new SerializedObject(runner);
            RequireArrayProperty(runnerObject, "_deckComposition");
            RequireProperty(runnerObject, "_starterDeckProfile");
            RequireProperty(runnerObject, "_useFixedSessionSeed");

            var presenterObject = new SerializedObject(presenter);
            GameObject modalRoot = ReadReference<GameObject>(
                presenterObject,
                "modalRoot");
            RectTransform content = ReadReference<RectTransform>(
                presenterObject,
                "contentRoot");
            RequireProperty(presenterObject, "scrollRect");
            RequireProperty(presenterObject, "emptyStateRoot");
            if (modalRoot == null || content == null)
            {
                throw new InvalidOperationException(
                    "Pile modal references are incomplete; no Scene changes were applied.");
            }

            if (modalRoot.transform.Find("Panel") == null)
            {
                throw new InvalidOperationException(
                    "PileModal/Panel is missing; no Scene changes were applied.");
            }
        }

        internal static void PatchCommonStarterDeck(Scene scene)
        {
            CardData[] cards = LoadCommonStarterDeck();

            BattleModeController mode = FindSingle<BattleModeController>(scene);
            CardDuelRunner runner = FindSingle<CardDuelRunner>(scene);
            WriteReferences(new SerializedObject(mode), "_starterDeck", cards);

            var runnerObject = new SerializedObject(runner);
            WriteReferences(runnerObject, "_deckComposition", cards);
            runnerObject.FindProperty("_starterDeckProfile").objectReferenceValue = null;
            runnerObject.FindProperty("_useFixedSessionSeed").boolValue = false;
            runnerObject.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void PatchPileModal(Scene scene)
        {
            Sprite trackSprite = LoadSprite("ui_scroll_track.png");
            Sprite thumbSprite = LoadSprite("ui_scroll_thumb.png");
            CardPileModalPresenter presenter =
                FindSingle<CardPileModalPresenter>(scene);
            var serialized = new SerializedObject(presenter);
            GameObject modalRoot = ReadReference<GameObject>(serialized, "modalRoot");
            RectTransform content = ReadReference<RectTransform>(serialized, "contentRoot");
            TMP_Text title = ReadReference<TMP_Text>(serialized, "titleText");
            if (modalRoot == null || content == null)
            {
                throw new InvalidOperationException(
                    "Pile modal references are incomplete; no Scene changes were applied.");
            }

            Transform panel = modalRoot.transform.Find("Panel");
            if (panel == null)
            {
                throw new InvalidOperationException(
                    "PileModal/Panel is missing; no Scene changes were applied.");
            }

            Transform scrollRoot = panel.Find("ScrollRect");
            if (scrollRoot == null)
            {
                scrollRoot = CreateUi("ScrollRect", panel).transform;
            }

            ConfigureRect(
                scrollRoot.GetComponent<RectTransform>(),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -25f),
                new Vector2(650f, 590f));
            ScrollRect scroll = GetOrAdd<ScrollRect>(scrollRoot.gameObject);
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;

            Transform viewport = scrollRoot.Find("Viewport");
            if (viewport == null)
            {
                viewport = CreateUi("Viewport", scrollRoot).transform;
            }

            Stretch(viewport.GetComponent<RectTransform>());
            Image viewportImage = GetOrAdd<Image>(viewport.gameObject);
            viewportImage.color = new Color(1f, 1f, 1f, 0f);
            GetOrAdd<RectMask2D>(viewport.gameObject);

            if (content.parent != viewport)
            {
                content.SetParent(viewport, false);
            }

            content.anchorMin = new Vector2(0.5f, 1f);
            content.anchorMax = new Vector2(0.5f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(620f, 0f);
            VerticalLayoutGroup layout = GetOrAdd<VerticalLayoutGroup>(content.gameObject);
            layout.spacing = 8f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.UpperCenter;
            ContentSizeFitter fitter = GetOrAdd<ContentSizeFitter>(content.gameObject);
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Scrollbar scrollbar = EnsureScrollbar(
                scrollRoot,
                trackSprite,
                thumbSprite);
            TMP_Text emptyState = EnsureEmptyState(viewport, title);
            scroll.content = content;
            scroll.viewport = viewport.GetComponent<RectTransform>();
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility =
                ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;

            serialized.FindProperty("scrollRect").objectReferenceValue = scroll;
            serialized.FindProperty("emptyStateRoot").objectReferenceValue =
                emptyState.gameObject;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Scrollbar EnsureScrollbar(
            Transform scrollRoot,
            Sprite trackSprite,
            Sprite thumbSprite)
        {
            Transform root = scrollRoot.Find("VerticalScrollbar");
            if (root == null)
            {
                root = CreateUi("VerticalScrollbar", scrollRoot).transform;
            }

            RectTransform rect = root.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.offsetMin = new Vector2(-18f, 0f);
            rect.offsetMax = Vector2.zero;
            Image track = GetOrAdd<Image>(root.gameObject);
            track.sprite = trackSprite;
            track.type = Image.Type.Sliced;
            track.color = Color.white;

            Transform slidingArea = root.Find("SlidingArea");
            if (slidingArea == null)
            {
                slidingArea = CreateUi("SlidingArea", root).transform;
            }
            Stretch(slidingArea.GetComponent<RectTransform>());
            Transform handle = slidingArea.Find("Handle");
            if (handle == null)
            {
                handle = CreateUi("Handle", slidingArea).transform;
            }
            Stretch(handle.GetComponent<RectTransform>());
            Image handleImage = GetOrAdd<Image>(handle.gameObject);
            handleImage.sprite = thumbSprite;
            handleImage.type = Image.Type.Sliced;
            handleImage.color = Color.white;

            Scrollbar scrollbar = GetOrAdd<Scrollbar>(root.gameObject);
            scrollbar.targetGraphic = handleImage;
            scrollbar.handleRect = handle.GetComponent<RectTransform>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            return scrollbar;
        }

        private static TMP_Text EnsureEmptyState(
            Transform viewport,
            TMP_Text title)
        {
            Transform existing = viewport.Find("EmptyState");
            GameObject target = existing != null
                ? existing.gameObject
                : CreateUi("EmptyState", viewport);
            Stretch(target.GetComponent<RectTransform>());
            TMP_Text text = GetOrAdd<TextMeshProUGUI>(target);
            text.text = "카드 없음";
            text.fontSize = 22f;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            if (title != null)
            {
                text.font = title.font;
            }
            return text;
        }

        private static T ReadReference<T>(SerializedObject owner, string name)
            where T : UnityEngine.Object
        {
            return owner.FindProperty(name)?.objectReferenceValue as T;
        }

        private static Sprite LoadSprite(string fileName)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(AssetRoot + fileName);
            if (sprite == null)
            {
                throw new InvalidOperationException("Missing card UI Sprite: " + fileName);
            }
            return sprite;
        }

        private static CardData[] LoadCommonStarterDeck()
        {
            CardData attackSlot = RequireCard(BasicAttackCardCatalog.SlotCardId);
            CardData defense = RequireCard("card.basic_defense");
            CardData extraDraw = RequireCard("card.extra_draw");
            CardData hollowPoint = RequireCard("card.slow");
            return new[]
            {
                attackSlot,
                attackSlot,
                attackSlot,
                defense,
                defense,
                defense,
                extraDraw,
                hollowPoint
            };
        }

        private static CardData RequireCard(string id)
        {
            CardData card = WeaponBasicAttackContentBuilder.LoadCard(id);
            return card != null
                ? card
                : throw new InvalidOperationException(
                    "Missing starter CardData: " + id);
        }

        private static void WriteReferences(
            SerializedObject owner,
            string propertyName,
            IReadOnlyList<CardData> cards)
        {
            SerializedProperty property = RequireArrayProperty(
                owner,
                propertyName);

            property.arraySize = cards.Count;
            for (int index = 0; index < cards.Count; index++)
            {
                property.GetArrayElementAtIndex(index).objectReferenceValue = cards[index];
            }
            owner.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SerializedProperty RequireArrayProperty(
            SerializedObject owner,
            string propertyName)
        {
            SerializedProperty property = RequireProperty(owner, propertyName);
            if (!property.isArray)
            {
                throw new InvalidOperationException(
                    owner.targetObject.GetType().Name + "." + propertyName
                    + " is not a serialized array.");
            }

            return property;
        }

        private static SerializedProperty RequireProperty(
            SerializedObject owner,
            string propertyName)
        {
            SerializedProperty property = owner.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException(
                    owner.targetObject.GetType().Name + "." + propertyName
                    + " is not serialized.");
            }

            return property;
        }

        private static GameObject CreateUi(string name, Transform parent)
        {
            var target = new GameObject(name, typeof(RectTransform));
            target.transform.SetParent(parent, false);
            return target;
        }

        private static T GetOrAdd<T>(GameObject owner) where T : Component
        {
            T component = owner.GetComponent<T>();
            return component != null ? component : owner.AddComponent<T>();
        }

        private static void ConfigureRect(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 position,
            Vector2 size)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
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
                    $"Expected one {typeof(T).Name}, found {matches.Count}.");
            }
            return matches[0];
        }
    }
}
