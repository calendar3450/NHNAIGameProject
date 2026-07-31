using System.Collections.Generic;
using Game.Cards;
using Game.UI.Cards;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    [Category("UI")]
    public sealed class CardViewTests
    {
        private readonly List<Object> createdObjects = new List<Object>();
        private GameObject root;
        private CardView view;
        private Button button;
        private Image artwork;
        private Text cost;
        private Text cardName;
        private Text description;
        private Text cardType;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("CardViewTestRoot", typeof(RectTransform));
            createdObjects.Add(root);
            view = root.AddComponent<CardView>();
            button = CreateButton("PlayButton");
            artwork = CreateImage("Artwork");
            cost = CreateText("Cost");
            cardName = CreateText("Name");
            description = CreateText("Description");
            cardType = CreateText("Type");
            Assert.That(
                view.Initialize(
                    button,
                    artwork,
                    cost,
                    cardName,
                    description,
                    cardType),
                Is.True);
        }

        [TearDown]
        public void TearDown()
        {
            for (int index = createdObjects.Count - 1; index >= 0; index--)
            {
                Object item = createdObjects[index];
                if (item != null)
                {
                    Object.DestroyImmediate(item);
                }
            }

            createdObjects.Clear();
        }

        [Test]
        public void Bind_DisplaysCardDataAndHandlesMissingArtwork()
        {
            CardRuntime card = CreateCard("attack", artworkSprite: null);

            Assert.That(view.Bind(card, _ => { }), Is.True);

            Assert.That(view.BoundCard, Is.SameAs(card));
            Assert.That(cost.text, Is.EqualTo("1"));
            Assert.That(cardName.text, Is.EqualTo("Attack"));
            Assert.That(description.text, Is.EqualTo("Deal damage."));
            Assert.That(cardType.text, Is.Empty);
            Assert.That(artwork.sprite, Is.Null);
            Assert.That(artwork.enabled, Is.False);
        }

        [Test]
        public void Hover_RaisesOnlyTheCardAndRestoresItsLayoutPose()
        {
            CardRuntime card = CreateCard("hover", artworkSprite: null);
            Assert.That(view.Bind(card, _ => { }), Is.True);
            view.SetLayoutPose(new Vector2(12f, -8f), 6f, 0.8f, 0);
            RectTransform rect = view.GetComponent<RectTransform>();

            view.OnPointerEnter(null);

            Assert.That(view.IsHovered, Is.True);
            Assert.That(rect.anchoredPosition.x, Is.EqualTo(12f).Within(0.001f));
            Assert.That(rect.anchoredPosition.y, Is.GreaterThan(-8f));
            Assert.That(rect.localScale.x, Is.EqualTo(0.92f).Within(0.001f));

            view.OnPointerExit(null);

            Assert.That(view.IsHovered, Is.False);
            Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(12f, -8f)));
            Assert.That(rect.localScale.x, Is.EqualTo(0.8f).Within(0.001f));
        }

        [Test]
        public void NonInteractableCard_StillAllowsHoverButDoesNotSendPlayRequest()
        {
            CardRuntime card = CreateCard("locked", artworkSprite: null);
            int requests = 0;
            Assert.That(view.Bind(card, _ => requests++), Is.True);
            view.SetInteractable(false);

            view.OnPointerEnter(null);
            button.onClick.Invoke();

            Assert.That(view.IsHovered, Is.True);
            Assert.That(button.interactable, Is.False);
            Assert.That(requests, Is.Zero);
        }

        [Test]
        public void Click_RebindDisableAndUnbind_DoNotDuplicateOrRetainRequests()
        {
            CardRuntime first = CreateCard("first", artworkSprite: null);
            CardRuntime second = CreateCard("second", artworkSprite: null);
            var received = new List<CardRuntime>();

            Assert.That(view.Bind(first, received.Add), Is.True);
            button.onClick.Invoke();
            Assert.That(received, Is.EqualTo(new[] { first }));

            Assert.That(view.Bind(second, received.Add), Is.True);
            root.SetActive(false);
            button.onClick.Invoke();
            root.SetActive(true);
            button.onClick.Invoke();

            Assert.That(received, Is.EqualTo(new[] { first, second }));

            view.Unbind();
            button.onClick.Invoke();
            Assert.That(received, Is.EqualTo(new[] { first, second }));
        }

        [Test]
        public void InvalidBind_PreservesExistingValidBinding()
        {
            CardRuntime card = CreateCard("valid", artworkSprite: null);
            int clicks = 0;
            Assert.That(view.Bind(card, _ => clicks++), Is.True);
            LogAssert.Expect(
                LogType.Error,
                "CardView cannot bind a null CardRuntime.");

            Assert.That(view.Bind(null, _ => clicks++), Is.False);
            button.onClick.Invoke();

            Assert.That(view.BoundCard, Is.SameAs(card));
            Assert.That(clicks, Is.EqualTo(1));
        }

        [Test]
        public void RebindPersistentMvpCards_ReplacesArtworkWithoutRetainingPreviousSprite()
        {
            CardData shieldBash = AssetDatabase.LoadAssetAtPath<CardData>(
                "Assets/ScriptableObjects/Cards/card.shield_bash.asset");
            CardData incendiaryRound = AssetDatabase.LoadAssetAtPath<CardData>(
                "Assets/ScriptableObjects/Cards/card.incendiary_round.asset");
            Assert.That(shieldBash, Is.Not.Null);
            Assert.That(incendiaryRound, Is.Not.Null);
            Assert.That(shieldBash.Artwork, Is.Not.Null);
            Assert.That(incendiaryRound.Artwork, Is.Not.Null);
            Assert.That(incendiaryRound.Artwork, Is.Not.SameAs(shieldBash.Artwork));

            Assert.That(view.Bind(new CardRuntime(shieldBash), _ => { }), Is.True);
            Assert.That(artwork.sprite, Is.SameAs(shieldBash.Artwork));
            Assert.That(artwork.enabled, Is.True);

            Assert.That(view.Bind(new CardRuntime(incendiaryRound), _ => { }), Is.True);
            Assert.That(artwork.sprite, Is.SameAs(incendiaryRound.Artwork));
            Assert.That(artwork.sprite, Is.Not.SameAs(shieldBash.Artwork));
            Assert.That(artwork.enabled, Is.True);
        }

        private CardRuntime CreateCard(string id, Sprite artworkSprite)
        {
            CardEffectData effect =
                ScriptableObject.CreateInstance<CardEffectData>();
            createdObjects.Add(effect);
            effect.EffectType = CardEffectType.Damage;
            effect.BaseValue = 5;
            effect.Duration = 0f;
            effect.StackCount = 1;
            effect.TargetRule = CardTargetRule.SelectedTarget;

            CardData data = ScriptableObject.CreateInstance<CardData>();
            createdObjects.Add(data);
            data.Id = id;
            data.DisplayName = "Attack";
            data.Description = "Deal damage.";
            data.Cost = 1;
            data.CardType = CardType.Attack;
            data.TargetType = CardTargetType.SingleEnemy;
            data.Effects = new[] { effect };
            data.Rarity = CardRarity.Common;
            data.Tags = System.Array.Empty<string>();
            data.Artwork = artworkSprite;
            return new CardRuntime(data);
        }

        private Button CreateButton(string objectName)
        {
            var target = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            target.transform.SetParent(root.transform, false);
            return target.GetComponent<Button>();
        }

        private Image CreateImage(string objectName)
        {
            var target = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            target.transform.SetParent(root.transform, false);
            return target.GetComponent<Image>();
        }

        private Text CreateText(string objectName)
        {
            var target = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Text));
            target.transform.SetParent(root.transform, false);
            return target.GetComponent<Text>();
        }
    }
}
