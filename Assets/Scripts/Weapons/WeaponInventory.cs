using System;
using System.Collections.Generic;

namespace Game.Weapons
{
    /// <summary>
    /// Minimal, engine-independent authority for registered and equipped weapon IDs.
    /// Runtime weapon state such as ammunition remains owned by <see cref="WeaponRuntime"/>.
    /// </summary>
    public sealed class WeaponInventory
    {
        private readonly HashSet<string> _registeredWeaponIds =
            new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// The single authoritative equipped weapon ID. It is null until a registered
        /// weapon is equipped; registering the standard sniper supplies the default.
        /// </summary>
        public string EquippedWeaponId { get; private set; }

        public int RegisteredWeaponCount => _registeredWeaponIds.Count;

        /// <summary>Raised once when the equipped ID actually changes.</summary>
        public event Action<string> OnEquippedWeaponChanged;

        /// <summary>
        /// Registers an exact, case-sensitive weapon ID. Duplicate or blank IDs fail
        /// without changing the inventory.
        /// </summary>
        public bool TryRegister(string weaponId)
        {
            if (string.IsNullOrWhiteSpace(weaponId)
                || !_registeredWeaponIds.Add(weaponId))
            {
                return false;
            }

            // The sniper is the only implicit default. Other registered weapons remain
            // unequipped until the composition root explicitly selects them.
            if (EquippedWeaponId == null
                && string.Equals(weaponId, StandardWeaponIds.Sniper, StringComparison.Ordinal))
            {
                SetEquippedWeapon(StandardWeaponIds.Sniper);
            }

            return true;
        }

        public bool IsRegistered(string weaponId)
        {
            return !string.IsNullOrWhiteSpace(weaponId)
                && _registeredWeaponIds.Contains(weaponId);
        }

        /// <summary>
        /// Returns a detached immutable copy suitable for atomic session initialization.
        /// </summary>
        public WeaponInventorySnapshot CreateSnapshot()
        {
            return new WeaponInventorySnapshot(EquippedWeaponId, _registeredWeaponIds);
        }

        /// <summary>
        /// Ensures a valid ID is registered and equipped. This is safe to call when a
        /// composition root reuses an inventory that already contains the weapon.
        /// </summary>
        public bool TryRegisterAndEquip(string weaponId)
        {
            if (!IsRegistered(weaponId) && !TryRegister(weaponId))
            {
                return false;
            }

            return TryEquip(weaponId);
        }

        /// <summary>
        /// Equips a registered weapon. Re-equipping the current weapon succeeds but does
        /// not emit a duplicate change event.
        /// </summary>
        public bool TryEquip(string weaponId)
        {
            if (!IsRegistered(weaponId))
            {
                return false;
            }

            if (string.Equals(EquippedWeaponId, weaponId, StringComparison.Ordinal))
            {
                return true;
            }

            SetEquippedWeapon(weaponId);
            return true;
        }

        private void SetEquippedWeapon(string weaponId)
        {
            EquippedWeaponId = weaponId;
            OnEquippedWeaponChanged?.Invoke(weaponId);
        }
    }
}
