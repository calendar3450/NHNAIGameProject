using System;
using System.Collections.Generic;
using Game.Battle;
using Game.Cards;
using Game.Development;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Adds the archetype selector to an explicitly selected card validation or
    /// integration Scene. It refuses to save any other active Scene.
    /// </summary>
    public static class MvpCardValidationSceneBuilder
    {
        public const string ScenePath =
            "Assets/Scenes/Development/Dev_CardGame.unity";
        public const string IntegrationScenePath =
            "Assets/Scenes/Development/Dev_Integration.unity";

        [MenuItem("Game/Setup/7. Configure Card Deck Comparison Scene")]
        public static void Build()
        {
            ConfigureActiveScene(ScenePath, "Dev_CardGame");
        }

        [MenuItem("Game/Setup/8. Promote Card Deck Comparison to Integration Scene")]
        public static void PromoteToIntegration()
        {
            ConfigureActiveScene(IntegrationScenePath, "Dev_Integration");
        }

        private static void ConfigureActiveScene(
            string expectedScenePath,
            string sceneLabel)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != expectedScenePath)
            {
                throw new InvalidOperationException(
                    $"Open {sceneLabel} before configuring its deck selector. "
                    + "No other Scene may be saved by this builder.");
            }

            ConfigureDeckSelection(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, expectedScenePath, false))
            {
                throw new InvalidOperationException($"Could not save {sceneLabel}.");
            }

            AssetDatabase.SaveAssets();
            Debug.Log(
                $"[MvpCardValidationSceneBuilder] {sceneLabel} now selects "
                + "a 14-card block or burn profile before card-mode entry.");
        }

        internal static void ConfigureDeckSelection(Scene scene)
        {
            MvpDeckProfileContentBuilder.EnsureContent();
            CardDeckProfileData block = MvpDeckProfileContentBuilder.LoadProfile(
                MvpDeckProfileContentBuilder.BlockProfileId);
            CardDeckProfileData burn = MvpDeckProfileContentBuilder.LoadProfile(
                MvpDeckProfileContentBuilder.BurnProfileId);
            BattleModeController modeController =
                FindSingleComponent<BattleModeController>(scene);
            CardDuelRunner cardDuelRunner =
                FindSingleComponent<CardDuelRunner>(scene);

            ClearCardArray(modeController, "_starterDeck");
            ClearCardArray(cardDuelRunner, "_deckComposition");
            SetObjectReference(cardDuelRunner, "_starterDeckProfile", null);
            SetBoolean(cardDuelRunner, "_useFixedSessionSeed", false);
            SetInteger(cardDuelRunner, "_fixedSessionSeed", 12345);

            Canvas canvas = FindFirstComponent<Canvas>(scene);
            ConfigureSelectorPanel(scene, canvas, cardDuelRunner, block, burn);
        }

        internal static CardData[] LoadStarterDeck()
        {
            CardDeckProfileData common = MvpDeckProfileContentBuilder.LoadProfile(
                MvpDeckProfileContentBuilder.CommonProfileId);
            string error = "Profile asset is missing.";
            if (common == null
                || !CardDeckProfileSnapshotFactory.TryCreate(
                    common,
                    out CardDeckProfileSnapshot snapshot,
                    out error))
            {
                throw new InvalidOperationException(
                    "Common starter profile is invalid: " + error);
            }

            var cards = new CardData[snapshot.Cards.Count];
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i] = snapshot.Cards[i];
            }

            return cards;
        }

        private static void ConfigureSelectorPanel(
            Scene scene,
            Canvas canvas,
            CardDuelRunner runner,
            CardDeckProfileData block,
            CardDeckProfileData burn)
        {
            GameObject existing = FindGameObject(scene, "DeckProfileSelectorPanel");
            if (existing != null)
            {
                CardDeckProfileSelector existingSelector =
                    existing.GetComponent<CardDeckProfileSelector>();
                TMP_Text existingStatus = existing.transform
                    .Find("DeckProfileStatus")
                    ?.GetComponent<TMP_Text>();
                Button existingBlock = existing.transform
                    .Find("SelectBlockDeckButton")
                    ?.GetComponent<Button>();
                Button existingBurn = existing.transform
                    .Find("SelectBurnDeckButton")
                    ?.GetComponent<Button>();
                Button existingReset = existing.transform
                    .Find("ResetDeckComparisonButton")
                    ?.GetComponent<Button>();
                if (existingSelector != null
                    && existingStatus != null
                    && existingBlock != null
                    && existingBurn != null
                    && existingReset != null)
                {
                    existing.GetComponent<RectTransform>().sizeDelta =
                        new Vector2(680f, 170f);
                    RectTransform statusRect =
                        existingStatus.GetComponent<RectTransform>();
                    statusRect.sizeDelta = new Vector2(640f, 64f);
                    statusRect.anchoredPosition = new Vector2(0f, 42f);
                    existingStatus.fontSize = 19f;
                    ConfigureSelectorReferences(
                        existingSelector,
                        runner,
                        block,
                        burn,
                        existingBlock,
                        existingBurn,
                        existingReset,
                        existingStatus);
                    return;
                }

                UnityEngine.Object.DestroyImmediate(existing);
            }

            GameObject panel = CreateUiObject(
                "DeckProfileSelectorPanel",
                canvas.transform,
                new Vector2(680f, 170f));
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 1f);
            panelRect.anchorMax = new Vector2(0.5f, 1f);
            panelRect.pivot = new Vector2(0.5f, 1f);
            panelRect.anchoredPosition = new Vector2(0f, -16f);
            Image panelImage = panel.AddComponent<Image>();
            panelImage.color = new Color(0.04f, 0.06f, 0.09f, 0.94f);

            TMP_Text status = CreateText(
                panel.transform,
                "DeckProfileStatus",
                "시작 덱을 선택하세요.",
                new Vector2(0f, 42f),
                new Vector2(640f, 64f));
            status.fontSize = 19f;
            Button blockButton = CreateButton(
                panel.transform,
                "SelectBlockDeckButton",
                "방밀 덱",
                new Vector2(-205f, -22f));
            Button burnButton = CreateButton(
                panel.transform,
                "SelectBurnDeckButton",
                "화상 덱",
                new Vector2(0f, -22f));
            Button resetButton = CreateButton(
                panel.transform,
                "ResetDeckComparisonButton",
                "비교 초기화",
                new Vector2(205f, -22f));

            CardDeckProfileSelector selector =
                panel.AddComponent<CardDeckProfileSelector>();
            ConfigureSelectorReferences(
                selector,
                runner,
                block,
                burn,
                blockButton,
                burnButton,
                resetButton,
                status);
        }

        private static void ConfigureSelectorReferences(
            CardDeckProfileSelector selector,
            CardDuelRunner runner,
            CardDeckProfileData block,
            CardDeckProfileData burn,
            Button blockButton,
            Button burnButton,
            Button resetButton,
            TMP_Text status)
        {
            var serialized = new SerializedObject(selector);
            serialized.FindProperty("_cardDuel").objectReferenceValue = runner;
            serialized.FindProperty("_blockProfile").objectReferenceValue = block;
            serialized.FindProperty("_burnProfile").objectReferenceValue = burn;
            serialized.FindProperty("_blockButton").objectReferenceValue = blockButton;
            serialized.FindProperty("_burnButton").objectReferenceValue = burnButton;
            serialized.FindProperty("_resetButton").objectReferenceValue = resetButton;
            serialized.FindProperty("_statusText").objectReferenceValue = status;
            serialized.FindProperty("_useFixedSeed").boolValue = false;
            serialized.FindProperty("_fixedSeed").intValue = 12345;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(selector);
        }

        private static GameObject CreateUiObject(
            string name,
            Transform parent,
            Vector2 size)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);
            gameObject.GetComponent<RectTransform>().sizeDelta = size;
            return gameObject;
        }

        private static TMP_Text CreateText(
            Transform parent,
            string name,
            string value,
            Vector2 position,
            Vector2 size)
        {
            GameObject textObject = CreateUiObject(name, parent, size);
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            var text = textObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = 23f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            return text;
        }

        private static Button CreateButton(
            Transform parent,
            string name,
            string label,
            Vector2 position)
        {
            GameObject buttonObject = CreateUiObject(
                name,
                parent,
                new Vector2(180f, 54f));
            buttonObject.GetComponent<RectTransform>().anchoredPosition = position;
            Image image = buttonObject.AddComponent<Image>();
            image.color = new Color(0.16f, 0.31f, 0.46f, 1f);
            Button button = buttonObject.AddComponent<Button>();
            CreateText(
                buttonObject.transform,
                "Label",
                label,
                Vector2.zero,
                new Vector2(170f, 46f));
            return button;
        }

        private static T FindSingleComponent<T>(Scene scene)
            where T : Component
        {
            var matches = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                matches.AddRange(root.GetComponentsInChildren<T>(true));
            }

            if (matches.Count != 1)
            {
                throw new InvalidOperationException(
                    $"The active Scene must contain exactly one {typeof(T).Name}; "
                    + $"found {matches.Count}.");
            }

            return matches[0];
        }

        private static T FindFirstComponent<T>(Scene scene)
            where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T match = root.GetComponentInChildren<T>(true);
                if (match != null)
                {
                    return match;
                }
            }

            throw new InvalidOperationException(
                $"The active Scene has no {typeof(T).Name}.");
        }

        private static GameObject FindGameObject(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < transforms.Length; i++)
                {
                    if (transforms[i].name == name)
                    {
                        return transforms[i].gameObject;
                    }
                }
            }

            return null;
        }

        private static void ClearCardArray(
            UnityEngine.Object owner,
            string propertyName)
        {
            var serialized = new SerializedObject(owner);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null || !property.isArray)
            {
                throw new InvalidOperationException(
                    $"{owner.GetType().Name}.{propertyName} is not a serialized array.");
            }

            property.arraySize = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(owner);
        }

        private static void SetObjectReference(
            UnityEngine.Object owner,
            string propertyName,
            UnityEngine.Object value)
        {
            var serialized = new SerializedObject(owner);
            serialized.FindProperty(propertyName).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(owner);
        }

        private static void SetBoolean(
            UnityEngine.Object owner,
            string propertyName,
            bool value)
        {
            var serialized = new SerializedObject(owner);
            serialized.FindProperty(propertyName).boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(owner);
        }

        private static void SetInteger(
            UnityEngine.Object owner,
            string propertyName,
            int value)
        {
            var serialized = new SerializedObject(owner);
            serialized.FindProperty(propertyName).intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(owner);
        }

    }
}
