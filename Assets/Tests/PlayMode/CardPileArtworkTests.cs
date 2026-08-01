#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using Game.Cards;
using Game.UI.Cards.Demo;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    [Category("UI")]
    public sealed class CardPileArtworkTests
    {
        private const string ScenePath =
            "Assets/Scenes/Development/Dev_CardGame.unity";

        [UnityTest]
        public IEnumerator ApprovedMvpArtworkArray_BindsThroughRealPileEntryTemplate()
        {
            Scene scene = EditorSceneManager.LoadSceneInPlayMode(
                ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;

            CardPileModalPresenter presenter = FindComponent<CardPileModalPresenter>(scene);
            Assert.That(presenter, Is.Not.Null);
            CardPileModalEntryView entryView = ReadPrivateField<CardPileModalEntryView>(
                presenter,
                "entryPrefab");
            Image artworkImage = ReadPrivateField<Image>(entryView, "artwork");
            Sprite missingArtwork = ReadPrivateField<Sprite>(entryView, "missingArtwork");
            Assert.That(entryView.gameObject.activeSelf, Is.False);
            Assert.That(artworkImage.rectTransform.sizeDelta, Is.EqualTo(new Vector2(128f, 84f)));
            Assert.That(artworkImage.preserveAspect, Is.True);

            string[] cardIds =
            {
                "card.snipe",
                "card.flame_shield",
                "card.shield_bash",
                "card.shield_throw",
                "card.titanium_shield",
                "card.ballistic_plate_upgrade",
                "card.incendiary_round",
                "card.fuel_injection",
                "card.ignite",
                "card.incinerate"
            };

            foreach (string cardId in cardIds)
            {
                CardData card = AssetDatabase.LoadAssetAtPath<CardData>(
                    "Assets/ScriptableObjects/Cards/" + cardId + ".asset");
                Assert.That(card, Is.Not.Null, cardId);
                Assert.That(card.Artwork, Is.Not.Null, cardId);
                Assert.That(card.Artwork, Is.Not.SameAs(missingArtwork), cardId);

                entryView.Bind(new CardPileEntry(card, 1));

                Assert.That(artworkImage.sprite, Is.SameAs(card.Artwork), cardId);
                Assert.That(artworkImage.enabled, Is.True, cardId);
            }

            Scene cleanupScene = SceneManager.CreateScene("CardPileArtworkCleanup");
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

        private static T ReadPrivateField<T>(object owner, string fieldName)
        {
            FieldInfo field = owner.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            return (T)field.GetValue(owner);
        }
    }
}
#endif
