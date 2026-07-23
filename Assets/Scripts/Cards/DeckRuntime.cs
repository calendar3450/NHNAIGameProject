using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Game.Cards
{
    /// <summary>
    /// Owns the runtime card instances in every deck zone.
    /// Card movement behavior is intentionally deferred to CARD-003.
    /// </summary>
    public sealed class DeckRuntime
    {
        private readonly List<CardRuntime> _drawPile;
        private readonly List<CardRuntime> _hand;
        private readonly List<CardRuntime> _discardPile;
        private readonly List<CardRuntime> _exhaustPile;

        public IReadOnlyList<CardRuntime> DrawPile { get; }
        public IReadOnlyList<CardRuntime> Hand { get; }
        public IReadOnlyList<CardRuntime> DiscardPile { get; }
        public IReadOnlyList<CardRuntime> ExhaustPile { get; }

        public DeckRuntime(IEnumerable<CardData> cards)
        {
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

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
    }
}
