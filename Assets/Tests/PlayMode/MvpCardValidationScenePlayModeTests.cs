#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using Game.Battle;
using Game.Cards;
using Game.Development;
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
        public IEnumerator DevCardGame_SelectsApprovedArchetypeProfiles()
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
            CardDeckProfileSelector selector =
                FindComponent<CardDeckProfileSelector>(scene);
            Assert.That(mode, Is.Not.Null);
            Assert.That(runner, Is.Not.Null);
            Assert.That(selector, Is.Not.Null);
            Assert.That(
                ReadPrivateField<bool>(runner, "_useFixedSessionSeed"),
                Is.False,
                "Normal development play must start with a fresh random seed.");
            Assert.That(
                ReadPrivateField<bool>(selector, "_useFixedSeed"),
                Is.False,
                "The profile selector must not re-enable deterministic shuffling.");

            CardData[] starterDeck =
                ReadPrivateField<CardData[]>(mode, "_starterDeck");
            CardData[] duelDeck =
                ReadPrivateField<CardData[]>(runner, "_deckComposition");
            Assert.That(starterDeck, Is.Empty);
            Assert.That(duelDeck, Is.Empty);
            Assert.That(runner.CanStartDuel, Is.False);

            selector.SelectBlockProfile();
            AssertProfile(runner, "deck.starter.block");
            Assert.That(Count(runner.PlayerDeck.Cards, "card.shield_bash"), Is.EqualTo(1));
            Assert.That(Count(runner.PlayerDeck.Cards, "card.incendiary_round"), Is.Zero);

            CardData earnedCard = runner.PlayerDeck.Cards[0];
            runner.PlayerDeck.Add(earnedCard);
            selector.SelectBlockProfile();
            Assert.That(runner.PlayerDeck.Cards, Has.Count.EqualTo(15));

            selector.SelectBurnProfile();
            Assert.That(runner.SelectedDeckProfileId, Is.EqualTo("deck.starter.block"));
            Assert.That(runner.RequiredBasicAttackSlotCount, Is.EqualTo(4));
            Assert.That(runner.PlayerDeck.Cards, Has.Count.EqualTo(15));
            Assert.That(runner.PlayerDeck.Cards[14], Is.SameAs(earnedCard));
            Assert.That(Count(runner.PlayerDeck.Cards, "card.shield_bash"), Is.EqualTo(1));
            Assert.That(Count(runner.PlayerDeck.Cards, "card.incendiary_round"), Is.Zero);

            Scene cleanupScene =
                SceneManager.CreateScene("MvpCardValidationCleanup");
            SceneManager.SetActiveScene(cleanupScene);
            AsyncOperation unload = SceneManager.UnloadSceneAsync(scene);
            while (unload != null && !unload.isDone)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator DevCardGame_SelectsApprovedBurnProfile_OnFreshRun()
        {
            Scene scene = EditorSceneManager.LoadSceneInPlayMode(
                ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;

            CardDuelRunner runner = FindComponent<CardDuelRunner>(scene);
            CardDeckProfileSelector selector =
                FindComponent<CardDeckProfileSelector>(scene);
            Assert.That(runner, Is.Not.Null);
            Assert.That(selector, Is.Not.Null);

            selector.SelectBurnProfile();
            AssertProfile(runner, "deck.starter.burn");
            Assert.That(
                Count(runner.PlayerDeck.Cards, "card.incendiary_round"),
                Is.EqualTo(1));
            Assert.That(
                Count(runner.PlayerDeck.Cards, "card.shield_bash"),
                Is.Zero);

            Scene cleanupScene =
                SceneManager.CreateScene("MvpCardBurnValidationCleanup");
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

        private static void AssertProfile(
            CardDuelRunner runner,
            string expectedProfileId)
        {
            Assert.That(runner.SelectedDeckProfileId, Is.EqualTo(expectedProfileId));
            Assert.That(runner.RequiredBasicAttackSlotCount, Is.EqualTo(4));
            Assert.That(runner.PlayerDeck.Cards, Has.Count.EqualTo(14));
            Assert.That(runner.CanStartDuel, Is.True);
            Assert.That(
                Count(runner.PlayerDeck.Cards, BasicAttackCardCatalog.SlotCardId),
                Is.EqualTo(4));
            Assert.That(Count(runner.PlayerDeck.Cards, "card.basic_defense"), Is.EqualTo(4));
            Assert.That(Count(runner.PlayerDeck.Cards, "card.extra_draw"), Is.EqualTo(1));
            Assert.That(Count(runner.PlayerDeck.Cards, "card.slow"), Is.EqualTo(1));
        }

        private static int Count(
            System.Collections.Generic.IReadOnlyList<CardData> cards,
            string id)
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
