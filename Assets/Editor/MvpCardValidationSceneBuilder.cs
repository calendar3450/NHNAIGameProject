using System;
using System.Collections.Generic;
using Game.Battle;
using Game.Cards;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Applies the approved eight-card starter deck only to the dedicated card-game
    /// validation Scene. It refuses to save any other active Scene.
    /// </summary>
    public static class MvpCardValidationSceneBuilder
    {
        public const string ScenePath =
            "Assets/Scenes/Development/Dev_CardGame.unity";

        private static readonly string[] StarterDeckCardIds =
        {
            BasicAttackCardCatalog.SlotCardId,
            BasicAttackCardCatalog.SlotCardId,
            BasicAttackCardCatalog.SlotCardId,
            "card.basic_defense",
            "card.basic_defense",
            "card.basic_defense",
            "card.extra_draw",
            "card.slow"
        };

        [MenuItem("Game/Setup/6. Configure MVP Card Validation Scene")]
        public static void Build()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != ScenePath)
            {
                throw new InvalidOperationException(
                    "Open Dev_CardGame before configuring the MVP validation Scene. "
                    + "No other Scene may be saved by this builder.");
            }

            MvpCardContentBuilder.EnsureContent();
            CardData[] starterDeck = LoadStarterDeck();

            BattleModeController modeController =
                FindSingleComponent<BattleModeController>(scene);
            CardDuelRunner cardDuelRunner =
                FindSingleComponent<CardDuelRunner>(scene);
            SetCardArray(modeController, "_starterDeck", starterDeck);
            SetCardArray(cardDuelRunner, "_deckComposition", starterDeck);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath, saveAsCopy: false))
            {
                throw new InvalidOperationException(
                    "Could not save the card validation Scene.");
            }

            AssetDatabase.SaveAssets();
            Debug.Log(
                "[MvpCardValidationSceneBuilder] Dev_CardGame now uses the "
                + "approved eight-card starter deck.");
        }

        internal static CardData[] LoadStarterDeck()
        {
            var cards = new CardData[StarterDeckCardIds.Length];
            for (int index = 0; index < StarterDeckCardIds.Length; index++)
            {
                cards[index] = MvpCardContentBuilder.LoadCard(
                    StarterDeckCardIds[index]);
                if (cards[index] == null)
                {
                    throw new InvalidOperationException(
                        "Missing starter card asset: "
                        + StarterDeckCardIds[index] + ".");
                }
            }

            return cards;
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
                    $"{ScenePath} must contain exactly one {typeof(T).Name}; "
                    + $"found {matches.Count}.");
            }

            return matches[0];
        }

        private static void SetCardArray(
            UnityEngine.Object owner,
            string propertyName,
            CardData[] cards)
        {
            var serializedObject = new SerializedObject(owner);
            SerializedProperty property =
                serializedObject.FindProperty(propertyName);
            if (property == null || !property.isArray)
            {
                throw new InvalidOperationException(
                    $"{owner.GetType().Name}.{propertyName} is not a serialized array.");
            }

            property.arraySize = cards.Length;
            for (int index = 0; index < cards.Length; index++)
            {
                property.GetArrayElementAtIndex(index).objectReferenceValue =
                    cards[index];
            }

            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(owner);
        }
    }
}
