using System;
using System.Collections.Generic;
using Game.Weapons;
using UnityEngine;

namespace Game.Cards
{
    /// <summary>
    /// Maps each supported equipped weapon to its card-session-only basic attack.
    /// WeaponData deliberately remains independent from CardData.
    /// </summary>
    [CreateAssetMenu(
        menuName = "Game/Cards/Basic Attack Card Catalog",
        fileName = "BasicAttackCardCatalog")]
    public sealed class BasicAttackCardCatalog : ScriptableObject
    {
        public const string SlotCardId = "card.slot.basic_attack";
        public const string SniperCardId = "card.basic_attack.sniper";
        public const string RifleCardId = "card.basic_attack.rifle";
        public const string FlamethrowerCardId = "card.basic_attack.flamethrower";
        public const string ShotgunCardId = "card.basic_attack.shotgun";
        public const string GrenadeLauncherCardId = "card.basic_attack.grenade_launcher";
        public const string HandgunCardId = "card.basic_attack.handgun";
        public const string LegacyBasicAttackCardId = "card.basic_attack";
        public const string LegacyHyphenBasicAttackCardId = "card-basicattack";

        private static readonly string[] SupportedWeaponIds =
        {
            StandardWeaponIds.Sniper,
            StandardWeaponIds.Rifle,
            StandardWeaponIds.Flamethrower,
            StandardWeaponIds.Shotgun,
            StandardWeaponIds.GrenadeLauncher,
            StandardWeaponIds.Handgun
        };

        [Serializable]
        public sealed class WeaponCardMapping
        {
            public string WeaponId;
            public CardData AttackCard;
        }

        public CardData BasicAttackSlotCard;
        public WeaponCardMapping[] WeaponMappings = Array.Empty<WeaponCardMapping>();

        /// <summary>
        /// Validates the entire catalog without changing the catalog or referenced cards.
        /// </summary>
        public bool TryValidate(out string error)
        {
            if (BasicAttackSlotCard == null)
            {
                error = "BasicAttackSlotCard is required.";
                return false;
            }

            if (!BasicAttackSlotCard.TryValidate(out string slotError))
            {
                error = $"BasicAttackSlotCard is invalid: {slotError}";
                return false;
            }

            if (!string.Equals(
                    BasicAttackSlotCard.Id,
                    SlotCardId,
                    StringComparison.Ordinal)
                || BasicAttackSlotCard.CardType != CardType.Slot)
            {
                error = $"BasicAttackSlotCard must be the {SlotCardId} Slot card.";
                return false;
            }

            if (WeaponMappings == null)
            {
                error = "WeaponMappings cannot be null.";
                return false;
            }

            var seenWeaponIds = new HashSet<string>(StringComparer.Ordinal);
            var seenCardIds = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < WeaponMappings.Length; index++)
            {
                WeaponCardMapping mapping = WeaponMappings[index];
                if (mapping == null)
                {
                    error = $"WeaponMappings[{index}] is null.";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(mapping.WeaponId))
                {
                    error = $"WeaponMappings[{index}].WeaponId is blank.";
                    return false;
                }

                if (!IsSupportedWeaponId(mapping.WeaponId))
                {
                    error =
                        $"WeaponMappings[{index}] has unsupported weapon ID '{mapping.WeaponId}'.";
                    return false;
                }

                if (!seenWeaponIds.Add(mapping.WeaponId))
                {
                    error =
                        $"WeaponMappings contains duplicate weapon ID '{mapping.WeaponId}'.";
                    return false;
                }

                if (mapping.AttackCard == null)
                {
                    error = $"WeaponMappings[{index}].AttackCard is null.";
                    return false;
                }

                if (!mapping.AttackCard.TryValidate(out string cardError))
                {
                    error =
                        $"WeaponMappings[{index}].AttackCard is invalid: {cardError}";
                    return false;
                }

                if (!mapping.AttackCard.IsPlayable
                    || mapping.AttackCard.CardType != CardType.Attack)
                {
                    error =
                        $"WeaponMappings[{index}].AttackCard must be a playable Attack card.";
                    return false;
                }

                string expectedCardId = GetExpectedCardId(mapping.WeaponId);
                if (!string.Equals(
                        mapping.AttackCard.Id,
                        expectedCardId,
                        StringComparison.Ordinal))
                {
                    error =
                        $"Weapon '{mapping.WeaponId}' must map to card '{expectedCardId}'.";
                    return false;
                }

                if (!seenCardIds.Add(mapping.AttackCard.Id))
                {
                    error =
                        $"WeaponMappings contains duplicate card ID '{mapping.AttackCard.Id}'.";
                    return false;
                }
            }

            for (int index = 0; index < SupportedWeaponIds.Length; index++)
            {
                string weaponId = SupportedWeaponIds[index];
                if (!seenWeaponIds.Contains(weaponId))
                {
                    error =
                        $"WeaponMappings is missing required weapon ID '{weaponId}'.";
                    return false;
                }
            }

            if (WeaponMappings.Length != SupportedWeaponIds.Length)
            {
                error =
                    $"WeaponMappings must contain exactly {SupportedWeaponIds.Length} entries.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        public bool TryGetAttackCard(string weaponId, out CardData attackCard)
        {
            attackCard = null;
            if (string.IsNullOrWhiteSpace(weaponId) || WeaponMappings == null)
            {
                return false;
            }

            for (int index = 0; index < WeaponMappings.Length; index++)
            {
                WeaponCardMapping mapping = WeaponMappings[index];
                if (mapping != null
                    && string.Equals(mapping.WeaponId, weaponId, StringComparison.Ordinal))
                {
                    attackCard = mapping.AttackCard;
                    return attackCard != null;
                }
            }

            return false;
        }

        /// <summary>
        /// Concrete session attacks and both legacy basic attacks are transient or
        /// retired content, so they cannot be stored in a permanent player deck.
        /// </summary>
        public static bool IsConcreteOrLegacyBasicAttackCardId(string cardId)
        {
            return string.Equals(
                       cardId,
                       LegacyBasicAttackCardId,
                       StringComparison.Ordinal)
                   || string.Equals(
                       cardId,
                       LegacyHyphenBasicAttackCardId,
                       StringComparison.Ordinal)
                   || string.Equals(cardId, SniperCardId, StringComparison.Ordinal)
                   || string.Equals(cardId, RifleCardId, StringComparison.Ordinal)
                   || string.Equals(
                       cardId,
                       FlamethrowerCardId,
                       StringComparison.Ordinal)
                   || string.Equals(cardId, ShotgunCardId, StringComparison.Ordinal)
                   || string.Equals(
                       cardId,
                       GrenadeLauncherCardId,
                       StringComparison.Ordinal)
                   || string.Equals(cardId, HandgunCardId, StringComparison.Ordinal);
        }

        private static bool IsSupportedWeaponId(string weaponId)
        {
            for (int index = 0; index < SupportedWeaponIds.Length; index++)
            {
                if (string.Equals(
                        SupportedWeaponIds[index],
                        weaponId,
                        StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static string GetExpectedCardId(string weaponId)
        {
            if (string.Equals(weaponId, StandardWeaponIds.Sniper, StringComparison.Ordinal))
            {
                return SniperCardId;
            }

            if (string.Equals(weaponId, StandardWeaponIds.Rifle, StringComparison.Ordinal))
            {
                return RifleCardId;
            }

            if (string.Equals(
                    weaponId,
                    StandardWeaponIds.Flamethrower,
                    StringComparison.Ordinal))
            {
                return FlamethrowerCardId;
            }

            if (string.Equals(weaponId, StandardWeaponIds.Shotgun, StringComparison.Ordinal))
            {
                return ShotgunCardId;
            }

            if (string.Equals(
                    weaponId,
                    StandardWeaponIds.GrenadeLauncher,
                    StringComparison.Ordinal))
            {
                return GrenadeLauncherCardId;
            }

            if (string.Equals(weaponId, StandardWeaponIds.Handgun, StringComparison.Ordinal))
            {
                return HandgunCardId;
            }

            return string.Empty;
        }
    }
}
