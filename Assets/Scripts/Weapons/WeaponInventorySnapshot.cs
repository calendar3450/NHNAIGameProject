using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Game.Weapons
{
    /// <summary>
    /// Immutable point-in-time copy of authoritative weapon inventory state.
    /// The public constructor also supports pure boundary tests and recovery input.
    /// </summary>
    public sealed class WeaponInventorySnapshot
    {
        private readonly HashSet<string> _registeredWeaponIds;

        public WeaponInventorySnapshot(
            string equippedWeaponId,
            IEnumerable<string> registeredWeaponIds)
        {
            if (registeredWeaponIds == null)
            {
                throw new ArgumentNullException(nameof(registeredWeaponIds));
            }

            EquippedWeaponId = equippedWeaponId;
            _registeredWeaponIds = new HashSet<string>(StringComparer.Ordinal);
            var copiedIds = new List<string>();
            int index = 0;

            foreach (string weaponId in registeredWeaponIds)
            {
                if (string.IsNullOrWhiteSpace(weaponId))
                {
                    throw new ArgumentException(
                        $"Registered weapon ID at index {index} is blank.",
                        nameof(registeredWeaponIds));
                }

                if (!_registeredWeaponIds.Add(weaponId))
                {
                    throw new ArgumentException(
                        $"Registered weapon IDs contain duplicate '{weaponId}'.",
                        nameof(registeredWeaponIds));
                }

                copiedIds.Add(weaponId);
                index++;
            }

            RegisteredWeaponIds = new ReadOnlyCollection<string>(copiedIds);
        }

        public string EquippedWeaponId { get; }
        public IReadOnlyList<string> RegisteredWeaponIds { get; }

        public bool IsRegistered(string weaponId)
        {
            return !string.IsNullOrWhiteSpace(weaponId)
                && _registeredWeaponIds.Contains(weaponId);
        }
    }
}
