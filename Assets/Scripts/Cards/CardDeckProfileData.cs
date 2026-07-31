using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

namespace Game.Cards
{
    [Serializable]
    public struct CardDeckEntry
    {
        public CardData Card;

        [Min(1)]
        public int Count;
    }

    public sealed class CardDeckProfileSnapshot
    {
        internal CardDeckProfileSnapshot(
            string profileId,
            int requiredBasicAttackSlotCount,
            List<CardData> cards)
        {
            ProfileId = profileId;
            RequiredBasicAttackSlotCount = requiredBasicAttackSlotCount;
            Cards = new ReadOnlyCollection<CardData>(cards);
        }

        public string ProfileId { get; }
        public int RequiredBasicAttackSlotCount { get; }
        public IReadOnlyList<CardData> Cards { get; }
    }

    [CreateAssetMenu(
        menuName = "Game/Cards/Card Deck Profile",
        fileName = "CardDeckProfile_")]
    public sealed class CardDeckProfileData : ScriptableObject
    {
        public string Id;
        public string DisplayName;

        [Min(1)]
        public int RequiredBasicAttackSlotCount = 1;

        [Tooltip("Optional shared starter profile. Only one base level is supported.")]
        public CardDeckProfileData BaseProfile;

        public CardDeckEntry[] AdditionalEntries = Array.Empty<CardDeckEntry>();
    }

    /// <summary>
    /// Pure profile validation and flattening. Unity assets only provide serialized input.
    /// </summary>
    public static class CardDeckProfileSnapshotFactory
    {
        public static bool TryCreate(
            CardDeckProfileData profile,
            out CardDeckProfileSnapshot snapshot,
            out string error)
        {
            snapshot = null;

            if (profile == null)
            {
                error = "Deck profile is required.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(profile.Id))
            {
                error = "Deck profile Id is required.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(profile.DisplayName))
            {
                error = "Deck profile DisplayName is required.";
                return false;
            }

            if (profile.RequiredBasicAttackSlotCount < 1)
            {
                error = "Required basic attack slots must be at least one.";
                return false;
            }

            if (profile.BaseProfile == profile)
            {
                error = "A deck profile cannot use itself as its base profile.";
                return false;
            }

            if (profile.BaseProfile != null
                && profile.BaseProfile.BaseProfile != null)
            {
                error = "Only one base profile level is supported.";
                return false;
            }

            var cards = new List<CardData>();
            if (profile.BaseProfile != null)
            {
                if (!TryCreate(
                        profile.BaseProfile,
                        out CardDeckProfileSnapshot baseSnapshot,
                        out string baseError))
                {
                    error = "Base profile is invalid: " + baseError;
                    return false;
                }

                cards.AddRange(baseSnapshot.Cards);
            }

            if (!TryAppendEntries(profile.AdditionalEntries, cards, out error))
            {
                return false;
            }

            int slotCount = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                if (string.Equals(
                        cards[i].Id,
                        BasicAttackCardCatalog.SlotCardId,
                        StringComparison.Ordinal))
                {
                    slotCount++;
                }
            }

            if (slotCount != profile.RequiredBasicAttackSlotCount)
            {
                error = $"Deck profile requires {profile.RequiredBasicAttackSlotCount} basic attack "
                    + $"slots, but its flattened deck contains {slotCount}.";
                return false;
            }

            if (cards.Count < CardTurnController.CardsPerTurn)
            {
                error = $"Deck profile must contain at least {CardTurnController.CardsPerTurn} cards.";
                return false;
            }

            snapshot = new CardDeckProfileSnapshot(
                profile.Id,
                profile.RequiredBasicAttackSlotCount,
                cards);
            error = string.Empty;
            return true;
        }

        private static bool TryAppendEntries(
            IReadOnlyList<CardDeckEntry> entries,
            List<CardData> cards,
            out string error)
        {
            if (entries == null)
            {
                error = "Deck entries cannot be null.";
                return false;
            }

            for (int index = 0; index < entries.Count; index++)
            {
                CardDeckEntry entry = entries[index];
                if (entry.Card == null)
                {
                    error = $"Deck entry {index} has no card.";
                    return false;
                }

                if (entry.Count < 1)
                {
                    error = $"Deck entry {index} count must be at least one.";
                    return false;
                }

                if (!entry.Card.TryValidate(out string cardError))
                {
                    error = $"Deck entry {index} is invalid: {cardError}";
                    return false;
                }

                bool isBasicSlot = string.Equals(
                    entry.Card.Id,
                    BasicAttackCardCatalog.SlotCardId,
                    StringComparison.Ordinal);
                if (entry.Card.CardType == CardType.Slot && !isBasicSlot)
                {
                    error = $"Deck entry {index} is an unsupported Slot card.";
                    return false;
                }

                if (isBasicSlot && entry.Card.CardType != CardType.Slot)
                {
                    error = $"Deck entry {index} is not a valid basic attack slot.";
                    return false;
                }

                if (BasicAttackCardCatalog.IsConcreteOrLegacyBasicAttackCardId(
                        entry.Card.Id))
                {
                    error = $"Deck entry {index} contains a concrete or legacy basic attack card.";
                    return false;
                }

                for (int copy = 0; copy < entry.Count; copy++)
                {
                    cards.Add(entry.Card);
                }
            }

            error = string.Empty;
            return true;
        }
    }
}
