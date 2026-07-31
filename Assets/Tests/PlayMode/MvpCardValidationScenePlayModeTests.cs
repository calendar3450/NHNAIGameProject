#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using Game.Battle;
using Game.Cards;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class MvpCardValidationScenePlayModeTests
    {
        private const string ScenePath =
            "Assets/Scenes/Development/Dev_CardGame.unity";

        [UnityTest]
        public IEnumerator DevCardGame_UsesApprovedEightCardStarterDeck()
        {
            Scene scene = EditorSceneManager.LoadSceneInPlayMode(
                ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;

            Assert.That(scene.IsValid(), Is.True);
            Assert.That(scene.name, Is.EqualTo("Dev_CardGame"));
            Assert.That(FindComponent<Camera>(scene), Is.Not.Null);
            Assert.That(FindGameObject(scene, "Global Light 2D"), Is.Not.Null);

            BattleModeController mode =
                FindComponent<BattleModeController>(scene);
            CardDuelRunner runner = FindComponent<CardDuelRunner>(scene);
            Assert.That(mode, Is.Not.Null);
            Assert.That(runner, Is.Not.Null);

            CardData[] starterDeck =
                ReadPrivateField<CardData[]>(mode, "_starterDeck");
            CardData[] duelDeck =
                ReadPrivateField<CardData[]>(runner, "_deckComposition");
            Assert.That(starterDeck, Has.Length.EqualTo(8));
            Assert.That(duelDeck, Is.EqualTo(starterDeck));
            Assert.That(
                Count(starterDeck, BasicAttackCardCatalog.SlotCardId),
                Is.EqualTo(3));
            Assert.That(Count(starterDeck, "card.basic_defense"), Is.EqualTo(3));
            Assert.That(Count(starterDeck, "card.extra_draw"), Is.EqualTo(1));
            Assert.That(Count(starterDeck, "card.slow"), Is.EqualTo(1));

            Scene cleanupScene =
                SceneManager.CreateScene("MvpCardValidationCleanup");
            SceneManager.SetActiveScene(cleanupScene);
            AsyncOperation unload = SceneManager.UnloadSceneAsync(scene);
            while (unload != null && !unload.isDone)
            {
                yield return null;
            }
        }

        private static T FindComponent<T>(Scene scene)
            where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T component = root.GetComponentInChildren<T>(true);
                if (component != null)
                {
                    return component;
                }
            }

            return null;
        }

        private static GameObject FindGameObject(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Transform[] transforms =
                    root.GetComponentsInChildren<Transform>(true);
                foreach (Transform transform in transforms)
                {
                    if (transform.name == name)
                    {
                        return transform.gameObject;
                    }
                }
            }

            return null;
        }

        private static T ReadPrivateField<T>(
            object owner,
            string fieldName)
        {
            FieldInfo field = owner.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName + " is missing.");
            return (T)field.GetValue(owner);
        }

        private static int Count(CardData[] cards, string id)
        {
            int count = 0;
            foreach (CardData card in cards)
            {
                if (card != null && card.Id == id)
                {
                    count++;
                }
            }

            return count;
        }
    }
}
#endif
