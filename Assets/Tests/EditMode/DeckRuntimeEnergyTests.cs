using System;
using Game.Cards;
using Game.Infrastructure.Randomness;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Verifies CARD-004 deck energy initialization, spending, refresh, and events.
    /// </summary>
    public sealed class DeckRuntimeEnergyTests
    {
        [Test]
        public void Constructor_DefaultEnergy_StartsAtThreeOfThree()
        {
            DeckRuntime deck = new DeckRuntime(Array.Empty<CardData>());

            Assert.That(deck.MaxEnergy, Is.EqualTo(DeckRuntime.DefaultMaxEnergy));
            Assert.That(deck.CurrentEnergy, Is.EqualTo(3));
        }

        [Test]
        public void Constructor_InjectedRandomProvider_UsesDefaultEnergy()
        {
            DeckRuntime deck = new DeckRuntime(
                Array.Empty<CardData>(),
                new MinimumRandomProvider());

            Assert.That(deck.MaxEnergy, Is.EqualTo(DeckRuntime.DefaultMaxEnergy));
            Assert.That(deck.CurrentEnergy, Is.EqualTo(3));
        }

        [TestCase(0)]
        [TestCase(5)]
        public void Constructor_CustomMaximum_StartsFull(int maxEnergy)
        {
            DeckRuntime deck = CreateDeck(maxEnergy);

            Assert.That(deck.MaxEnergy, Is.EqualTo(maxEnergy));
            Assert.That(deck.CurrentEnergy, Is.EqualTo(maxEnergy));
        }

        [Test]
        public void Constructor_InjectedRandomProviderAndCustomMaximum_StartsFull()
        {
            DeckRuntime deck = new DeckRuntime(
                Array.Empty<CardData>(),
                new MinimumRandomProvider(),
                4);

            Assert.That(deck.MaxEnergy, Is.EqualTo(4));
            Assert.That(deck.CurrentEnergy, Is.EqualTo(4));
        }

        [Test]
        public void Constructor_NegativeMaximum_ThrowsArgumentOutOfRangeException()
        {
            Assert.That(
                () => CreateDeck(-1),
                Throws.TypeOf<ArgumentOutOfRangeException>()
                    .With.Property(nameof(ArgumentOutOfRangeException.ParamName))
                    .EqualTo("maxEnergy"));
        }

        [Test]
        public void RefreshEnergy_AfterSpending_RestoresMaximum()
        {
            DeckRuntime deck = CreateDeck();
            Assert.That(deck.TrySpendEnergy(2), Is.True);

            deck.RefreshEnergy();

            Assert.That(deck.CurrentEnergy, Is.EqualTo(deck.MaxEnergy));
        }

        [TestCase(1, 2)]
        [TestCase(3, 0)]
        public void TrySpendEnergy_AffordableCost_DeductsExactAmount(
            int amount,
            int expectedEnergy)
        {
            DeckRuntime deck = CreateDeck();

            bool spent = deck.TrySpendEnergy(amount);

            Assert.That(spent, Is.True);
            Assert.That(deck.CurrentEnergy, Is.EqualTo(expectedEnergy));
        }

        [Test]
        public void TrySpendEnergy_WhenInsufficient_ReturnsFalseAndPreservesEnergy()
        {
            DeckRuntime deck = CreateDeck();
            Assert.That(deck.TrySpendEnergy(2), Is.True);
            int energyBeforeFailure = deck.CurrentEnergy;
            int eventCount = 0;
            deck.OnEnergyChanged += _ => eventCount++;

            bool spent = deck.TrySpendEnergy(2);

            Assert.That(spent, Is.False);
            Assert.That(deck.CurrentEnergy, Is.EqualTo(energyBeforeFailure));
            Assert.That(eventCount, Is.Zero);
        }

        [Test]
        public void TrySpendEnergy_ZeroCost_SucceedsWithoutStateChangeOrEvent()
        {
            DeckRuntime deck = CreateDeck();
            int eventCount = 0;
            deck.OnEnergyChanged += _ => eventCount++;

            bool spent = deck.TrySpendEnergy(0);

            Assert.That(spent, Is.True);
            Assert.That(deck.CurrentEnergy, Is.EqualTo(deck.MaxEnergy));
            Assert.That(eventCount, Is.Zero);
        }

        [Test]
        public void TrySpendEnergy_NegativeCost_ThrowsWithoutStateChangeOrEvent()
        {
            DeckRuntime deck = CreateDeck();
            int eventCount = 0;
            deck.OnEnergyChanged += _ => eventCount++;

            Assert.That(
                () => deck.TrySpendEnergy(-1),
                Throws.TypeOf<ArgumentOutOfRangeException>()
                    .With.Property(nameof(ArgumentOutOfRangeException.ParamName))
                    .EqualTo("amount"));
            Assert.That(deck.CurrentEnergy, Is.EqualTo(deck.MaxEnergy));
            Assert.That(eventCount, Is.Zero);
        }

        [Test]
        public void EnergyChanges_RaiseOneEventWithPreviousCurrentAndMaximumValues()
        {
            DeckRuntime deck = CreateDeck();
            EnergyChangedEventArgs lastEvent = null;
            int eventCount = 0;
            deck.OnEnergyChanged += eventArgs =>
            {
                lastEvent = eventArgs;
                eventCount++;
            };

            Assert.That(deck.TrySpendEnergy(2), Is.True);

            Assert.That(eventCount, Is.EqualTo(1));
            Assert.That(lastEvent.PreviousEnergy, Is.EqualTo(3));
            Assert.That(lastEvent.CurrentEnergy, Is.EqualTo(1));
            Assert.That(lastEvent.MaxEnergy, Is.EqualTo(3));

            deck.RefreshEnergy();

            Assert.That(eventCount, Is.EqualTo(2));
            Assert.That(lastEvent.PreviousEnergy, Is.EqualTo(1));
            Assert.That(lastEvent.CurrentEnergy, Is.EqualTo(3));
            Assert.That(lastEvent.MaxEnergy, Is.EqualTo(3));
        }

        [Test]
        public void RefreshEnergy_WhenAlreadyFullOrMaximumIsZero_IsNoOp()
        {
            DeckRuntime fullDeck = CreateDeck();
            DeckRuntime zeroDeck = CreateDeck(0);
            int fullEvents = 0;
            int zeroEvents = 0;
            fullDeck.OnEnergyChanged += _ => fullEvents++;
            zeroDeck.OnEnergyChanged += _ => zeroEvents++;

            fullDeck.RefreshEnergy();
            zeroDeck.RefreshEnergy();

            Assert.That(fullDeck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(zeroDeck.CurrentEnergy, Is.Zero);
            Assert.That(fullEvents, Is.Zero);
            Assert.That(zeroEvents, Is.Zero);
        }

        private static DeckRuntime CreateDeck(
            int maxEnergy = DeckRuntime.DefaultMaxEnergy)
        {
            return new DeckRuntime(Array.Empty<CardData>(), maxEnergy);
        }

        /// <summary>
        /// Supplies valid deterministic values for constructor-overload coverage.
        /// </summary>
        private sealed class MinimumRandomProvider : IRandomProvider
        {
            public int Range(int minInclusive, int maxExclusive)
            {
                return minInclusive;
            }

            public float Value => 0f;
        }
    }
}
