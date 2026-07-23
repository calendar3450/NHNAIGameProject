#if UNITY_EDITOR
using Game.Development;
using Game.UI.Cards;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Tests.EditMode
{
    public sealed class CardUiGeneratedAssetTests
    {
        private const string ScenePath =
            "Assets/Scenes/Development/Dev_CoreCard.unity";
        private const string PrefabPath =
            "Assets/Prefabs/UI/CardView.prefab";

        [Test]
        public void GeneratedCardUiAssets_RetainRequiredReferencesAndControls()
        {
            GameObject prefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null, "Generate the CARD-008 UI assets first.");
            CardView cardView = prefab.GetComponent<CardView>();
            Assert.That(cardView, Is.Not.Null);
            var serializedCardView = new SerializedObject(cardView);
            AssertAssigned(serializedCardView, "playButton");
            AssertAssigned(serializedCardView, "artworkImage");
            AssertAssigned(serializedCardView, "costText");
            AssertAssigned(serializedCardView, "nameText");
            AssertAssigned(serializedCardView, "descriptionText");
            AssertAssigned(serializedCardView, "typeText");

            Scene scene = EditorSceneManager.OpenPreviewScene(ScenePath);

            try
            {
                CardHandPresenter hand =
                    FindComponentInScene<CardHandPresenter>(scene);
                CardBattleHudPresenter hud =
                    FindComponentInScene<CardBattleHudPresenter>(scene);
                CardRuntimeDemoController demo =
                    FindComponentInScene<CardRuntimeDemoController>(scene);

                Assert.That(hand, Is.Not.Null);
                Assert.That(hud, Is.Not.Null);
                Assert.That(demo, Is.Not.Null);

                var serializedHand = new SerializedObject(hand);
                AssertAssigned(serializedHand, "cardContainer");
                Object prefabReference = serializedHand
                    .FindProperty("cardViewPrefab")
                    .objectReferenceValue;
                Assert.That(prefabReference, Is.Not.Null);
                Assert.That(
                    AssetDatabase.GetAssetPath(prefabReference),
                    Is.EqualTo(PrefabPath));
                AssertAssigned(serializedHand, "emptyHandText");

                var serializedHud = new SerializedObject(hud);
                Assert.That(
                    serializedHud.FindProperty("handPresenter")
                        .objectReferenceValue,
                    Is.SameAs(hand));
                AssertAssigned(serializedHud, "endTurnButton");
                AssertAssigned(serializedHud, "completeEnemyTurnButton");

                var serializedDemo = new SerializedObject(demo);
                Assert.That(
                    serializedDemo.FindProperty("cardBattleHud")
                        .objectReferenceValue,
                    Is.SameAs(hud));

                AssertActiveButton(scene, "EndTurnButton");
                AssertActiveButton(scene, "CompleteEnemyTurnButton");
                AssertActiveButton(scene, "Draw5Button");
                AssertActiveButton(scene, "ResetButton");
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
        }

        private static void AssertAssigned(
            SerializedObject serializedObject,
            string propertyName)
        {
            SerializedProperty property =
                serializedObject.FindProperty(propertyName);
            Assert.That(
                property,
                Is.Not.Null,
                $"{serializedObject.targetObject.name}.{propertyName} is missing.");
            Assert.That(
                property.objectReferenceValue,
                Is.Not.Null,
                $"{serializedObject.targetObject.name}.{propertyName} is unassigned.");
        }

        private static void AssertActiveButton(Scene scene, string objectName)
        {
            GameObject target = FindGameObjectInScene(scene, objectName);
            Assert.That(target, Is.Not.Null, $"{objectName} is missing.");
            Assert.That(target.activeSelf, Is.True, $"{objectName} is inactive.");
            Assert.That(target.GetComponent<Button>(), Is.Not.Null);
        }

        private static T FindComponentInScene<T>(Scene scene)
            where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                T component = roots[index].GetComponentInChildren<T>(true);
                if (component != null)
                {
                    return component;
                }
            }

            return null;
        }

        private static GameObject FindGameObjectInScene(
            Scene scene,
            string objectName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                Transform[] transforms =
                    roots[index].GetComponentsInChildren<Transform>(true);
                for (int childIndex = 0;
                     childIndex < transforms.Length;
                     childIndex++)
                {
                    if (transforms[childIndex].name == objectName)
                    {
                        return transforms[childIndex].gameObject;
                    }
                }
            }

            return null;
        }
    }
}
#endif
