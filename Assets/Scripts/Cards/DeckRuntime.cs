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
        private readonly List<CardRuntime> _runtimeCardsBySourceIndex;
        private readonly IRandomProvider _randomProvider;
        private CardRuntime _reservedCardPlay;
        private PermanentRemovalTransaction _activePermanentRemoval;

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
            _runtimeCardsBySourceIndex = new List<CardRuntime>();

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
                    var runtimeCard = new CardRuntime(card);
                    _drawPile.Add(runtimeCard);
                    _runtimeCardsBySourceIndex.Add(runtimeCard);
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

        public bool TryGetPermanentSourceIndex(
            CardRuntime card,
            out int sourceIndex)
        {
            sourceIndex = card == null
                ? -1
                : _runtimeCardsBySourceIndex.IndexOf(card);
            return sourceIndex >= 0;
        }

        public bool TryPreparePermanentRemoval(
            int sourceIndex,
            out PermanentRemovalTransaction transaction)
        {
            transaction = null;
            if (_activePermanentRemoval != null
                || _reservedCardPlay != null
                || sourceIndex < 0
                || sourceIndex >= _runtimeCardsBySourceIndex.Count)
            {
                return false;
            }

            CardRuntime card = _runtimeCardsBySourceIndex[sourceIndex];
            if (!TryFindZone(
                    card,
                    out PermanentCardZone zone,
                    out int zoneIndex))
            {
                return false;
            }

            transaction = new PermanentRemovalTransaction(
                this,
                sourceIndex,
                card,
                zone,
                zoneIndex);
            _activePermanentRemoval = transaction;
            return true;
        }

        public bool TryApplyPermanentRemoval(
            PermanentRemovalTransaction transaction)
        {
            if (!OwnsActive(transaction)
                || transaction.State != PermanentRemovalState.Prepared)
            {
                return false;
            }

            List<CardRuntime> zone = GetZoneList(transaction.Zone);
            if (transaction.ZoneIndex < 0
                || transaction.ZoneIndex >= zone.Count
                || !ReferenceEquals(zone[transaction.ZoneIndex], transaction.Card))
            {
                return false;
            }

            zone.RemoveAt(transaction.ZoneIndex);
            transaction.State = PermanentRemovalState.Applied;
            return true;
        }

        public bool TryCommitPermanentRemoval(
            PermanentRemovalTransaction transaction)
        {
            if (!OwnsActive(transaction)
                || transaction.State != PermanentRemovalState.Applied)
            {
                return false;
            }

            if (transaction.SourceIndex < 0
                || transaction.SourceIndex >= _runtimeCardsBySourceIndex.Count
                || !ReferenceEquals(
                    _runtimeCardsBySourceIndex[transaction.SourceIndex],
                    transaction.Card))
            {
                return false;
            }

            _runtimeCardsBySourceIndex.RemoveAt(transaction.SourceIndex);
            transaction.State = PermanentRemovalState.Committed;
            _activePermanentRemoval = null;
            return true;
        }

        /// <summary>
        /// Publishes a previously committed removal after the owning composite
        /// transaction has finished. Observer exceptions cannot change commit state.
        /// </summary>
        public void PublishPermanentRemovalCommitted(
            PermanentRemovalTransaction transaction)
        {
            if (transaction == null
                || !ReferenceEquals(transaction.Owner, this)
                || transaction.State != PermanentRemovalState.Committed
                || transaction.WasPublished)
            {
                throw new InvalidOperationException(
                    "Only an unpublished committed permanent removal can be published.");
            }

            transaction.WasPublished = true;
            OnCardsChanged?.Invoke();
        }

        public bool TryRollbackPermanentRemoval(
            PermanentRemovalTransaction transaction)
        {
            if (!OwnsActive(transaction))
            {
                return false;
            }

            if (transaction.State == PermanentRemovalState.Applied)
            {
                List<CardRuntime> zone = GetZoneList(transaction.Zone);
                if (transaction.ZoneIndex < 0
                    || transaction.ZoneIndex > zone.Count)
                {
                    return false;
                }

                zone.Insert(transaction.ZoneIndex, transaction.Card);
            }
            else if (transaction.State != PermanentRemovalState.Prepared)
            {
                return false;
            }

            transaction.State = PermanentRemovalState.RolledBack;
            _activePermanentRemoval = null;
            return true;
        }

        private bool OwnsActive(PermanentRemovalTransaction transaction)
        {
            return transaction != null
                && ReferenceEquals(transaction.Owner, this)
                && ReferenceEquals(_activePermanentRemoval, transaction);
        }

        private bool TryFindZone(
            CardRuntime card,
            out PermanentCardZone zone,
            out int zoneIndex)
        {
            if (TryFindInZone(_drawPile, card, out zoneIndex))
            {
                zone = PermanentCardZone.DrawPile;
                return true;
            }

            if (TryFindInZone(_hand, card, out zoneIndex))
            {
                zone = PermanentCardZone.Hand;
                return true;
            }

            if (TryFindInZone(_discardPile, card, out zoneIndex))
            {
                zone = PermanentCardZone.DiscardPile;
                return true;
            }

            if (TryFindInZone(_exhaustPile, card, out zoneIndex))
            {
                zone = PermanentCardZone.ExhaustPile;
                return true;
            }

            zone = default;
            zoneIndex = -1;
            return false;
        }

        private static bool TryFindInZone(
            List<CardRuntime> zone,
            CardRuntime card,
            out int index)
        {
            index = zone.IndexOf(card);
            return index >= 0;
        }

        private List<CardRuntime> GetZoneList(PermanentCardZone zone)
        {
            switch (zone)
            {
                case PermanentCardZone.DrawPile:
                    return _drawPile;
                case PermanentCardZone.Hand:
                    return _hand;
                case PermanentCardZone.DiscardPile:
                    return _discardPile;
                case PermanentCardZone.ExhaustPile:
                    return _exhaustPile;
                default:
                    throw new ArgumentOutOfRangeException(nameof(zone), zone, null);
            }
        }

        /// <summary>
        /// Restores current energy to the configured maximum.
        /// </summary>
        public void RefreshEnergy()
        {
            if (_reservedCardPlay != null || CurrentEnergy == MaxEnergy)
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

            if (card == null
                || _activePermanentRemoval != null
                || energyCost > CurrentEnergy
                || (_reservedCardPlay != null
                    && !ReferenceEquals(_reservedCardPlay, card)))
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
            ReleaseCardPlayReservation(card);
            NotifyCardPlayCommitted(previousEnergy, energyCost);
            return true;
        }

        /// <summary>
        /// 사전 준비된 드로우와 카드 이동·에너지 소비를 하나의 관찰 가능한
        /// 정산으로 커밋한다.
        /// </summary>
        internal bool TryCommitCardPlay(
            CardRuntime card,
            int energyCost,
            PreparedDraw preparedDraw)
        {
            if (energyCost < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(energyCost),
                    energyCost,
                    "Energy cost cannot be negative.");
            }

            if (card == null
                || preparedDraw == null
                || _activePermanentRemoval != null
                || energyCost > CurrentEnergy
                || (_reservedCardPlay != null
                    && !ReferenceEquals(_reservedCardPlay, card)))
            {
                return false;
            }

            int handIndex = preparedDraw.Hand.IndexOf(card);
            if (handIndex < 0)
            {
                return false;
            }

            int previousEnergy = CurrentEnergy;
            CurrentEnergy -= energyCost;
            preparedDraw.Hand.RemoveAt(handIndex);
            preparedDraw.DiscardPile.Add(card);
            ReplaceContents(_drawPile, preparedDraw.DrawPile);
            ReplaceContents(_hand, preparedDraw.Hand);
            ReplaceContents(_discardPile, preparedDraw.DiscardPile);

            ReleaseCardPlayReservation(card);
            NotifyCardPlayCommitted(previousEnergy, energyCost);
            return true;
        }

        internal bool TryReserveCardPlay(CardRuntime card)
        {
            if (card == null
                || _activePermanentRemoval != null
                || _reservedCardPlay != null
                || !_hand.Contains(card))
            {
                return false;
            }

            _reservedCardPlay = card;
            return true;
        }

        internal void ReleaseCardPlayReservation(CardRuntime card)
        {
            if (ReferenceEquals(_reservedCardPlay, card))
            {
                _reservedCardPlay = null;
            }
        }

        private void NotifyCardPlayCommitted(int previousEnergy, int energyCost)
        {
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
        }

        /// <summary>
        /// Randomizes the current draw pile using an in-place Fisher-Yates shuffle.
        /// Piles containing fewer than two cards are unchanged.
        /// </summary>
        public void ShuffleDrawPile()
        {
            if (_activePermanentRemoval != null
                || _reservedCardPlay != null
                || _drawPile.Count < 2)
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
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(count),
                    count,
                    "Draw count cannot be negative.");
            }

            if (_activePermanentRemoval != null || _reservedCardPlay != null)
            {
                return 0;
            }

            return Draw(count, beforeCommit: null);
        }

        /// <summary>
        /// Prepares the complete draw operation before invoking a prerequisite mutation.
        /// This lets composed card operations preserve energy when shuffle preparation fails.
        /// </summary>
        internal int Draw(int count, Action beforeCommit)
        {
            if (_activePermanentRemoval != null)
            {
                return 0;
            }

            PreparedDraw preparedDraw = PrepareDraw(count);
            beforeCommit?.Invoke();
            if (preparedDraw.DrawnCount > 0)
            {
                ReplaceContents(_drawPile, preparedDraw.DrawPile);
                ReplaceContents(_hand, preparedDraw.Hand);
                ReplaceContents(_discardPile, preparedDraw.DiscardPile);
                OnCardsChanged?.Invoke();
            }

            return preparedDraw.DrawnCount;
        }

        internal PreparedDraw PrepareDraw(int count)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(count),
                    count,
                    "Draw count cannot be negative.");
            }

            if (_activePermanentRemoval != null)
            {
                return new PreparedDraw(
                    new List<CardRuntime>(_drawPile),
                    new List<CardRuntime>(_hand),
                    new List<CardRuntime>(_discardPile),
                    0);
            }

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
                CardRuntime drawnCard = nextDrawPile[topIndex];
                nextDrawPile.RemoveAt(topIndex);
                nextHand.Add(drawnCard);
                drawnCount++;
            }

            return new PreparedDraw(
                nextDrawPile,
                nextHand,
                nextDiscardPile,
                drawnCount);
        }

        /// <summary>
        /// Moves the exact runtime instance from the hand to the discard pile.
        /// </summary>
        public bool TryDiscardFromHand(CardRuntime card)
        {
            if (_activePermanentRemoval != null
                || _reservedCardPlay != null
                || card == null)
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
            if (_activePermanentRemoval != null || _reservedCardPlay != null)
            {
                return 0;
            }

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

        internal sealed class PreparedDraw
        {
            public PreparedDraw(
                List<CardRuntime> drawPile,
                List<CardRuntime> hand,
                List<CardRuntime> discardPile,
                int drawnCount)
            {
                DrawPile = drawPile;
                Hand = hand;
                DiscardPile = discardPile;
                DrawnCount = drawnCount;
            }

            internal List<CardRuntime> DrawPile { get; }

            internal List<CardRuntime> Hand { get; }

            internal List<CardRuntime> DiscardPile { get; }

            public int DrawnCount { get; }
        }

        public enum PermanentCardZone
        {
            DrawPile,
            Hand,
            DiscardPile,
            ExhaustPile
        }

        internal enum PermanentRemovalState
        {
            Prepared,
            Applied,
            Committed,
            RolledBack
        }

        public sealed class PermanentRemovalTransaction
        {
            internal PermanentRemovalTransaction(
                DeckRuntime owner,
                int sourceIndex,
                CardRuntime card,
                PermanentCardZone zone,
                int zoneIndex)
            {
                Owner = owner;
                SourceIndex = sourceIndex;
                Card = card;
                Zone = zone;
                ZoneIndex = zoneIndex;
                State = PermanentRemovalState.Prepared;
            }

            internal DeckRuntime Owner { get; }
            internal PermanentRemovalState State { get; set; }
            internal bool WasPublished { get; set; }

            public int SourceIndex { get; }
            public CardRuntime Card { get; }
            public PermanentCardZone Zone { get; }
            public int ZoneIndex { get; }
        }
    }
}
