using System.Collections.Generic;
using Game.Cards;
using Game.UI.Cards;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    [Category("UI")]
    public sealed class CardHandPresenterTests
    {
        private readonly List<Object> createdObjects = new List<Object>();
        private GameObject root;
        private RectTransform container;
        private CardHandPresenter presenter;
        private CardView prefab;
        private Text emptyHandText;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("CardHandPresenterTestRoot");
            createdObjects.Add(root);
            container = new GameObject(
                "Container",
                typeof(RectTransform)).GetComponent<RectTransform>();
            container.transform.SetParent(root.transform, false);
            container.sizeDelta = new Vector2(800f, 220f);
            HorizontalLayoutGroup layout = container.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            prefab = CreateCardViewPrefab();
            prefab.gameObject.SetActive(false);
            emptyHandText = new GameObject(
                "EmptyHand",
                typeof(RectTransform),
                typeof(Text)).GetComponent<Text>();
            emptyHandText.transform.SetParent(root.transform, false);

            presenter = root.AddComponent<CardHandPresenter>();
            Assert.That(
                presenter.Initialize(container, prefab, emptyHandText),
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
        public void HandChanges_UpdateDistinctViewsInRuntimeOrderAndReusePool()
        {
            CardData shared = CreateAttackData("shared");
            var deck = new DeckRuntime(
                new[] { shared, shared, shared, shared, shared });
            deck.Draw(5);
            var clicked = new List<CardRuntime>();

            Assert.That(
                presenter.Bind(deck, clicked.Add, _ => true),
                Is.True);
            Assert.That(presenter.VisibleCardCount, Is.EqualTo(5));

            for (int index = 0; index < deck.Hand.Count; index++)
            {
                Assert.That(
                    presenter.GetVisibleCardView(index).BoundCard,
                    Is.SameAs(deck.Hand[index]));
                if (index > 0)
                {
                    Assert.That(
                        presenter.GetVisibleCardView(index).BoundCard,
                        Is.Not.SameAs(
                            presenter.GetVisibleCardView(index - 1).BoundCard));
                }
            }

            CardView firstView = presenter.GetVisibleCardView(0);
            firstView.GetComponentInChildren<Button>().onClick.Invoke();
            Assert.That(clicked, Is.EqualTo(new[] { deck.Hand[0] }));

            deck.DiscardHand();
            Assert.That(presenter.VisibleCardCount, Is.Zero);

            deck.Draw(5);
            Assert.That(presenter.VisibleCardCount, Is.EqualTo(5));
            Assert.That(presenter.GetVisibleCardView(0), Is.SameAs(firstView));
        }

        [Test]
        public void DisableAndEnable_RefreshesWithoutDuplicateClickHandlers()
        {
            CardData data = CreateAttackData("single");
            var deck = new DeckRuntime(new[] { data });
            deck.Draw(1);
            int clicks = 0;
            Assert.That(
                presenter.Bind(deck, _ => clicks++, _ => true),
                Is.True);

            presenter.enabled = false;
            Assert.That(
                presenter.GetVisibleCardView(0)
                    .GetComponentInChildren<Button>()
                    .interactable,
                Is.False);
            deck.DiscardHand();
            deck.Draw(1);
            presenter.enabled = true;
            presenter.GetVisibleCardView(0)
                .GetComponentInChildren<Button>()
                .onClick.Invoke();

            Assert.That(presenter.VisibleCardCount, Is.EqualTo(1));
            Assert.That(clicks, Is.EqualTo(1));
        }

        [Test]
        public void FiveCards_NarrowContainer_UsesCenteredBoundedFan()
        {
            CardData shared = CreateAttackData("shared");
            var deck = new DeckRuntime(new[] { shared, shared, shared, shared, shared });
            deck.Draw(5);

            Assert.That(presenter.Bind(deck, _ => { }, _ => true), Is.True);
            Assert.That(presenter.VisibleCardCount, Is.EqualTo(5));
            Assert.That(
                presenter.CurrentCardScale,
                Is.EqualTo(1f).Within(0.001f));

            for (int index = 0; index < presenter.VisibleCardCount; index++)
            {
                Assert.That(
                    presenter.GetVisibleCardView(index).transform.localScale.x,
                    Is.EqualTo(presenter.CurrentCardScale).Within(0.001f));
            }

            RectTransform first = presenter.GetVisibleCardView(0).GetComponent<RectTransform>();
            RectTransform last = presenter.GetVisibleCardView(presenter.VisibleCardCount - 1).GetComponent<RectTransform>();
            float firstLeft = first.anchoredPosition.x - first.rect.width * first.pivot.x * presenter.CurrentCardScale;
            float lastRight = last.anchoredPosition.x + last.rect.width * (1f - last.pivot.x) * presenter.CurrentCardScale;
            Assert.That(firstLeft, Is.GreaterThanOrEqualTo(container.rect.xMin - 0.01f));
            Assert.That(lastRight, Is.LessThanOrEqualTo(container.rect.xMax + 0.01f));
            Assert.That(
                firstLeft - container.rect.xMin,
                Is.EqualTo(container.rect.xMax - lastRight).Within(0.01f));
            Assert.That(first.localEulerAngles.z, Is.Not.EqualTo(0f));
            Assert.That(last.localEulerAngles.z, Is.Not.EqualTo(0f));
            Assert.That(
                presenter.GetVisibleCardView(2)
                    .GetComponent<RectTransform>()
                    .anchoredPosition.y,
                Is.GreaterThan(first.anchoredPosition.y));
        }

        [Test]
        public void ContainerWidthChanges_RecalculatesTheHandScale()
        {
            CardData shared = CreateAttackData("shared");
            var deck = new DeckRuntime(new[] { shared, shared, shared, shared, shared });
            deck.Draw(5);
            Assert.That(presenter.Bind(deck, _ => { }, _ => true), Is.True);
            float previousFirstX = presenter.GetVisibleCardView(0)
                .GetComponent<RectTransform>()
                .anchoredPosition.x;

            container.sizeDelta = new Vector2(600f, 220f);
            presenter.SendMessage("LateUpdate", SendMessageOptions.RequireReceiver);

            Assert.That(
                presenter.CurrentCardScale,
                Is.EqualTo(1f).Within(0.001f));
            Assert.That(
                presenter.GetVisibleCardView(0)
                    .GetComponent<RectTransform>()
                    .anchoredPosition.x,
                Is.GreaterThan(previousFirstX));
        }

        [Test]
        public void EmptyHandMessage_RequiresBothEmptyDeckViewAndPhasePermission()
        {
            var deck = new DeckRuntime(new[] { CreateAttackData("single") });
            Assert.That(presenter.Bind(deck, _ => { }, _ => true), Is.True);
            Assert.That(emptyHandText.gameObject.activeSelf, Is.True);

            presenter.SetEmptyHandMessageVisible(false);
            Assert.That(emptyHandText.gameObject.activeSelf, Is.False);

            presenter.SetEmptyHandMessageVisible(true);
            Assert.That(emptyHandText.gameObject.activeSelf, Is.True);
            deck.Draw(1);
            Assert.That(emptyHandText.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void ApprovedMvpArtworkArray_BindsEveryVisibleCardToItsDedicatedSprite()
        {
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
            var cards = new CardData[cardIds.Length];
            for (int index = 0; index < cards.Length; index++)
            {
                cards[index] = AssetDatabase.LoadAssetAtPath<CardData>(
                    "Assets/ScriptableObjects/Cards/" + cardIds[index] + ".asset");
                Assert.That(cards[index], Is.Not.Null, cardIds[index]);
                Assert.That(cards[index].Artwork, Is.Not.Null, cardIds[index]);
            }

            var deck = new DeckRuntime(cards);
            Assert.That(deck.Draw(cards.Length), Is.EqualTo(cards.Length));
            Assert.That(presenter.Bind(deck, _ => { }, _ => true), Is.True);
            Assert.That(presenter.VisibleCardCount, Is.EqualTo(cards.Length));

            for (int index = 0; index < presenter.VisibleCardCount; index++)
            {
                CardView visibleView = presenter.GetVisibleCardView(index);
                CardRuntime boundCard = visibleView.BoundCard;
                Image artworkImage = visibleView.transform
                    .Find("Artwork")
                    .GetComponent<Image>();
                Assert.That(artworkImage.sprite, Is.SameAs(boundCard.Data.Artwork));
                Assert.That(artworkImage.enabled, Is.True);
            }
        }

        private CardData CreateAttackData(string id)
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
            data.DisplayName = id;
            data.Description = "Deal damage.";
            data.Cost = 1;
            data.CardType = CardType.Attack;
            data.TargetType = CardTargetType.SingleEnemy;
            data.Effects = new[] { effect };
            data.Rarity = CardRarity.Common;
            data.Tags = System.Array.Empty<string>();
            return data;
        }

        private CardView CreateCardViewPrefab()
        {
            var viewObject = new GameObject(
                "CardViewPrefab",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button),
                typeof(CardView));
            createdObjects.Add(viewObject);
            viewObject.transform.SetParent(root.transform, false);
            viewObject.GetComponent<RectTransform>().sizeDelta = new Vector2(230f, 200f);
            CardView cardView = viewObject.GetComponent<CardView>();

            Image artwork = CreateChild<Image>(viewObject.transform, "Artwork");
            Text cost = CreateChild<Text>(viewObject.transform, "Cost");
            Text cardName = CreateChild<Text>(viewObject.transform, "Name");
            Text description = CreateChild<Text>(viewObject.transform, "Description");
            Text cardType = CreateChild<Text>(viewObject.transform, "Type");
            Assert.That(
                cardView.Initialize(
                    viewObject.GetComponent<Button>(),
                    artwork,
                    cost,
                    cardName,
                    description,
                    cardType),
                Is.True);
            return cardView;
        }

        private static T CreateChild<T>(Transform parent, string objectName)
            where T : Component
        {
            var target = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(T));
            target.transform.SetParent(parent, false);
            return target.GetComponent<T>();
        }
    }
}
