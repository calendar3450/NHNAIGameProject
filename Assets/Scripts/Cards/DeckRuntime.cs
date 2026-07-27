using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Game.Infrastructure.Randomness;

namespace Game.Cards
{
    /// <summary>
    /// Owns runtime card instances and moves them between combat deck zones.
    /// The last draw-pile element is the top card so drawing remains O(1).
    /// </summary>
    public sealed class DeckRuntime
    {
        public const int DefaultMaxEnergy = 3;

        private readonly List<CardRuntime> _drawPile;
        private readonly List<CardRuntime> _hand;
        private readonly List<CardRuntime> _discardPile;
        private readonly List<CardRuntime> _exhaustPile;
        private readonly IRandomProvider _randomProvider;

        public IReadOnlyList<CardRuntime> DrawPile { get; }
        public IReadOnlyList<CardRuntime> Hand { get; }
        public IReadOnlyList<CardRuntime> DiscardPile { get; }
        public IReadOnlyList<CardRuntime> ExhaustPile { get; }
        public int MaxEnergy { get; }
        public int CurrentEnergy { get; private set; }

        /// <summary>
        /// Raised once after each successful public operation that changes card zones or order.
        /// </summary>
        public event Action OnCardsChanged;

        /// <summary>
        /// Raised once after a successful operation changes the current energy.
        /// </summary>
        public event Action<EnergyChangedEventArgs> OnEnergyChanged;

        public DeckRuntime(IEnumerable<CardData> cards)
            : this(cards, new UnityRandomProvider(), DefaultMaxEnergy)
        {
        }

        public DeckRuntime(
            IEnumerable<CardData> cards,
            IRandomProvider randomProvider)
            : this(cards, randomProvider, DefaultMaxEnergy)
        {
        }

        public DeckRuntime(
            IEnumerable<CardData> cards,
            int maxEnergy)
            : this(cards, new UnityRandomProvider(), maxEnergy)
        {
        }

        public DeckRuntime(
            IEnumerable<CardData> cards,
            IRandomProvider randomProvider,
            int maxEnergy)
        {
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            if (maxEnergy < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxEnergy),
                    maxEnergy,
                    "Maximum energy cannot be negative.");
            }

            _randomProvider = randomProvider
                ?? throw new ArgumentNullException(nameof(randomProvider));
            MaxEnergy = maxEnergy;
            CurrentEnergy = maxEnergy;
            _drawPile = new List<CardRuntime>();
            _hand = new List<CardRuntime>();
            _discardPile = new List<CardRuntime>();
            _exhaustPile = new List<CardRuntime>();

            int index = 0;
            foreach (CardData card in cards)
            {
                if (card == null)
                {
                    throw new ArgumentException(
                        $"Card at index {index} is null.",
                        nameof(cards));
                }

                try
                {
                    _drawPile.Add(new CardRuntime(card));
                }
                catch (ArgumentException exception)
                {
                    throw new ArgumentException(
                        $"Card at index {index} is invalid: {exception.Message}",
                        nameof(cards),
                        exception);
                }

                index++;
            }

            // Expose wrappers instead of the backing lists so callers cannot mutate deck zones.
            DrawPile = new ReadOnlyCollection<CardRuntime>(_drawPile);
            Hand = new ReadOnlyCollection<CardRuntime>(_hand);
            DiscardPile = new ReadOnlyCollection<CardRuntime>(_discardPile);
            ExhaustPile = new ReadOnlyCollection<CardRuntime>(_exhaustPile);
        }

        /// <summary>
        /// Restores current energy to the configured maximum.
        /// </summary>
        public void RefreshEnergy()
        {
            if (CurrentEnergy == MaxEnergy)
            {
                return;
            }

            int previousEnergy = CurrentEnergy;
            CurrentEnergy = MaxEnergy;
            OnEnergyChanged?.Invoke(
                new EnergyChangedEventArgs(previousEnergy, CurrentEnergy, MaxEnergy));
        }

        /// <summary>
        /// Atomically spends energy when the requested amount is available.
        /// </summary>
        public bool TrySpendEnergy(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(amount),
                    amount,
                    "Energy cost cannot be negative.");
            }

            if (amount == 0)
            {
                return true;
            }

            if (amount > CurrentEnergy)
            {
                return false;
            }

            int previousEnergy = CurrentEnergy;
            CurrentEnergy -= amount;
            OnEnergyChanged?.Invoke(
                new EnergyChangedEventArgs(previousEnergy, CurrentEnergy, MaxEnergy));
            return true;
        }

        /// <summary>
        /// Atomically settles a successfully resolved card play. Energy and the exact
        /// hand instance are validated before either state changes, then both mutations
        /// complete before observers are notified.
        /// </summary>
        internal bool TryCommitCardPlay(CardRuntime card, int energyCost)
        {
            if (energyCost < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(energyCost),
                    energyCost,
                    "Energy cost cannot be negative.");
            }

            if (card == null || energyCost > CurrentEnergy)
            {
                return false;
            }

            int handIndex = _hand.IndexOf(card);
            if (handIndex < 0)
            {
                return false;
            }

            int previousEnergy = CurrentEnergy;
            CurrentEnergy -= energyCost;
            _hand.RemoveAt(handIndex);
            _discardPile.Add(card);

            // Callbacks observe one fully committed state: the card is already in the
            // discard pile and the new energy value is already authoritative.
            if (energyCost > 0)
            {
                OnEnergyChanged?.Invoke(
                    new EnergyChangedEventArgs(
                        previousEnergy,
                        CurrentEnergy,
                        MaxEnergy));
            }

            OnCardsChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Randomizes the current draw pile using an in-place Fisher-Yates shuffle.
        /// Piles containing fewer than two cards are unchanged.
        /// </summary>
        public void ShuffleDrawPile()
        {
            if (_drawPile.Count < 2)
            {
                return;
            }

            // Shuffle a copy first so an invalid provider cannot partially mutate the deck.
            List<CardRuntime> shuffled = new List<CardRuntime>(_drawPile);
            Shuffle(shuffled);
            ReplaceContents(_drawPile, shuffled);
            OnCardsChanged?.Invoke();
        }

        /// <summary>
        /// Draws up to <paramref name="count"/> cards, recycling and shuffling the
        /// discard pile when necessary. Returns the number of cards actually drawn.
        /// </summary>
        public int Draw(int count)
        {
            return Draw(count, beforeCommit: null);
        }

        /// <summary>
        /// Prepares the complete draw operation before invoking a prerequisite mutation.
        /// This lets composed card operations preserve energy when shuffle preparation fails.
        /// </summary>
        internal int Draw(int count, Action beforeCommit)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(count),
                    count,
                    "Draw count cannot be negative.");
            }

            if (count == 0)
            {
                return 0;
            }

            // Work against copies so provider failures do not leave partially moved cards.
            List<CardRuntime> nextDrawPile = new List<CardRuntime>(_drawPile);
            List<CardRuntime> nextHand = new List<CardRuntime>(_hand);
            List<CardRuntime> nextDiscardPile = new List<CardRuntime>(_discardPile);
            int drawnCount = 0;

            while (drawnCount < count)
            {
                if (nextDrawPile.Count == 0)
                {
                    if (nextDiscardPile.Count == 0)
                    {
                        break;
                    }

                    nextDrawPile.AddRange(nextDiscardPile);
                    nextDiscardPile.Clear();
                    if (nextDrawPile.Count > 1)
                    {
                        Shuffle(nextDrawPile);
                    }
                }

                int topIndex = nextDrawPile.Count - 1;
                CardRuntime card = nextDrawPile[topIndex];
                nextDrawPile.RemoveAt(topIndex);
                nextHand.Add(card);
                drawnCount++;
            }

            if (drawnCount == 0)
            {
                beforeCommit?.Invoke();
                return 0;
            }

            beforeCommit?.Invoke();
            ReplaceContents(_drawPile, nextDrawPile);
            ReplaceContents(_hand, nextHand);
            ReplaceContents(_discardPile, nextDiscardPile);
            OnCardsChanged?.Invoke();
            return drawnCount;
        }

        /// <summary>
        /// Moves the exact runtime instance from the hand to the discard pile.
        /// </summary>
        public bool TryDiscardFromHand(CardRuntime card)
        {
            if (card == null)
            {
                return false;
            }

            int index = _hand.IndexOf(card);
            if (index < 0)
            {
                return false;
            }

            _hand.RemoveAt(index);
            _discardPile.Add(card);
            OnCardsChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Moves every card in hand to the discard pile while preserving hand order.
        /// </summary>
        public int DiscardHand()
        {
            int discardedCount = _hand.Count;
            if (discardedCount == 0)
            {
                return 0;
            }

            _discardPile.AddRange(_hand);
            _hand.Clear();
            OnCardsChanged?.Invoke();
            return discardedCount;
        }

        private void Shuffle(List<CardRuntime> cards)
        {
            for (int currentIndex = cards.Count - 1; currentIndex > 0; currentIndex--)
            {
                int selectedIndex = _randomProvider.Range(0, currentIndex + 1);
                if (selectedIndex < 0 || selectedIndex > currentIndex)
                {
                    throw new InvalidOperationException(
                        $"IRandomProvider returned {selectedIndex} outside the requested " +
                        $"range [0, {currentIndex + 1}).");
                }

                CardRuntime selectedCard = cards[selectedIndex];
                cards[selectedIndex] = cards[currentIndex];
                cards[currentIndex] = selectedCard;
            }
        }

        private static void ReplaceContents(
            List<CardRuntime> destination,
            List<CardRuntime> source)
        {
            destination.Clear();
            destination.AddRange(source);
        }
    }
}
