using System;
using System.Collections;
using System.Collections.Generic;
using Game.Cards;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Verifies CARD-002 deck ownership, initialization, and read-only zone contracts.
    /// </summary>
    public sealed class DeckRuntimeTests
    {
        private readonly List<ScriptableObject> _createdObjects = new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (ScriptableObject createdObject in _createdObjects)
            {
                if (createdObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(createdObject);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void Constructor_ValidCards_PopulatesDrawPileInInputOrder()
        {
            CardData first = CreateValidCard("first");
            CardData second = CreateValidCard("second");

            DeckRuntime deck = new DeckRuntime(new[] { first, second });

            Assert.That(deck.DrawPile, Has.Count.EqualTo(2));
            Assert.That(deck.DrawPile[0].Data, Is.SameAs(first));
            Assert.That(deck.DrawPile[1].Data, Is.SameAs(second));
            Assert.That(deck.Hand, Is.Empty);
            Assert.That(deck.DiscardPile, Is.Empty);
            Assert.That(deck.ExhaustPile, Is.Empty);
        }

        [Test]
        public void Constructor_DuplicateDefinition_CreatesDistinctRuntimeInstances()
        {
            CardData card = CreateValidCard("duplicate");

            DeckRuntime deck = new DeckRuntime(new[] { card, card });

            Assert.That(deck.DrawPile[0], Is.Not.SameAs(deck.DrawPile[1]));
            Assert.That(deck.DrawPile[0].Data, Is.SameAs(card));
            Assert.That(deck.DrawPile[1].Data, Is.SameAs(card));
        }

        [Test]
        public void Constructor_EmptyInput_CreatesEmptyZones()
        {
            DeckRuntime deck = new DeckRuntime(Array.Empty<CardData>());

            Assert.That(deck.DrawPile, Is.Empty);
            Assert.That(deck.Hand, Is.Empty);
            Assert.That(deck.DiscardPile, Is.Empty);
            Assert.That(deck.ExhaustPile, Is.Empty);
        }

        [Test]
        public void Constructor_NullInput_ThrowsArgumentNullException()
        {
            Assert.That(
                () => new DeckRuntime(null),
                Throws.TypeOf<ArgumentNullException>()
                    .With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("cards"));
        }

        [Test]
        public void Constructor_NullCard_ThrowsArgumentExceptionWithIndex()
        {
            CardData valid = CreateValidCard("valid");

            Assert.That(
                () => new DeckRuntime(new CardData[] { valid, null }),
                Throws.TypeOf<ArgumentException>()
                    .With.Message.Contains("index 1"));
        }

        [Test]
        public void Constructor_InvalidCard_ThrowsArgumentExceptionWithIndexAndReason()
        {
            CardData valid = CreateValidCard("valid");
            CardData invalid = CreateValidCard("invalid");
            invalid.DisplayName = string.Empty;

            Assert.That(
                () => new DeckRuntime(new[] { valid, invalid }),
                Throws.TypeOf<ArgumentException>()
                    .With.Message.Contains("index 1")
                    .And.Message.Contains("DisplayName"));
        }

        [Test]
        public void Constructor_EnumeratesSourceOnce()
        {
            CardData first = CreateValidCard("first");
            CardData second = CreateValidCard("second");
            CountingEnumerable source = new CountingEnumerable(new[] { first, second });

            DeckRuntime deck = new DeckRuntime(source);

            Assert.That(source.EnumerationCount, Is.EqualTo(1));
            Assert.That(deck.DrawPile, Has.Count.EqualTo(2));
        }

        [Test]
        public void Constructor_SnapshotsSourceCollection()
        {
            CardData first = CreateValidCard("first");
            CardData second = CreateValidCard("second");
            List<CardData> source = new List<CardData> { first };
            DeckRuntime deck = new DeckRuntime(source);

            source[0] = second;
            source.Add(second);
            source.Clear();

            Assert.That(deck.DrawPile, Has.Count.EqualTo(1));
            Assert.That(deck.DrawPile[0].Data, Is.SameAs(first));
        }

        [Test]
        public void PublicZones_CannotBeMutatedThroughCollectionCasts()
        {
            DeckRuntime deck = new DeckRuntime(new[] { CreateValidCard("card") });
            CardRuntime runtime = deck.DrawPile[0];

            AssertReadOnly(deck.DrawPile, runtime);
            AssertReadOnly(deck.Hand, runtime);
            AssertReadOnly(deck.DiscardPile, runtime);
            AssertReadOnly(deck.ExhaustPile, runtime);
        }

        private static void AssertReadOnly(
            IReadOnlyList<CardRuntime> zone,
            CardRuntime runtime)
        {
            Assert.That(zone, Is.InstanceOf<IList<CardRuntime>>());
            IList<CardRuntime> list = (IList<CardRuntime>)zone;
            Assert.That(list.IsReadOnly, Is.True);
            Assert.Throws<NotSupportedException>(() => list.Add(runtime));
        }

        private CardData CreateValidCard(string id)
        {
            CardEffectData effect = Create<CardEffectData>();
            effect.EffectType = CardEffectType.Damage;
            effect.BaseValue = 5;
            effect.Duration = 0f;
            effect.StackCount = 1;
            effect.TargetRule = CardTargetRule.SelectedTarget;

            CardData card = Create<CardData>();
            card.Id = id;
            card.DisplayName = id;
            card.Cost = 1;
            card.CardType = CardType.Attack;
            card.TargetType = CardTargetType.SingleEnemy;
            card.Effects = new[] { effect };
            card.Rarity = CardRarity.Common;
            card.Tags = Array.Empty<string>();
            return card;
        }

        private T Create<T>() where T : ScriptableObject
        {
            T instance = ScriptableObject.CreateInstance<T>();
            _createdObjects.Add(instance);
            return instance;
        }

        /// <summary>
        /// Detects accidental repeated enumeration of the constructor input.
        /// </summary>
        private sealed class CountingEnumerable : IEnumerable<CardData>
        {
            private readonly IEnumerable<CardData> _cards;

            public int EnumerationCount { get; private set; }

            public CountingEnumerable(IEnumerable<CardData> cards)
            {
                _cards = cards;
            }

            public IEnumerator<CardData> GetEnumerator()
            {
                EnumerationCount++;
                return _cards.GetEnumerator();
            }

            IEnumerator IEnumerable.GetEnumerator()
            {
                return GetEnumerator();
            }
        }
    }
}
