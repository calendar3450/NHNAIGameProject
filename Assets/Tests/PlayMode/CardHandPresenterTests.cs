using System.Collections.Generic;
using Game.Cards;
using Game.UI.Cards;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    [Category("UI")]
    public sealed class CardHandPresenterTests
    {
        private readonly List<Object> createdObjects = new List<Object>();
        private GameObject root;
        private CardHandPresenter presenter;
        private CardView prefab;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("CardHandPresenterTestRoot");
            createdObjects.Add(root);
            RectTransform container = new GameObject(
                "Container",
                typeof(RectTransform)).GetComponent<RectTransform>();
            container.transform.SetParent(root.transform, false);
            prefab = CreateCardViewPrefab();
            prefab.gameObject.SetActive(false);

            presenter = root.AddComponent<CardHandPresenter>();
            Assert.That(presenter.Initialize(container, prefab), Is.True);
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
