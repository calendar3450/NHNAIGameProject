using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Game.Cards;

namespace Game.UI.Cards.Demo
{
    public enum CardPileKind
    {
        Draw = 0,
        Discard = 1
    }

    public sealed class CardPileEntry
    {
        public CardPileEntry(CardData card, int count)
        {
            Card = card ?? throw new ArgumentNullException(nameof(card));
            Count = count;
        }

        public CardData Card { get; }
        public int Count { get; }
    }

    public sealed class CardPileSnapshot
    {
        public CardPileSnapshot(
            CardPileKind kind,
            IReadOnlyList<CardPileEntry> entries,
            int totalCount)
        {
            Kind = kind;
            Entries = entries ?? throw new ArgumentNullException(nameof(entries));
            TotalCount = totalCount;
        }

        public CardPileKind Kind { get; }
        public IReadOnlyList<CardPileEntry> Entries { get; }
        public int TotalCount { get; }
    }

    /// <summary>
    /// Builds a read-only grouped view. It never exposes or changes draw order.
    /// </summary>
    public static class CardPileSnapshotBuilder
    {
        public static CardPileSnapshot Build(
            CardPileKind kind,
            IReadOnlyList<CardRuntime> cards)
        {
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            var orderedIds = new List<string>();
            var cardsById = new Dictionary<string, CardData>(StringComparer.Ordinal);
            var countsById = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int index = 0; index < cards.Count; index++)
            {
                CardData data = cards[index]?.Data;
                if (data == null)
                {
                    continue;
                }

                string id = data.Id ?? string.Empty;
                if (!countsById.ContainsKey(id))
                {
                    orderedIds.Add(id);
                    cardsById.Add(id, data);
                    countsById.Add(id, 0);
                }

                countsById[id]++;
            }

            var entries = new List<CardPileEntry>(orderedIds.Count);
            for (int index = 0; index < orderedIds.Count; index++)
            {
                string id = orderedIds[index];
                entries.Add(new CardPileEntry(cardsById[id], countsById[id]));
            }

            return new CardPileSnapshot(
                kind,
                new ReadOnlyCollection<CardPileEntry>(entries),
                cards.Count);
        }
    }
}
