using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Infrastructure.Randomness;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Verifies CARD-003 draw, shuffle, recycling, and hand-discard behavior.
    /// </summary>
    public sealed class DeckRuntimeFlowTests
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
        public void Draw_FiveCards_MovesFiveCardsToHandFromTop()
        {
            DeckRuntime deck = CreateDeck(5);

            int drawn = deck.Draw(5);

            Assert.That(drawn, Is.EqualTo(5));
            Assert.That(deck.DrawPile, Is.Empty);
            Assert.That(deck.Hand, Has.Count.EqualTo(5));
            Assert.That(deck.Hand[0].Data.Id, Is.EqualTo("card-4"));
            Assert.That(deck.Hand[4].Data.Id, Is.EqualTo("card-0"));
        }

        [Test]
        public void Draw_WhenDrawPileRunsOut_RecyclesAndShufflesDiscardPile()
        {
            DeckRuntime deck = CreateDeck(5, new SequenceRandomProvider(0, 0));
            deck.Draw(3);
            deck.DiscardHand();

            int eventCount = 0;
            deck.OnCardsChanged += () => eventCount++;

            int drawn = deck.Draw(4);

            Assert.That(drawn, Is.EqualTo(4));
            Assert.That(deck.Hand, Has.Count.EqualTo(4));
            Assert.That(
                GetIds(deck.Hand),
                Is.EqualTo(new[] { "card-1", "card-0", "card-4", "card-2" }));
            Assert.That(deck.DrawPile, Has.Count.EqualTo(1));
            Assert.That(deck.DrawPile[0].Data.Id, Is.EqualTo("card-3"));
            Assert.That(deck.DiscardPile, Is.Empty);
            Assert.That(eventCount, Is.EqualTo(1));
        }

        [Test]
        public void Draw_WhenAllCardsAreInsufficient_DrawsOnlyAvailableCards()
        {
            DeckRuntime deck = CreateDeck(3);

            int drawn = deck.Draw(5);

            Assert.That(drawn, Is.EqualTo(3));
            Assert.That(deck.Hand, Has.Count.EqualTo(3));
            Assert.That(deck.DrawPile, Is.Empty);
            Assert.That(deck.DiscardPile, Is.Empty);
        }

        [Test]
        public void TryDiscardFromHand_UsesExactRuntimeInstance()
        {
            CardData duplicate = CreateValidCard("duplicate");
            DeckRuntime deck = new DeckRuntime(
                new[] { duplicate, duplicate },
                new SequenceRandomProvider());
            deck.Draw(2);
            CardRuntime selected = deck.Hand[0];
            CardRuntime remaining = deck.Hand[1];

            bool discarded = deck.TryDiscardFromHand(selected);

            Assert.That(discarded, Is.True);
            Assert.That(deck.Hand, Has.Count.EqualTo(1));
            Assert.That(deck.Hand[0], Is.SameAs(remaining));
            Assert.That(deck.DiscardPile, Has.Count.EqualTo(1));
            Assert.That(deck.DiscardPile[0], Is.SameAs(selected));
            Assert.That(selected, Is.Not.SameAs(remaining));
        }

        [Test]
        public void DiscardHand_MovesAllCardsInHandOrder()
        {
            DeckRuntime deck = CreateDeck(4);
            deck.Draw(3);
            CardRuntime first = deck.Hand[0];
            CardRuntime second = deck.Hand[1];
            CardRuntime third = deck.Hand[2];
            int eventCount = 0;
            deck.OnCardsChanged += () => eventCount++;

            int discarded = deck.DiscardHand();

            Assert.That(discarded, Is.EqualTo(3));
            Assert.That(deck.Hand, Is.Empty);
            Assert.That(deck.DiscardPile, Is.EqualTo(new[] { first, second, third }));
            Assert.That(eventCount, Is.EqualTo(1));
        }

        [Test]
        public void ShuffleDrawPile_PreservesInstancesAndIsDeterministic()
        {
            DeckRuntime first = CreateDeck(4, new SequenceRandomProvider(1, 0, 1));
            DeckRuntime second = CreateDeck(4, new SequenceRandomProvider(1, 0, 1));
            HashSet<CardRuntime> originalInstances = new HashSet<CardRuntime>(first.DrawPile);

            first.ShuffleDrawPile();
            second.ShuffleDrawPile();

            Assert.That(first.DrawPile, Has.Count.EqualTo(4));
            Assert.That(first.DrawPile, Is.EquivalentTo(originalInstances));
            Assert.That(GetIds(first.DrawPile), Is.EqualTo(GetIds(second.DrawPile)));
            Assert.That(GetIds(first.DrawPile), Is.Not.EqualTo(
                new[] { "card-0", "card-1", "card-2", "card-3" }));
        }

        [Test]
        public void Operations_RaiseOneEventOnlyWhenStateChanges()
        {
            DeckRuntime deck = CreateDeck(3, new SequenceRandomProvider(0, 0));
            DeckRuntime foreignDeck = CreateDeck(1);
            int eventCount = 0;
            deck.OnCardsChanged += () => eventCount++;

            deck.ShuffleDrawPile();
            Assert.That(eventCount, Is.EqualTo(1));

            Assert.That(deck.Draw(1), Is.EqualTo(1));
            Assert.That(eventCount, Is.EqualTo(2));

            Assert.That(deck.TryDiscardFromHand(deck.Hand[0]), Is.True);
            Assert.That(eventCount, Is.EqualTo(3));

            Assert.That(deck.Draw(0), Is.Zero);
            Assert.That(deck.TryDiscardFromHand(null), Is.False);
            Assert.That(deck.TryDiscardFromHand(foreignDeck.DrawPile[0]), Is.False);
            Assert.That(deck.DiscardHand(), Is.Zero);
            Assert.That(eventCount, Is.EqualTo(3));
        }

        [Test]
        public void EmptyAndSingleCardShuffle_AreNoOps()
        {
            DeckRuntime empty = CreateDeck(0);
            DeckRuntime single = CreateDeck(1);
            int emptyEvents = 0;
            int singleEvents = 0;
            empty.OnCardsChanged += () => emptyEvents++;
            single.OnCardsChanged += () => singleEvents++;

            empty.ShuffleDrawPile();
            single.ShuffleDrawPile();

            Assert.That(emptyEvents, Is.Zero);
            Assert.That(singleEvents, Is.Zero);
            Assert.That(empty.Draw(1), Is.Zero);
            Assert.That(emptyEvents, Is.Zero);
            Assert.That(single.DrawPile, Has.Count.EqualTo(1));
        }

        [Test]
        public void Draw_NegativeCount_ThrowsWithoutChangingState()
        {
            DeckRuntime deck = CreateDeck(2);

            Assert.That(
                () => deck.Draw(-1),
                Throws.TypeOf<ArgumentOutOfRangeException>()
                    .With.Property(nameof(ArgumentOutOfRangeException.ParamName))
                    .EqualTo("count"));
            Assert.That(deck.DrawPile, Has.Count.EqualTo(2));
            Assert.That(deck.Hand, Is.Empty);
        }

        [Test]
        public void Constructor_NullRandomProvider_ThrowsArgumentNullException()
        {
            Assert.That(
                () => new DeckRuntime(Array.Empty<CardData>(), null),
                Throws.TypeOf<ArgumentNullException>()
                    .With.Property(nameof(ArgumentNullException.ParamName))
                    .EqualTo("randomProvider"));
        }

        [Test]
        public void ShuffleDrawPile_OutOfRangeRandomResult_ThrowsWithoutChangingState()
        {
            DeckRuntime deck = CreateDeck(3, new SequenceRandomProvider(3));
            CardRuntime[] original = Copy(deck.DrawPile);
            int eventCount = 0;
            deck.OnCardsChanged += () => eventCount++;

            Assert.That(
                () => deck.ShuffleDrawPile(),
                Throws.TypeOf<InvalidOperationException>()
                    .With.Message.Contains("[0, 3)"));
            Assert.That(deck.DrawPile, Is.EqualTo(original));
            Assert.That(eventCount, Is.Zero);
        }

        [Test]
        public void Draw_InvalidRandomDuringRecycle_ThrowsWithoutChangingZones()
        {
            DeckRuntime deck = CreateDeck(3, new SequenceRandomProvider(2));
            deck.Draw(2);
            deck.DiscardHand();
            CardRuntime[] originalDrawPile = Copy(deck.DrawPile);
            CardRuntime[] originalDiscardPile = Copy(deck.DiscardPile);
            int eventCount = 0;
            deck.OnCardsChanged += () => eventCount++;

            Assert.That(
                () => deck.Draw(2),
                Throws.TypeOf<InvalidOperationException>());
            Assert.That(deck.DrawPile, Is.EqualTo(originalDrawPile));
            Assert.That(deck.Hand, Is.Empty);
            Assert.That(deck.DiscardPile, Is.EqualTo(originalDiscardPile));
            Assert.That(eventCount, Is.Zero);
        }

        private DeckRuntime CreateDeck(
            int count,
            IRandomProvider randomProvider = null)
        {
            List<CardData> cards = new List<CardData>();
            for (int index = 0; index < count; index++)
            {
                cards.Add(CreateValidCard($"card-{index}"));
            }

            return new DeckRuntime(
                cards,
                randomProvider ?? new SequenceRandomProvider());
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

        private static string[] GetIds(IReadOnlyList<CardRuntime> cards)
        {
            string[] ids = new string[cards.Count];
            for (int index = 0; index < cards.Count; index++)
            {
                ids[index] = cards[index].Data.Id;
            }

            return ids;
        }

        private static CardRuntime[] Copy(IReadOnlyList<CardRuntime> cards)
        {
            CardRuntime[] copy = new CardRuntime[cards.Count];
            for (int index = 0; index < cards.Count; index++)
            {
                copy[index] = cards[index];
            }

            return copy;
        }

        /// <summary>
        /// Returns predetermined range values so shuffle results are reproducible.
        /// </summary>
        private sealed class SequenceRandomProvider : IRandomProvider
        {
            private readonly Queue<int> _rangeValues;

            public SequenceRandomProvider(params int[] rangeValues)
            {
                _rangeValues = new Queue<int>(rangeValues);
            }

            public int Range(int minInclusive, int maxExclusive)
            {
                return _rangeValues.Count > 0
                    ? _rangeValues.Dequeue()
                    : minInclusive;
            }

            public float Value => 0f;
        }
    }
}
