using System;
using System.Collections.Generic;

namespace Game.Cards
{
    public enum PermanentDeckRemovalFailureReason
    {
        None = 0,
        DeckMissing,
        DeckEmpty,
        IndexOutOfRange,
        ExpectedCardRequired,
        ExpectedCardMismatch,
        NullCard,
        InvalidCard,
        UnsupportedPermanentCard,
        NoBasicAttackSlot,
        WouldEmptyDeck,
        LastBasicAttackSlot,
        StaleTransaction,
        TransactionMismatch,
        TransactionFinalized
    }

    public readonly struct PermanentDeckRemovalEvaluation
    {
        internal PermanentDeckRemovalEvaluation(
            int index,
            CardData card,
            PermanentDeckRemovalFailureReason failureReason)
        {
            Index = index;
            Card = card;
            FailureReason = failureReason;
        }

        public int Index { get; }
        public CardData Card { get; }
        public PermanentDeckRemovalFailureReason FailureReason { get; }
        public bool IsEligible =>
            FailureReason == PermanentDeckRemovalFailureReason.None;
    }

    /// <summary>
    /// Single authority for validating one permanent-deck removal candidate.
    /// The policy never mutates the supplied snapshot.
    /// </summary>
    public static class PermanentDeckRemovalPolicy
    {
        public static PermanentDeckRemovalEvaluation Evaluate(
            IReadOnlyList<CardData> deckSnapshot,
            int index)
        {
            return EvaluateCore(
                deckSnapshot,
                index,
                expectedCard: null,
                requireExpectedCard: false);
        }

        public static PermanentDeckRemovalEvaluation Evaluate(
            IReadOnlyList<CardData> deckSnapshot,
            int index,
            CardData expectedCard)
        {
            return EvaluateCore(
                deckSnapshot,
                index,
                expectedCard,
                requireExpectedCard: true);
        }

        private static PermanentDeckRemovalEvaluation EvaluateCore(
            IReadOnlyList<CardData> deckSnapshot,
            int index,
            CardData expectedCard,
            bool requireExpectedCard)
        {
            if (deckSnapshot == null)
            {
                return Failure(index, PermanentDeckRemovalFailureReason.DeckMissing);
            }

            if (deckSnapshot.Count == 0)
            {
                return Failure(index, PermanentDeckRemovalFailureReason.DeckEmpty);
            }

            if (index < 0 || index >= deckSnapshot.Count)
            {
                return Failure(index, PermanentDeckRemovalFailureReason.IndexOutOfRange);
            }

            CardData candidate = deckSnapshot[index];
            int basicAttackSlotCount = 0;
            for (int cardIndex = 0; cardIndex < deckSnapshot.Count; cardIndex++)
            {
                CardData card = deckSnapshot[cardIndex];
                if (card == null)
                {
                    return Failure(
                        index,
                        candidate,
                        PermanentDeckRemovalFailureReason.NullCard);
                }

                if (!card.TryValidate(out _))
                {
                    return Failure(
                        index,
                        candidate,
                        PermanentDeckRemovalFailureReason.InvalidCard);
                }

                bool isBasicAttackSlot = string.Equals(
                    card.Id,
                    BasicAttackCardCatalog.SlotCardId,
                    StringComparison.Ordinal);
                if (card.CardType == CardType.Slot && !isBasicAttackSlot
                    || isBasicAttackSlot && card.CardType != CardType.Slot
                    || BasicAttackCardCatalog.IsConcreteOrLegacyBasicAttackCardId(
                        card.Id))
                {
                    return Failure(
                        index,
                        candidate,
                        PermanentDeckRemovalFailureReason.UnsupportedPermanentCard);
                }

                if (isBasicAttackSlot)
                {
                    basicAttackSlotCount++;
                }
            }

            if (basicAttackSlotCount == 0)
            {
                return Failure(
                    index,
                    candidate,
                    PermanentDeckRemovalFailureReason.NoBasicAttackSlot);
            }

            if (requireExpectedCard && expectedCard == null)
            {
                return Failure(
                    index,
                    candidate,
                    PermanentDeckRemovalFailureReason.ExpectedCardRequired);
            }

            if (requireExpectedCard && !ReferenceEquals(candidate, expectedCard))
            {
                return Failure(
                    index,
                    candidate,
                    PermanentDeckRemovalFailureReason.ExpectedCardMismatch);
            }

            bool removesBasicAttackSlot = string.Equals(
                candidate.Id,
                BasicAttackCardCatalog.SlotCardId,
                StringComparison.Ordinal);
            if (removesBasicAttackSlot && basicAttackSlotCount == 1)
            {
                return Failure(
                    index,
                    candidate,
                    PermanentDeckRemovalFailureReason.LastBasicAttackSlot);
            }

            return new PermanentDeckRemovalEvaluation(
                index,
                candidate,
                PermanentDeckRemovalFailureReason.None);
        }

        private static PermanentDeckRemovalEvaluation Failure(
            int index,
            PermanentDeckRemovalFailureReason reason)
        {
            return Failure(index, null, reason);
        }

        private static PermanentDeckRemovalEvaluation Failure(
            int index,
            CardData candidate,
            PermanentDeckRemovalFailureReason reason)
        {
            return new PermanentDeckRemovalEvaluation(index, candidate, reason);
        }
    }
}
