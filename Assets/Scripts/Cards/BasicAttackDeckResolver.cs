using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Game.Weapons;

namespace Game.Cards
{
    /// <summary>Immutable output for one card-session deck snapshot.</summary>
    public sealed class BasicAttackDeckResolution
    {
        internal BasicAttackDeckResolution(
            List<CardData> cards,
            string effectiveWeaponId,
            bool requiresSniperRecovery)
        {
            Cards = new ReadOnlyCollection<CardData>(cards);
            EffectiveWeaponId = effectiveWeaponId;
            RequiresSniperRecovery = requiresSniperRecovery;
        }

        public IReadOnlyList<CardData> Cards { get; }
        public string EffectiveWeaponId { get; }
        public bool RequiresSniperRecovery { get; }
    }

    /// <summary>
    /// Pure resolver that consumes deck and weapon snapshots without mutating persistent
    /// cards or the authoritative WeaponInventory.
    /// </summary>
    public sealed class BasicAttackDeckResolver
    {
        public bool TryResolve(
            IReadOnlyList<CardData> permanentDeck,
            WeaponInventorySnapshot weaponSnapshot,
            BasicAttackCardCatalog catalog,
            out BasicAttackDeckResolution resolution,
            out string error)
        {
            return TryResolve(
                permanentDeck,
                CountBasicAttackSlots(permanentDeck),
                weaponSnapshot,
                catalog,
                out resolution,
                out error);
        }

        public bool TryResolve(
            IReadOnlyList<CardData> permanentDeck,
            int requiredBasicAttackSlotCount,
            WeaponInventorySnapshot weaponSnapshot,
            BasicAttackCardCatalog catalog,
            out BasicAttackDeckResolution resolution,
            out string error)
        {
            resolution = null;

            if (permanentDeck == null)
            {
                error = "Permanent deck is required.";
                return false;
            }

            if (weaponSnapshot == null)
            {
                error = "WeaponInventorySnapshot is required.";
                return false;
            }

            if (catalog == null)
            {
                error = "BasicAttackCardCatalog is required.";
                return false;
            }

            if (requiredBasicAttackSlotCount < 1)
            {
                error = "Required basic attack slot count must be at least one.";
                return false;
            }

            if (!catalog.TryValidate(out string catalogError))
            {
                error = $"BasicAttackCardCatalog is invalid: {catalogError}";
                return false;
            }

            bool requiresSniperRecovery =
                string.IsNullOrWhiteSpace(weaponSnapshot.EquippedWeaponId);
            string effectiveWeaponId = requiresSniperRecovery
                ? StandardWeaponIds.Sniper
                : weaponSnapshot.EquippedWeaponId;

            if (!weaponSnapshot.IsRegistered(effectiveWeaponId))
            {
                error = requiresSniperRecovery
                    ? "Sniper recovery failed because weapon.sniper is not registered."
                    : $"Equipped weapon '{effectiveWeaponId}' is not registered.";
                return false;
            }

            if (!catalog.TryGetAttackCard(effectiveWeaponId, out CardData attackCard))
            {
                error = $"No basic attack card is mapped for weapon '{effectiveWeaponId}'.";
                return false;
            }

            var resolvedCards = new List<CardData>(permanentDeck.Count);
            int slotCount = 0;

            for (int index = 0; index < permanentDeck.Count; index++)
            {
                CardData card = permanentDeck[index];
                if (card == null)
                {
                    error = $"Permanent deck card at index {index} is null.";
                    return false;
                }

                if (!card.TryValidate(out string cardError))
                {
                    error = $"Permanent deck card at index {index} is invalid: {cardError}";
                    return false;
                }

                if (string.Equals(
                        card.Id,
                        BasicAttackCardCatalog.SlotCardId,
                        StringComparison.Ordinal))
                {
                    if (card.CardType != CardType.Slot)
                    {
                        error =
                            $"Permanent deck card at index {index} is not a valid basic attack slot.";
                        return false;
                    }

                    resolvedCards.Add(attackCard);
                    slotCount++;
                }
                else
                {
                    if (card.CardType == CardType.Slot)
                    {
                        error =
                            $"Permanent deck card at index {index} is an unsupported Slot card.";
                        return false;
                    }

                    if (BasicAttackCardCatalog
                        .IsConcreteOrLegacyBasicAttackCardId(card.Id))
                    {
                        error =
                            $"Permanent deck card at index {index} is a session-only "
                            + $"or legacy basic attack card: {card.Id}.";
                        return false;
                    }

                    resolvedCards.Add(card);
                }
            }

            if (slotCount != requiredBasicAttackSlotCount)
            {
                error =
                    $"Permanent deck must contain exactly {requiredBasicAttackSlotCount} " +
                    $"basic attack slots, but found {slotCount}.";
                return false;
            }

            resolution = new BasicAttackDeckResolution(
                resolvedCards,
                effectiveWeaponId,
                requiresSniperRecovery);
            error = string.Empty;
            return true;
        }

        private static int CountBasicAttackSlots(IReadOnlyList<CardData> cards)
        {
            if (cards == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] != null
                    && string.Equals(
                        cards[i].Id,
                        BasicAttackCardCatalog.SlotCardId,
                        StringComparison.Ordinal))
                {
                    count++;
                }
            }

            return count;
        }
    }
}
